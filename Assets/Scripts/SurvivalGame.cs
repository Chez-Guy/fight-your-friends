using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs the local versus match: a join lobby, rounds where the last player standing wins,
/// and a card pick (one of two) for every player, one by one, between rounds.
/// The scene's original Player object is used as a template and cloned once per joined player.
/// All on-screen UI lives in the scene's "UI" Canvas and is driven through <see cref="MatchUI"/>.
/// Every round is played on a randomly chosen <see cref="ArenaMap"/> (built at runtime by <see cref="ArenaView"/>),
/// and a round where everybody is out of ammo is settled on health.
/// </summary>
public class SurvivalGame : MonoBehaviour
{
    public static SurvivalGame Instance { get; private set; }
    /// <summary>Damage dealt by a red hazard (only used when hazards are enabled).</summary>
    public const float HazardDamage = 25f;
    private const int MaxSlots = VersusMatch.MaxPlayers;
    private const float SpawnInterval = 2f;
    private const float InputLockSeconds = 0.4f;

    [Header("Match")]
    [Tooltip("Players needed before the match can start. Set to 1 for solo testing.")]
    [SerializeField] private int minPlayers = 2;
    [Tooltip("Round wins needed to win the whole match.")]
    [SerializeField] private int winsToWinMatch = 5;
    [Tooltip("Spawn red hazards that damage everyone. Off by default for pure player-versus-player rounds.")]
    [SerializeField] private bool hazardsEnabled = false;
    [SerializeField] private Sprite hazardSprite;

    private static readonly Color[] PlayerColors =
    {
        new Color(0.30f, 0.62f, 1.00f, 1f),
        new Color(1.00f, 0.38f, 0.33f, 1f),
        new Color(0.36f, 0.86f, 0.42f, 1f),
        new Color(1.00f, 0.80f, 0.22f, 1f),
    };

    // Set by the scene's original Player component to hand its settings to the match object.
    private static SurvivalGame handoffSource;

    private sealed class PlayerSlot
    {
        public Gamepad Pad;
        public bool IsKeyboard;

        public InputDevice[] Devices()
        {
            List<InputDevice> devices = new List<InputDevice>();
            if (IsKeyboard)
            {
                if (Keyboard.current != null) devices.Add(Keyboard.current);
                if (Mouse.current != null) devices.Add(Mouse.current);
            }
            else if (Pad != null)
            {
                devices.Add(Pad);
            }
            return devices.ToArray();
        }

        public string Label => IsKeyboard
            ? "Keyboard + Mouse"
            : (string.IsNullOrEmpty(Pad.displayName) ? "Controller" : Pad.displayName);
    }

    private GameObject template;
    private readonly List<PlayerSlot> slots = new List<PlayerSlot>();
    private readonly List<PlayerController> players = new List<PlayerController>();
    private VersusMatch match;
    private float nextHazard;
    private float inputLockUntil;
    private MatchUI ui;
    private int shownOfferKey = -1;
    private int hoveredCard = -1;
    private bool rematchHovered;
    private ArenaView arena;
    private ArenaMap currentMap;
    private int mapRound = -1;
    private readonly System.Random mapRandom = new System.Random();
    private float noAmmoTimer;

    public IReadOnlyList<PlayerController> Players => players;
    public bool IsPlaying => match != null && match.State == VersusMatch.Phase.Fighting;

    private void Awake()
    {
        if (handoffSource != null)
        {
            InitializeAsHost(handoffSource);
            return;
        }

        if (GetComponent<PlayerController>() != null)
        {
            // This component was placed on the scene's Player. Move the match logic to its own
            // object so the Player can be switched off and used purely as a template.
            GameObject host = new GameObject("Match");
            handoffSource = this;
            host.AddComponent<SurvivalGame>();
            handoffSource = null;
            Destroy(this);
            return;
        }

        Debug.LogError("SurvivalGame must be placed on the scene's Player object.", this);
        enabled = false;
    }

    private void InitializeAsHost(SurvivalGame source)
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        Time.timeScale = 1f;
        template = source.gameObject;
        hazardSprite = source.hazardSprite;
        minPlayers = source.minPlayers;
        winsToWinMatch = source.winsToWinMatch;
        hazardsEnabled = source.hazardsEnabled;

        // The scene's hand-placed platforms are replaced by generated maps; the lobby shows the first one.
        arena = ArenaView.Create();
        currentMap = ArenaLibrary.Lobby;
        arena.Show(currentMap);

        ui = FindFirstObjectByType<MatchUI>(FindObjectsInactive.Include);
        if (ui == null)
            Debug.LogError("SurvivalGame: no MatchUI found. The scene needs the \"UI\" Canvas object with the MatchUI component.", this);

        if (hazardSprite == null)
        {
            Transform bodyArt = template.transform.Find("Body");
            SpriteRenderer renderer = bodyArt != null ? bodyArt.GetComponent<SpriteRenderer>() : null;
            if (renderer != null) hazardSprite = renderer.sprite;
        }
        if (hazardsEnabled && hazardSprite == null)
            Debug.LogWarning("SurvivalGame: assign a hazard sprite; hazard spawning is disabled until one is assigned.", this);
    }

    private void Start()
    {
        // The scene's Player stays switched off; every joined player is a clone of it.
        if (template != null) template.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) { Instance = null; Time.timeScale = 1f; }
    }

    // ---------------------------------------------------------------- flow

    private void Update()
    {
        if (template == null) return;
        if (match == null) { UpdateLobby(); return; }

        VersusMatch.Phase before = match.State;
        switch (before)
        {
            case VersusMatch.Phase.Countdown:
            case VersusMatch.Phase.RoundOver:
                match.Tick(Time.unscaledDeltaTime);
                break;
            case VersusMatch.Phase.Fighting:
                UpdateHazards();
                UpdateOutOfAmmo();
                break;
            case VersusMatch.Phase.PickingCards:
                UpdatePicking();
                break;
            case VersusMatch.Phase.MatchOver:
                UpdateMatchOver();
                break;
        }
        if (match != null && match.State != before) OnPhaseChanged(match.State);
    }

    private void OnPhaseChanged(VersusMatch.Phase now)
    {
        switch (now)
        {
            case VersusMatch.Phase.Countdown:
                // New round: everyone is back at full health with their new stats, frozen until the countdown ends.
                Time.timeScale = 0f;
                ResetPlayersForRound();
                break;
            case VersusMatch.Phase.Fighting:
                Time.timeScale = 1f;
                nextHazard = 2.5f;
                noAmmoTimer = 0f;
                break;
            case VersusMatch.Phase.RoundOver:
                Time.timeScale = 0f;
                break;
            case VersusMatch.Phase.PickingCards:
                // Everyone is revived (and visible) while choosing so each player's controls are live.
                Time.timeScale = 0f;
                ResetPlayersForRound();
                inputLockUntil = Time.unscaledTime + InputLockSeconds;
                break;
            case VersusMatch.Phase.MatchOver:
                Time.timeScale = 0f;
                inputLockUntil = Time.unscaledTime + 1f;
                break;
        }
    }

    /// <summary>Called by a player who just ran out of health.</summary>
    public void PlayerDied(PlayerController player)
    {
        if (match == null || player == null) return;
        VersusMatch.Phase before = match.State;
        match.Eliminate(player.Index);
        if (match.State != before) OnPhaseChanged(match.State);
    }

    private void StartMatch()
    {
        match = new VersusMatch(slots.Count, Mathf.Max(1, winsToWinMatch), new System.Random());
        mapRound = -1; // the first round picks a fresh map

        for (int i = 0; i < slots.Count; i++)
        {
            // The template is inactive, so each clone stays inactive until PrepareForRound
            // switches it on, after its controls have been configured.
            GameObject clone = Instantiate(template);
            clone.name = "Player" + (i + 1);
            PlayerController controller = clone.GetComponent<PlayerController>();
            controller.Configure(i, PlayerColors[i % PlayerColors.Length], slots[i].Devices(), match.StatsFor(i));
            if (clone.GetComponent<GunShooter>() == null) clone.AddComponent<GunShooter>();
            players.Add(controller);
        }

        Time.timeScale = 0f;
        ResetPlayersForRound();
    }

    private void Rematch()
    {
        foreach (PlayerController player in players)
            if (player != null) Destroy(player.gameObject);
        players.Clear();
        ClearTransient();
        StartMatch();
    }

    /// <summary>A new round (not the card pick that follows it) is played on a different random map.</summary>
    private void EnsureMapForRound()
    {
        if (arena == null || match == null || mapRound == match.Round) return;
        mapRound = match.Round;
        currentMap = ArenaLibrary.Next(mapRandom, currentMap);
        arena.Show(currentMap);
    }

    private void ResetPlayersForRound()
    {
        EnsureMapForRound();
        for (int i = 0; i < players.Count; i++)
        {
            Vector2 feet = arena != null ? arena.SpawnFor(i, players.Count) : Vector2.zero;
            bool faceRight = currentMap == null || feet.x <= currentMap.CenterX;
            players[i].PrepareForRound(feet, faceRight);
        }

        // Players pass through each other; only bullets hurt.
        for (int a = 0; a < players.Count; a++)
        {
            Collider2D first = players[a].GetComponent<Collider2D>();
            for (int b = a + 1; b < players.Count; b++)
                Physics2D.IgnoreCollision(first, players[b].GetComponent<Collider2D>(), true);
        }

        ClearTransient();
        nextHazard = 2.5f;
        noAmmoTimer = 0f;
    }

    private static void ClearTransient()
    {
        foreach (HazardMovement hazard in FindObjectsByType<HazardMovement>())
            Destroy(hazard.gameObject);
        foreach (Bullet bullet in FindObjectsByType<Bullet>())
            Destroy(bullet.gameObject);
    }

    // ---------------------------------------------------------------- lobby

    private bool HasKeyboardSlot()
    {
        foreach (PlayerSlot slot in slots) if (slot.IsKeyboard) return true;
        return false;
    }

    private bool HasPadSlot(Gamepad pad)
    {
        foreach (PlayerSlot slot in slots) if (slot.Pad == pad) return true;
        return false;
    }

    private void UpdateLobby()
    {
        bool startPressed = false;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame && !HasKeyboardSlot() && slots.Count < MaxSlots)
                slots.Add(new PlayerSlot { IsKeyboard = true });
            else if (keyboard.backspaceKey.wasPressedThisFrame)
                slots.RemoveAll(s => s.IsKeyboard);
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                startPressed = true;
        }

        foreach (Gamepad pad in Gamepad.all)
        {
            if (pad.buttonSouth.wasPressedThisFrame && !HasPadSlot(pad) && slots.Count < MaxSlots)
                slots.Add(new PlayerSlot { Pad = pad });
            else if (pad.buttonEast.wasPressedThisFrame)
                slots.RemoveAll(s => s.Pad == pad);
            if (pad.startButton.wasPressedThisFrame && HasPadSlot(pad))
                startPressed = true;
        }

        if (startPressed && slots.Count >= Mathf.Max(1, minPlayers))
            StartMatch();
    }

    // ---------------------------------------------------------------- card picking

    private void UpdatePicking()
    {
        if (Time.unscaledTime < inputLockUntil) return;
        if (match.CurrentPicker < 0 || match.CurrentPicker >= players.Count) return;

        PlayerController picker = players[match.CurrentPicker];
        int choice = -1;
        if (picker.CardLeftPressedThisFrame || CardClicked(picker, 0)) choice = 0;
        else if (picker.CardRightPressedThisFrame || CardClicked(picker, 1)) choice = 1;
        if (choice < 0) return;

        match.Pick(choice);
        // Pause briefly so one button press cannot also choose for the next player.
        inputLockUntil = Time.unscaledTime + InputLockSeconds;
    }

    private bool CardClicked(PlayerController picker, int slot)
    {
        // Only the player who owns the mouse can click; the UI reports hits in screen pixels.
        return ui != null && picker.MenuClickPressedThisFrame && ui.CardContains(slot, picker.PointerPosition);
    }

    private void UpdateMatchOver()
    {
        if (Time.unscaledTime < inputLockUntil) return;

        bool rematch = false;
        bool lobby = false;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            rematch |= keyboard.rKey.wasPressedThisFrame;
            lobby |= keyboard.backspaceKey.wasPressedThisFrame;
        }
        foreach (Gamepad pad in Gamepad.all)
        {
            rematch |= pad.startButton.wasPressedThisFrame;
            lobby |= pad.buttonEast.wasPressedThisFrame;
        }
        Mouse mouseDevice = Mouse.current;
        if (mouseDevice != null && mouseDevice.leftButton.wasPressedThisFrame)
        {
            rematch |= ui != null && ui.RematchContains(mouseDevice.position.ReadValue());
        }

        if (rematch) Rematch();
        else if (lobby) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------------------------------------------------------------- out of ammo

    /// <summary>True while at least one living player can still shoot, or a bullet is still in the air.</summary>
    private bool AnyoneCanStillHit()
    {
        if (Bullet.ActiveCount > 0) return true;
        foreach (PlayerController p in players)
            if (p != null && p.IsAlive && p.Ammo > 0) return true;
        return false;
    }

    /// <summary>Seconds left until an out-of-ammo round is settled on health, or -1 when nothing is counting down.</summary>
    private float OutOfAmmoCountdown => noAmmoTimer > 0f ? Mathf.Max(0f, GameTuning.OutOfAmmoSeconds - noAmmoTimer) : -1f;

    private void UpdateOutOfAmmo()
    {
        if (AnyoneCanStillHit()) { noAmmoTimer = 0f; return; }

        // Nobody can hurt anybody any more: give the last bullets a moment, then settle it on health.
        noAmmoTimer = Mathf.Max(noAmmoTimer, 0.0001f) + Time.deltaTime;
        if (noAmmoTimer < GameTuning.OutOfAmmoSeconds) return;

        noAmmoTimer = 0f;
        float[] health = new float[players.Count];
        for (int i = 0; i < players.Count; i++)
            health[i] = players[i] != null && players[i].IsAlive ? players[i].Health / players[i].MaxHealth : 0f;
        match.ResolveOutOfAmmo(health);
    }

    // ---------------------------------------------------------------- hazards (optional)

    private void UpdateHazards()
    {
        if (!hazardsEnabled) return;
        nextHazard -= Time.deltaTime;
        if (nextHazard > 0f) return;
        SpawnHazard();
        nextHazard = SpawnInterval;
    }

    private void SpawnHazard()
    {
        if (hazardSprite == null) return;
        bool fromLeft = Random.value < 0.5f;
        ArenaMap map = currentMap;
        float halfWidth = map != null ? map.Width * 0.5f : 4.7f;
        float centerX = map != null ? map.CenterX : 0f;
        float low = map != null ? map.MinY + 1f : 0.55f;
        float high = map != null ? map.MaxY - 1f : 2.9f;
        float[] lanes = { low, (low + high) * 0.5f, high };
        GameObject hazard = new GameObject("Hazard");
        hazard.transform.position = new Vector3(centerX + (fromLeft ? -halfWidth : halfWidth), lanes[Random.Range(0, lanes.Length)], 0f);
        hazard.transform.localScale = Vector3.one * 0.4f;
        SpriteRenderer art = hazard.AddComponent<SpriteRenderer>();
        art.sprite = hazardSprite;
        art.color = new Color(1f, 0.22f, 0.24f, 1f);
        art.sortingOrder = 3;
        Rigidbody2D rb = hazard.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        CircleCollider2D trigger = hazard.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        hazard.AddComponent<HazardMovement>().Initialize(fromLeft ? 2.2f : -2.2f);
    }

    // ---------------------------------------------------------------- UI (the objects live in the scene)

    private static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);

    private static string ColoredName(int index) =>
        "<color=" + Hex(PlayerColors[index % PlayerColors.Length]) + ">Player" + (index + 1) + "</color>";

    private string ScoreLine()
    {
        string score = "";
        for (int i = 0; i < match.PlayerCount; i++)
            score += (i > 0 ? "     " : "") + ColoredName(i) + " " + match.Wins[i];
        return score;
    }

    private void LateUpdate()
    {
        if (template == null || ui == null) return;
        if (match == null) { RefreshLobby(); return; }

        MatchUI.Mode mode = ModeFor(match.State);
        ui.SetMode(mode);
        ui.SetPlayerCount(players.Count);
        RefreshHud();
        RefreshNameTags();

        switch (match.State)
        {
            case VersusMatch.Phase.Countdown:
                ui.SetCountdown("ROUND " + match.Round, currentMap != null ? currentMap.Name + "  -  get ready!" : "Get ready!");
                break;
            case VersusMatch.Phase.RoundOver:
                ui.SetRoundOver(RoundOverHeadline(), ScoreLine());
                break;
            case VersusMatch.Phase.PickingCards:
                RefreshCardPicker();
                break;
            case VersusMatch.Phase.MatchOver:
                ui.SetMatchOver(ColoredName(match.MatchWinner) + " wins the match!", ScoreLine());
                Mouse mouse = Mouse.current;
                bool hover = mouse != null && ui.RematchContains(mouse.position.ReadValue());
                if (hover != rematchHovered) { rematchHovered = hover; ui.SetRematchHover(hover); }
                break;
        }
        if (match.State != VersusMatch.Phase.PickingCards) shownOfferKey = -1;
    }

    private string RoundOverHeadline()
    {
        if (match.RoundWinner >= 0)
            return ColoredName(match.RoundWinner) + (match.RoundEndedOutOfAmmo ? " wins the round on health!" : " wins the round!");
        return match.RoundEndedOutOfAmmo ? "Out of ammo - draw, nobody wins the round" : "Draw - nobody wins the round";
    }

    private static MatchUI.Mode ModeFor(VersusMatch.Phase phase)
    {
        switch (phase)
        {
            case VersusMatch.Phase.Countdown: return MatchUI.Mode.Countdown;
            case VersusMatch.Phase.RoundOver: return MatchUI.Mode.RoundOver;
            case VersusMatch.Phase.PickingCards: return MatchUI.Mode.PickingCards;
            case VersusMatch.Phase.MatchOver: return MatchUI.Mode.MatchOver;
            default: return MatchUI.Mode.Fighting;
        }
    }

    private void RefreshLobby()
    {
        ui.SetMode(MatchUI.Mode.Lobby);
        string[] rows = new string[MaxSlots];
        for (int i = 0; i < MaxSlots; i++)
            rows[i] = i < slots.Count
                ? ColoredName(i) + "  -  " + slots[i].Label + "  (ready)"
                : "<color=#9AA0A6>Player" + (i + 1) + "  -  waiting...</color>";
        int needed = Mathf.Max(1, minPlayers);
        string start = slots.Count >= needed
            ? "Press <b>Enter</b> / <b>Start</b> to begin"
            : "Need " + needed + " player" + (needed == 1 ? "" : "s") + " to begin";
        ui.SetLobby(rows, start,
            "Join: <b>A</b> on a controller, or <b>Space</b> for keyboard + mouse\nLeave: <b>B</b> / <b>Backspace</b>   -   Up to 4 players");
    }

    private void RefreshHud()
    {
        for (int i = 0; i < players.Count; i++)
        {
            PlayerController p = players[i];
            string state = p.IsAlive ? "" : "  (out)";
            float fraction = p.IsAlive ? p.Health / p.MaxHealth : 0f;
            ui.SetHud(i, ColoredName(i) + "   Wins: " + match.Wins[i] + "   Ammo: " + AmmoText(p.Ammo) + state,
                fraction, PlayerColors[i % PlayerColors.Length]);
        }

        string round = "Round " + match.Round + "   -   first to " + match.WinsToWinMatch + " wins";
        if (match.State == VersusMatch.Phase.Fighting && OutOfAmmoCountdown >= 0f)
            round = "Out of ammo!  Most health wins in " + Mathf.CeilToInt(OutOfAmmoCountdown);
        ui.SetRoundText(round);
    }

    private static string AmmoText(int ammo) => ammo > 0 ? ammo.ToString() : "<color=#FF5A5A>0</color>";

    private void RefreshNameTags()
    {
        Camera cam = Camera.main;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerController p = players[i];
            bool visible = cam != null && p != null && p.IsAlive && match.State != VersusMatch.Phase.PickingCards;
            Vector3 screen = Vector3.zero;
            if (visible)
            {
                screen = cam.WorldToScreenPoint(new Vector3(p.transform.position.x, p.TopWorldY + 0.08f, 0f));
                visible = screen.z >= 0f;
            }
            ui.SetNameTag(i, visible, new Vector2(screen.x, screen.y),
                ColoredName(i) + (p != null ? "  " + AmmoText(p.Ammo) : ""),
                p != null ? p.Health / p.MaxHealth : 0f, PlayerColors[i % PlayerColors.Length]);
        }
    }

    private void RefreshCardPicker()
    {
        if (match.Offer == null || match.CurrentPicker >= players.Count) return;
        PlayerController picker = players[match.CurrentPicker];

        // Only rewrite the card texts when the offer changes (a new picker or a new round).
        int key = match.Round * 16 + match.CurrentPicker;
        if (shownOfferKey != key)
        {
            shownOfferKey = key;
            string[] hints = picker.UsesMouse
                ? new[] { "[1]  or click", "[2]  or click" }
                : new[] { "[X]  or D-pad left", "[B]  or D-pad right" };
            int count = match.Offer.Length;
            string[] names = new string[count];
            string[] lines = new string[count];
            for (int slot = 0; slot < count; slot++)
            {
                Card card = match.Offer[slot];
                names[slot] = card.Name;
                string text = "";
                foreach (CardLine line in card.Lines)
                    text += (text.Length > 0 ? "\n" : "") + "<color=" + (line.Good ? "#7DFF92" : "#FF7C7C") + ">" + line.Text + "</color>";
                lines[slot] = text;
            }

            IReadOnlyList<Card> owned = match.PicksFor(picker.Index);
            string mine = "Your cards: ";
            if (owned.Count == 0) mine += "none yet";
            for (int i = 0; i < owned.Count; i++) mine += (i > 0 ? ", " : "") + owned[i].Name;

            ui.SetCardPicker(ColoredName(picker.Index) + ", choose a card",
                "Pick " + (match.CurrentPicker + 1) + " of " + match.PlayerCount,
                names, lines, hints, mine);
            ui.ClearCardHover();
            hoveredCard = -1;
        }

        // Highlight the card under the mouse when the picker uses the mouse.
        int hovered = -1;
        if (picker.UsesMouse)
        {
            for (int slot = 0; slot < match.Offer.Length; slot++)
                if (ui.CardContains(slot, picker.PointerPosition)) hovered = slot;
        }
        if (hovered != hoveredCard)
        {
            hoveredCard = hovered;
            ui.ClearCardHover();
            if (hovered >= 0) ui.SetCardHover(hovered, true);
        }
    }
}
