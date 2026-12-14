using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// One local player: physics movement, jumping, aiming, health, ammo and card stats.
/// Size, run speed, jump and gravity come from <see cref="GameTuning"/> (the numbers stored on the scene's
/// Player object are ignored). The maps have no side walls: a player who walks or falls out of the map is eliminated.
/// SurvivalGame clones the scene's Player once per joined player and calls
/// <see cref="Configure"/> to give each clone its own input devices.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Visuals and collision")]
    [SerializeField] private Transform arm;
    [SerializeField] private float bodyRadius = 0.4f;
    [SerializeField] private float armLength = 0.18f;
    [SerializeField] private LayerMask groundLayers = 1 << 6;

    // The ground probe below the feet was tuned for the v0.8 player scale; it shrinks with the player.
    private const float ProbeReferenceScale = 0.7f;
    private const float StickAimDeadzoneSqr = 0.16f;
    private const float HitFlashSeconds = 0.12f;

    private Rigidbody2D body;
    private CapsuleCollider2D capsule;
    private Camera viewCamera;
    private SpriteRenderer bodyRenderer;
    private Vector3 baseScale = Vector3.one;
    private float baseGravity = 1f;

    private InputActionAsset controls;
    private InputActionMap playerActions;
    private InputAction moveLeft;
    private InputAction moveRight;
    private InputAction jump;
    private InputAction aim;
    private InputAction aimStick;
    private InputAction cardLeft;
    private InputAction cardRight;
    private InputAction menuClick;
    private InputAction shoot;
    private bool usesMouse;

    private float moveInput;
    private bool jumpQueued;
    private int airJumpsLeft;
    private bool lastStandReady;
    private float flashTimer;

    /// <summary>Zero-based slot; the player is shown as "Player" + (Index + 1).</summary>
    public int Index { get; private set; }
    public string DisplayName => "Player" + (Index + 1);
    public Color PlayerColor { get; private set; } = Color.white;
    public PlayerStats Stats { get; private set; } = new PlayerStats();
    public float Health { get; private set; }
    public float MaxHealth => Stats.MaxHealth;
    /// <summary>Rounds left in the magazine; refilled at the start of every round.</summary>
    public int Ammo { get; private set; }
    public int MaxAmmo => Stats.MaxAmmo;
    public bool IsAlive => Health > 0f;
    public Vector2 AimDirection { get; private set; } = Vector2.right;
    public bool UsesMouse => usesMouse;

    // Used by CharacterVisuals.
    public float BaseSpeed => GameTuning.MoveSpeed;
    public float CurrentSpeed => GameTuning.MoveSpeed * Stats.MoveSpeedFactor;
    public float HorizontalInput => moveInput;
    public bool GroundedForAnimation => capsule != null && IsGrounded();

    /// <summary>Top of the collider in world space, used to place the name tag.</summary>
    public float TopWorldY => capsule != null ? capsule.bounds.max.y : transform.position.y + 0.5f;

    // Hold-to-fire; GunShooter decides when a bullet actually leaves the gun.
    public bool ShootHeld => shoot != null && shoot.IsPressed();
    public bool CardLeftPressedThisFrame => cardLeft != null && cardLeft.WasPressedThisFrame();
    public bool CardRightPressedThisFrame => cardRight != null && cardRight.WasPressedThisFrame();

    // Mouse clicks only count for the player who owns the keyboard and mouse.
    public bool MenuClickPressedThisFrame =>
        usesMouse && menuClick != null && menuClick.WasPressedThisFrame();

    public Vector2 PointerPosition => aim != null ? aim.ReadValue<Vector2>() : Vector2.zero;

    public Transform Arm => arm;

    /// <summary>
    /// Gives this player a colour, its stats and its own copy of the controls that only
    /// listens to <paramref name="devices"/> (a gamepad, or keyboard + mouse).
    /// </summary>
    public void Configure(int index, Color color, InputDevice[] devices, PlayerStats stats)
    {
        Index = index;
        PlayerColor = color;
        Stats = stats;

        InputActionAsset asset =
            Resources.Load<InputActionAsset>("FightYourFriendsControls");

        if (asset == null)
        {
            Debug.LogError(
                "Controls asset missing: " +
                "Assets/Resources/FightYourFriendsControls.inputactions"
            );
            enabled = false;
            return;
        }

        if (controls != null) Destroy(controls);
        controls = Instantiate(asset);
        controls.devices = devices;

        usesMouse = false;
        foreach (InputDevice device in devices)
            if (device is Mouse) usesMouse = true;

        playerActions = controls.FindActionMap("Player", true);
        moveLeft = playerActions.FindAction("MoveLeft", true);
        moveRight = playerActions.FindAction("MoveRight", true);
        jump = playerActions.FindAction("Jump", true);
        aim = playerActions.FindAction("Aim", true);
        aimStick = playerActions.FindAction("AimStick", true);
        cardLeft = playerActions.FindAction("CardLeft", true);
        cardRight = playerActions.FindAction("CardRight", true);
        menuClick = playerActions.FindAction("MenuClick", true);
        shoot = playerActions.FindAction("Shoot", true);

        if (isActiveAndEnabled) playerActions.Enable();
    }

    /// <summary>
    /// Revives the player at full health and full ammo, standing with their feet at <paramref name="feetPosition"/>
    /// (the top of a platform), applies their card stats (size, gravity, health) and clears any leftover input.
    /// </summary>
    public void PrepareForRound(Vector2 feetPosition, bool faceRight)
    {
        // Activating first guarantees Awake has cached the components below.
        gameObject.SetActive(true);

        transform.localScale = baseScale * Stats.SizeScale;
        body.gravityScale = baseGravity * Stats.GravityFactor;

        Health = Stats.MaxHealth;
        Ammo = Stats.MaxAmmo;
        lastStandReady = Stats.LastStand;
        airJumpsLeft = Stats.AirJumpCount;
        flashTimer = 0f;
        ClearBufferedMovement();

        // Place the collider's bottom just above the platform, whatever the player's size is.
        float feetLocal = capsule.offset.y - capsule.size.y * 0.5f;
        float y = feetPosition.y - feetLocal * transform.localScale.y + 0.05f;
        Vector2 position = new Vector2(feetPosition.x, y);
        transform.position = new Vector3(position.x, position.y, 0f);
        body.position = position;
        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;

        AimDirection = faceRight ? Vector2.right : Vector2.left;
        ApplyAimToArm();
        ApplyBodyColor(false);
        Physics2D.SyncTransforms();
    }

    /// <summary>Spends one round of ammo. Returns false (and spends nothing) when the magazine is empty.</summary>
    public bool TrySpendAmmo()
    {
        if (Ammo <= 0) return false;
        Ammo--;
        return true;
    }

    public void ClearBufferedMovement()
    {
        moveInput = 0f;
        jumpQueued = false;
    }

    /// <summary>Applies damage. A shooter is credited so Vampire lifesteal works; hazards pass null.</summary>
    public void TakeDamage(float amount, PlayerController attacker)
    {
        if (!IsAlive || amount <= 0f) return;
        if (SurvivalGame.Instance == null || !SurvivalGame.Instance.IsPlaying) return;

        float remaining = Health - amount;
        if (remaining <= 0f && lastStandReady)
        {
            lastStandReady = false;
            remaining = MaxHealth * 0.25f;
        }
        remaining = Mathf.Max(0f, remaining);
        float dealt = Health - remaining;
        Health = remaining;
        flashTimer = HitFlashSeconds;

        if (attacker != null && attacker != this && attacker.IsAlive && attacker.Stats.LifestealFraction > 0f)
            attacker.Heal(dealt * attacker.Stats.LifestealFraction);

        if (Health <= 0f) Die();
    }

    public void Heal(float amount)
    {
        if (!IsAlive || amount <= 0f) return;
        Health = Mathf.Min(MaxHealth, Health + amount);
    }

    /// <summary>Eliminates the player at once, ignoring Last Stand (used when they fall out of the map).</summary>
    public void FallOut()
    {
        if (!IsAlive) return;
        if (SurvivalGame.Instance == null || !SurvivalGame.Instance.IsPlaying) return;
        Die();
    }

    private void Die()
    {
        Health = 0f;
        if (bodyRenderer != null)
            HitPop.Spawn(bodyRenderer.sprite, transform.position, bodyRenderer.transform.lossyScale);
        // Report first so the round can end, then hide the player until the next round.
        if (SurvivalGame.Instance != null) SurvivalGame.Instance.PlayerDied(this);
        gameObject.SetActive(false);
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        capsule = GetComponent<CapsuleCollider2D>();
        viewCamera = Camera.main;
        // The scene's Player is only a template; the tuned scale and gravity apply to every clone.
        baseScale = Vector3.one * GameTuning.PlayerScale;
        baseGravity = GameTuning.GravityScale;

        Transform bodyArt = transform.Find("Body");
        if (bodyArt != null) bodyRenderer = bodyArt.GetComponent<SpriteRenderer>();

        // This scene's platforms are on Ground (layer 6). A blank mask makes
        // both jumping and the grounded walk animation impossible.
        if (groundLayers.value == 0)
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            groundLayers = 1 << (groundLayer >= 0 ? groundLayer : 6);
            Debug.LogWarning("PlayerController: Ground Layers was empty; using the scene's Ground layer.", this);
        }
    }

    private void OnEnable()
    {
        if (playerActions != null)
            playerActions.Enable();
    }

    private void OnDisable()
    {
        if (playerActions != null)
            playerActions.Disable();
    }

    private void OnDestroy()
    {
        if (controls != null)
            Destroy(controls);
    }

    private void Update()
    {
        UpdateHitFlash();

        if (playerActions == null)
            return;

        if (SurvivalGame.Instance == null || !SurvivalGame.Instance.IsPlaying)
        {
            ClearBufferedMovement();
            return;
        }

        if (Stats.Regen > 0f)
            Heal(Stats.Regen * Time.deltaTime);

        moveInput = (moveRight.IsPressed() ? 1f : 0f)
                  - (moveLeft.IsPressed() ? 1f : 0f);

        bool grounded = IsGrounded();
        if (grounded)
            airJumpsLeft = Stats.AirJumpCount;

        // Press jump, then apply it in FixedUpdate. Air jumps come from the Wings card.
        if (jump.WasPressedThisFrame())
        {
            if (grounded)
            {
                jumpQueued = true;
            }
            else if (airJumpsLeft > 0)
            {
                airJumpsLeft--;
                jumpQueued = true;
            }
        }

        UpdateAim();
    }

    private void FixedUpdate()
    {
        if (SurvivalGame.Instance == null || !SurvivalGame.Instance.IsPlaying)
            return;

        Vector2 velocity = body.linearVelocity;
        velocity.x = moveInput * CurrentSpeed;

        if (jumpQueued)
        {
            velocity.y = GameTuning.JumpSpeed * Stats.JumpFactor;
            jumpQueued = false;
        }

        body.linearVelocity = velocity;

        // No invisible walls: leave the map (sideways or downwards) and you are out.
        ArenaView arena = ArenaView.Current;
        if (arena != null && arena.IsFallenOut(body.position)) FallOut();
    }

    private bool IsGrounded()
    {
        Bounds bounds = capsule.bounds;
        float probe = Mathf.Clamp(transform.localScale.y / ProbeReferenceScale, 0.3f, 3f);
        Vector2 origin = new Vector2(
            bounds.center.x,
            bounds.min.y + 0.08f * probe
        );

        Vector2 size = new Vector2(
            bounds.size.x * 0.8f,
            0.08f * probe
        );

        return Physics2D.BoxCast(
            origin,
            size,
            0f,
            Vector2.down,
            0.12f * probe,
            groundLayers
        ).collider != null;
    }

    private void UpdateAim()
    {
        if (usesMouse && Mouse.current != null)
        {
            if (viewCamera == null)
                viewCamera = Camera.main;

            if (viewCamera != null)
            {
                Vector3 screen = aim.ReadValue<Vector2>();
                screen.z = -viewCamera.transform.position.z;

                Vector2 direction =
                    (Vector2)(viewCamera.ScreenToWorldPoint(screen) - transform.position);

                if (direction.sqrMagnitude > 0.0001f)
                    AimDirection = direction.normalized;
            }
        }
        else if (aimStick != null)
        {
            // Right stick aims; releasing it keeps the last direction.
            Vector2 stick = aimStick.ReadValue<Vector2>();
            if (stick.sqrMagnitude > StickAimDeadzoneSqr)
                AimDirection = stick.normalized;
        }

        ApplyAimToArm();
    }

    private void ApplyAimToArm()
    {
        if (arm == null)
            return;

        Vector2 direction = AimDirection;
        arm.localPosition =
            direction * (bodyRadius + armLength * 0.5f - 0.02f);

        arm.localRotation = Quaternion.Euler(
            0f,
            0f,
            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg
        );
    }

    private void UpdateHitFlash()
    {
        if (flashTimer <= 0f)
            return;

        flashTimer -= Time.unscaledDeltaTime;
        ApplyBodyColor(flashTimer > 0f);
    }

    private void ApplyBodyColor(bool flashing)
    {
        if (bodyRenderer == null)
            return;

        bodyRenderer.color = flashing
            ? new Color(1f, 0.25f, 0.25f, 1f)
            : Color.Lerp(Color.white, PlayerColor, 0.6f);
    }
}
