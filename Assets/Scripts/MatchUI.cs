using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The on-screen UI of a match. Every panel, label and bar is a real GameObject under the
/// "UI" Canvas in the scene (see the Hierarchy), so the layout, fonts and colours can be edited
/// in the Editor. This component only shows/hides those objects and fills in their text; it never
/// creates UI. SurvivalGame decides what to show.
/// </summary>
public class MatchUI : MonoBehaviour
{
    public enum Mode { Lobby, Countdown, Fighting, RoundOver, PickingCards, MatchOver }

    /// <summary>Size of the floating name tags relative to the scene's tag objects (players are smaller since v0.9).</summary>
    private const float NameTagScale = 0.75f;

    [System.Serializable]
    public class HudBox
    {
        public GameObject root;
        public Text label;
        public RectTransform fill;
        public Image fillImage;
    }

    [System.Serializable]
    public class NameTag
    {
        public RectTransform root;
        public Text label;
        public RectTransform fill;
        public Image fillImage;
    }

    [System.Serializable]
    public class CardView
    {
        public RectTransform rect;
        public Image border;
        public Text title;
        public Text lines;
        public Text hint;
    }

    [Header("Canvas")]
    [SerializeField] private Canvas canvas;

    [Header("Lobby")]
    [SerializeField] private GameObject lobbyPanel;
    [SerializeField] private Text[] lobbyRows;
    [SerializeField] private Text lobbyStartText;
    [SerializeField] private Text lobbyHelpText;

    [Header("HUD (top of screen)")]
    [SerializeField] private GameObject hudRoot;
    [SerializeField] private HudBox[] hudBoxes;
    [SerializeField] private GameObject roundBanner;
    [SerializeField] private Text roundText;

    [Header("Name tags above players")]
    [SerializeField] private GameObject nameTagsRoot;
    [SerializeField] private NameTag[] nameTags;

    [Header("Countdown")]
    [SerializeField] private GameObject countdownPanel;
    [SerializeField] private Text countdownTitle;
    [SerializeField] private Text countdownSubtitle;

    [Header("Round over")]
    [SerializeField] private GameObject roundOverPanel;
    [SerializeField] private Text roundOverHeadline;
    [SerializeField] private Text roundOverScores;

    [Header("Card picking")]
    [SerializeField] private GameObject cardPickerPanel;
    [SerializeField] private Text cardPickerTitle;
    [SerializeField] private Text cardPickerSubtitle;
    [SerializeField] private CardView[] cards;
    [SerializeField] private Text ownedCardsText;

    [Header("Match over")]
    [SerializeField] private GameObject matchOverPanel;
    [SerializeField] private Text matchOverHeadline;
    [SerializeField] private Text matchOverScores;
    [SerializeField] private RectTransform rematchButton;
    [SerializeField] private Image rematchButtonImage;
    [SerializeField] private Text matchOverHint;

    [Header("Card hover colours")]
    [SerializeField] private Color cardBorder = new Color(0.36f, 0.38f, 0.46f, 1f);
    [SerializeField] private Color cardBorderHover = new Color(1f, 1f, 1f, 1f);
    [SerializeField] private Color buttonNormal = new Color(0.20f, 0.45f, 0.85f, 1f);
    [SerializeField] private Color buttonHover = new Color(0.35f, 0.60f, 1f, 1f);

    private Font fallbackFont;

    private void Awake()
    {
        EnsureFonts();
        // Panels are saved switched off (except the lobby) so they do not overlap while editing.
        // Switch them on in the Editor to adjust them.
        SetMode(Mode.Lobby);
    }

    /// <summary>The scene stores the built-in font reference; this only guards against it being cleared.</summary>
    private void EnsureFonts()
    {
        foreach (Text text in GetComponentsInChildren<Text>(true))
        {
            if (text.font != null) continue;
            if (fallbackFont == null) fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = fallbackFont;
        }
    }

    // ---------------------------------------------------------------- screens

    public void SetMode(Mode mode)
    {
        bool lobby = mode == Mode.Lobby;
        SetActive(lobbyPanel, lobby);
        SetActive(hudRoot, !lobby);
        SetActive(roundBanner, !lobby);
        SetActive(nameTagsRoot, !lobby);
        SetActive(countdownPanel, mode == Mode.Countdown);
        SetActive(roundOverPanel, mode == Mode.RoundOver);
        SetActive(cardPickerPanel, mode == Mode.PickingCards);
        SetActive(matchOverPanel, mode == Mode.MatchOver);
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active) target.SetActive(active);
    }

    // ---------------------------------------------------------------- lobby

    public void SetLobby(string[] rows, string startLine, string helpLine)
    {
        for (int i = 0; i < lobbyRows.Length; i++)
            lobbyRows[i].text = i < rows.Length ? rows[i] : "";
        lobbyStartText.text = startLine;
        lobbyHelpText.text = helpLine;
    }

    // ---------------------------------------------------------------- HUD and name tags

    /// <summary>Shows the top HUD boxes and name tags for the first <paramref name="count"/> players only.</summary>
    public void SetPlayerCount(int count)
    {
        for (int i = 0; i < hudBoxes.Length; i++) SetActive(hudBoxes[i].root, i < count);
        for (int i = 0; i < nameTags.Length; i++) if (i >= count) SetActive(nameTags[i].root.gameObject, false);
    }

    public void SetHud(int index, string label, float fraction, Color color)
    {
        if (index < 0 || index >= hudBoxes.Length) return;
        HudBox box = hudBoxes[index];
        box.label.text = label;
        SetBar(box.fill, box.fillImage, fraction, color);
    }

    public void SetRoundText(string text)
    {
        if (roundText != null) roundText.text = text;
    }

    /// <summary>Places a player's name tag at a point in screen pixels (origin at bottom-left).</summary>
    public void SetNameTag(int index, bool visible, Vector2 screenPoint, string label, float fraction, Color color)
    {
        if (index < 0 || index >= nameTags.Length) return;
        NameTag tag = nameTags[index];
        SetActive(tag.root.gameObject, visible);
        if (!visible) return;
        float scale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
        tag.root.localScale = Vector3.one * NameTagScale; // the players are smaller than before, so are their tags
        tag.root.anchoredPosition = screenPoint / scale;
        tag.label.text = label;
        SetBar(tag.fill, tag.fillImage, fraction, color);
    }

    private static void SetBar(RectTransform fill, Image image, float fraction, Color color)
    {
        fraction = Mathf.Clamp01(fraction);
        fill.anchorMax = new Vector2(fraction, 1f);
        image.color = color;
        image.enabled = fraction > 0.001f;
    }

    // ---------------------------------------------------------------- round banners

    public void SetCountdown(string title, string subtitle)
    {
        countdownTitle.text = title;
        countdownSubtitle.text = subtitle;
    }

    public void SetRoundOver(string headline, string scores)
    {
        roundOverHeadline.text = headline;
        roundOverScores.text = scores;
    }

    public void SetMatchOver(string headline, string scores)
    {
        matchOverHeadline.text = headline;
        matchOverScores.text = scores;
    }

    // ---------------------------------------------------------------- card picking

    public void SetCardPicker(string title, string subtitle, string[] names, string[] lines, string[] hints, string owned)
    {
        cardPickerTitle.text = title;
        cardPickerSubtitle.text = subtitle;
        for (int i = 0; i < cards.Length; i++)
        {
            bool shown = i < names.Length;
            SetActive(cards[i].rect.gameObject, shown);
            if (!shown) continue;
            cards[i].title.text = names[i];
            cards[i].lines.text = lines[i];
            cards[i].hint.text = hints[i];
        }
        ownedCardsText.text = owned;
    }

    /// <summary>True if a screen point (pixels, origin bottom-left) is over the given card.</summary>
    public bool CardContains(int slot, Vector2 screenPoint)
    {
        if (slot < 0 || slot >= cards.Length || !cards[slot].rect.gameObject.activeInHierarchy) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(cards[slot].rect, screenPoint, null);
    }

    public void SetCardHover(int slot, bool hovered)
    {
        if (slot < 0 || slot >= cards.Length) return;
        cards[slot].border.color = hovered ? cardBorderHover : cardBorder;
    }

    public void ClearCardHover()
    {
        for (int i = 0; i < cards.Length; i++) cards[i].border.color = cardBorder;
    }

    // ---------------------------------------------------------------- match over

    public bool RematchContains(Vector2 screenPoint)
    {
        if (rematchButton == null || !rematchButton.gameObject.activeInHierarchy) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rematchButton, screenPoint, null);
    }

    public void SetRematchHover(bool hovered)
    {
        if (rematchButtonImage != null) rematchButtonImage.color = hovered ? buttonHover : buttonNormal;
    }
}
