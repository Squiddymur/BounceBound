using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Modular 2D Precision Platformer Controller ("Bouncebound"):
    /// - Snappy Walk/Run acceleration & friction
    /// - Variable Jump Height, Coyote Time, Jump Buffer, & 1x Mid-Air Double Jump
    /// - Horizontal & Downward Dash (Upward Dash disabled so vertical ascent relies on Double Jump & Pogo)
    /// - Down-Dash + Pogo ("Super Pogo"): 2x Pogo bounce distance when pogoing from a downward dash
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("1. Walk / Run")]
        [SerializeField] private float moveSpeed = 9.0f;
        [SerializeField] private float acceleration = 65.0f;
        [SerializeField] private float friction = 45.0f;

        [Header("2. Jump & Double Jump")]
        [SerializeField] private float jumpForce = 16.5f;
        [SerializeField] private float doubleJumpForce = 15.5f;
        [SerializeField, Range(0.1f, 0.9f)] private float jumpCutMultiplier = 0.5f;
        [SerializeField] private float coyoteTime = 0.12f;
        [SerializeField] private float jumpBufferTime = 0.12f;
        [SerializeField] private int maxAirJumps = 1;
        [SerializeField] private float baseGravityScale = 4.0f;
        [SerializeField] private float maxFallSpeed = 24.0f;

        [Header("3. Dash & Mid-Air Dash (Horizontal & Downward Only)")]
        [SerializeField] private float dashSpeed = 24.0f;
        [SerializeField] private float dashDuration = 0.15f;
        [SerializeField] private int maxDashes = 1;

        [Header("4. Downward Slash & Pogo Bounce")]
        [SerializeField] private float pogoImpulseForce = 17.0f;
        [Tooltip("Multiplier for Pogo bounce vertical distance when Pogo is performed from a Downward Dash (2.0 = 2x bounce distance).")]
        [SerializeField] private float downDashPogoDistanceMultiplier = 2.0f;
        [Tooltip("Time window (seconds) from starting a Downward Dash during which a Pogo bounce grants 2x distance.")]
        [SerializeField] private float downDashPogoWindow = 0.40f;
        [SerializeField] private Vector2 pogoCheckOffset = new(0f, -0.62f);
        [SerializeField] private Vector2 pogoCheckSize = new(1.2f, 0.6f);
        [SerializeField] private float pogoCooldown = 0.20f;
        [SerializeField] private float slashActiveDuration = 0.09f;

        [Header("Layers & Detection")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask pogoLayer;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private LayerMask hazardLayer;
        [SerializeField] private Vector2 groundCheckSize = new(0.72f, 0.12f);
        [SerializeField] private float groundCheckOffsetY = -0.50f;

        [Header("Squash & Stretch + Feedback References")]
        [SerializeField] private Vector3 pogoSquashStretch = new(0.7f, 1.3f, 1f);
        [SerializeField] private float squashRecoverySpeed = 14.0f;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private ParticleSystem pogoParticleTemplate;
        [SerializeField] private CameraFollow2D cameraFollow;
        [SerializeField] private SpriteRenderer slashIndicatorRenderer;
        [SerializeField] private PlayerSpriteAnimator spriteAnimator;
        [SerializeField] private PlayerCombat playerCombat;

        [Header("Debug Logging")]
        [SerializeField] private bool enableMechanicDebugLogs = true;

        private Rigidbody2D m_Rb;
        private BoxCollider2D m_Collider;
        private SpriteRenderer m_SpriteRenderer;

        private ContactFilter2D m_GroundContactFilter;
        private ContactFilter2D m_PogoContactFilter;
        private readonly Collider2D[] m_OverlapBuffer = new Collider2D[8];

        private Vector2 m_BaseColliderSize = new(0.8f, 0.95f);
        private Vector3 m_SpawnPosition;
        private Color m_BasePlayerColor = new Color32(0xFF, 0x6B, 0x4A, 0xFF);

        // Input state
        private Vector2 m_MoveInput;
        private bool m_JumpReleaseQueued;
        private bool m_DashQueued;
        private bool m_AttackQueued;

        // Mobility state
        private int m_FacingDirection = 1;
        private bool m_IsGrounded;
        private bool m_IsJumpAscending;
        private float m_CoyoteTimer;
        private float m_JumpBufferTimer;
        private int m_AirJumpsRemaining;
        private int m_DashesRemaining;

        // Dash state
        private bool m_IsDashing;
        private float m_DashTimer;
        private Vector2 m_DashDirection;
        private float m_DownDashPogoWindowTimer;

        // Pogo slash & knockback state
        private float m_PogoCooldownTimer;
        private float m_SlashActiveTimer;
        private float m_SlashVisualTimer;
        private float m_KnockbackLockTimer;
        private float m_PostPogoDownDashLockTimer;
        private bool m_BouncedThisFixedStep;
        private bool m_LastPogoWasSuper;
        private bool m_IsDeathFrozen;

        // Procedural audio clips
        private AudioClip m_JumpClip;
        private AudioClip m_DashClip;
        private AudioClip m_PogoClip;
        private AudioClip m_SuperPogoClip;

        private Vector2 Velocity
        {
#if UNITY_6000_0_OR_NEWER
            get => m_Rb.linearVelocity;
            set => m_Rb.linearVelocity = value;
#else
            get => m_Rb.velocity;
            set => m_Rb.velocity = value;
#endif
        }

        public bool IsGrounded => m_IsGrounded;
        public int DashesRemaining => m_DashesRemaining;
        public int AirJumpsRemaining => m_AirJumpsRemaining;
        public int FacingDirection => m_FacingDirection;
        public bool IsDownwardDashing => (m_IsDashing && m_DashDirection.y < -0.1f) || m_DownDashPogoWindowTimer > 0f;
        public bool IsPogoSlashActive => m_SlashActiveTimer > 0f || (spriteAnimator != null && spriteAnimator.IsPogoHitboxActive);

        public void ConfigureReferences(
            LayerMask groundMask,
            LayerMask pogoMask,
            LayerMask hazardMask,
            AudioSource source,
            ParticleSystem pogoParticles,
            CameraFollow2D camFollow,
            SpriteRenderer slashVisual,
            PlayerSpriteAnimator animator = null,
            LayerMask enemyMask = default,
            PlayerCombat combat = null)
        {
            groundLayer = groundMask;
            pogoLayer = pogoMask;
            hazardLayer = hazardMask;
            if (enemyMask.value != 0)
            {
                enemyLayer = enemyMask;
            }
            audioSource = source;
            pogoParticleTemplate = pogoParticles;
            cameraFollow = camFollow;
            slashIndicatorRenderer = slashVisual;
            if (animator != null)
            {
                spriteAnimator = animator;
            }
            if (combat != null)
            {
                playerCombat = combat;
            }
        }

        private void Awake()
        {
            // Self-healing guard: if Player has a duplicate PlayerController2D (caused by RequireComponent ordering),
            // immediately disable and destroy the unconfigured duplicate so two controllers never fight over Velocity!
            PlayerController2D[] controllers = GetComponents<PlayerController2D>();
            if (controllers.Length > 1)
            {
                PlayerController2D primary = controllers[0];
                for (int i = 0; i < controllers.Length; i++)
                {
                    if (controllers[i].pogoParticleTemplate != null || controllers[i].groundLayer.value != 0)
                    {
                        primary = controllers[i];
                    }
                }

                if (this != primary)
                {
                    enabled = false;
                    Destroy(this);
                    return;
                }
            }

            m_Rb = GetComponent<Rigidbody2D>();
            m_Collider = GetComponent<BoxCollider2D>();
            m_SpriteRenderer = GetComponent<SpriteRenderer>();

            if (spriteAnimator == null)
            {
                spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            }

            if (playerCombat == null && !TryGetComponent(out playerCombat))
            {
                playerCombat = gameObject.AddComponent<PlayerCombat>();
            }

            if (!TryGetComponent<PlayerHealth>(out _))
            {
                gameObject.AddComponent<PlayerHealth>();
            }

            if (FindFirstObjectByType<HealthUI>() == null)
            {
                var hudGo = new GameObject("HUD_Canvas");
                hudGo.AddComponent<HealthUI>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }

            if (pogoParticleTemplate != null)
            {
                GameJuice.ConfigurePogoBurstParticleSystem(pogoParticleTemplate, playOnAwake: false);
            }

            if (cameraFollow == null && Camera.main != null)
            {
                cameraFollow = Camera.main.GetComponent<CameraFollow2D>();
            }

            // Enforce exact 2D precision platformer physics settings
            m_Rb.bodyType = RigidbodyType2D.Dynamic;
            m_Rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            m_Rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            m_Rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            m_Rb.gravityScale = baseGravityScale;

            if (m_Collider.sharedMaterial == null)
            {
                var zeroFriction = new PhysicsMaterial2D("Runtime_ZeroFriction")
                {
                    friction = 0f,
                    bounciness = 0f
                };
                m_Collider.sharedMaterial = zeroFriction;
            }

            if (spriteAnimator != null)
            {
                m_BaseColliderSize = new Vector2(0.8f, 0.95f);
                m_Collider.size = m_BaseColliderSize;
                groundCheckSize = new Vector2(0.72f, 0.12f);
                groundCheckOffsetY = -0.50f;
                pogoCheckOffset = new Vector2(0f, -0.62f);
                pogoCheckSize = new Vector2(1.2f, 0.6f);
            }
            else
            {
                m_BaseColliderSize = m_Collider.size;
            }

            m_SpawnPosition = transform.position;
            if (m_SpriteRenderer != null)
            {
                if (spriteAnimator != null)
                {
                    m_SpriteRenderer.color = Color.white;
                    m_BasePlayerColor = Color.white;
                }
                else
                {
                    m_BasePlayerColor = m_SpriteRenderer.color;
                }
            }

            if (groundLayer.value == 0)
            {
                int idx = LayerMask.NameToLayer("Ground");
                groundLayer = idx >= 0 ? (1 << idx) : ~0;
            }

            if (pogoLayer.value == 0)
            {
                int idx = LayerMask.NameToLayer("PogoObject");
                if (idx >= 0) pogoLayer = 1 << idx;
            }

            if (enemyLayer.value == 0)
            {
                int idx = LayerMask.NameToLayer("Enemy");
                if (idx >= 0) enemyLayer = 1 << idx;
            }

            if (hazardLayer.value == 0)
            {
                int idx = LayerMask.NameToLayer("Hazard");
                if (idx >= 0) hazardLayer = 1 << idx;
            }

            m_GroundContactFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = groundLayer,
                useTriggers = false
            };

            m_PogoContactFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = pogoLayer | enemyLayer,
                useTriggers = true
            };

            m_AirJumpsRemaining = maxAirJumps;
            m_DashesRemaining = maxDashes;

            m_JumpClip = GameJuice.CreateProceduralTone("SFX_Jump", 280f, 560f, 0.09f, 0.20f);
            m_DashClip = GameJuice.CreateProceduralTone("SFX_Dash", 480f, 160f, 0.11f, 0.22f);
            m_PogoClip = GameJuice.CreateProceduralTone("SFX_PogoBounce", 360f, 880f, 0.12f, 0.28f);
            m_SuperPogoClip = GameJuice.CreateProceduralTone("SFX_SuperPogoBounce", 440f, 1240f, 0.16f, 0.34f);

            if (slashIndicatorRenderer != null)
            {
                slashIndicatorRenderer.enabled = false;
            }
        }

        private void Update()
        {
            if (m_IsDeathFrozen || Time.timeScale <= 0f)
            {
                return;
            }

            ReadPlayerInput();
            UpdateTimers(Time.deltaTime);

            if (spriteAnimator != null)
            {
                spriteAnimator.UpdateLocomotionState(m_IsGrounded, Velocity, m_MoveInput.x, m_FacingDirection);
            }

            UpdateVisualSquashAndSlashIndicator(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (m_IsDeathFrozen)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            m_BouncedThisFixedStep = false;

            UpdateGroundedState();

            if (m_KnockbackLockTimer > 0f)
            {
                m_KnockbackLockTimer -= dt;
                m_DashQueued = false;
                m_AttackQueued = false;
                m_JumpReleaseQueued = false;
                ClampFallVelocity();
                return;
            }

            if (m_DashQueued && m_DashesRemaining > 0 && !m_IsDashing)
            {
                // If the player presses Down + Dash right after a Pogo Bounce already triggered (within 0.25s),
                // NEVER start a downward dash that cancels the upward Pogo bounce! Instead, upgrade the bounce to 2x Super Pogo!
                if (m_PostPogoDownDashLockTimer > 0f && m_MoveInput.y < -0.25f)
                {
                    if (!m_LastPogoWasSuper && downDashPogoDistanceMultiplier > 1f)
                    {
                        m_LastPogoWasSuper = true;
                        float superVel = pogoImpulseForce * Mathf.Sqrt(downDashPogoDistanceMultiplier);
                        if (Velocity.y < superVel)
                        {
                            Velocity = new Vector2(Velocity.x, superVel);
                        }

                        PlayClip(m_SuperPogoClip != null ? m_SuperPogoClip : m_PogoClip);
                    }
                }
                else
                {
                    StartDash();
                }
            }
            m_DashQueued = false;

            HandleDownwardSlashAndPogo(dt);

            // If Pogo Bounce executed on this physics step, return immediately so nothing overwrites the upward bounce velocity!
            if (m_BouncedThisFixedStep)
            {
                m_JumpReleaseQueued = false;
                return;
            }

            if (m_IsDashing)
            {
                UpdateActiveDash(dt);
                m_JumpReleaseQueued = false;
                return;
            }

            HandleJumpAndVariableHeight();
            HandleHorizontalMovement(dt);
            ClampFallVelocity();
        }

        private void ReadPlayerInput()
        {
            Vector2 move = Vector2.zero;
            bool jumpPressed = false;
            bool jumpReleased = false;
            bool dashPressed = false;
            bool attackPressed = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                float x = 0f;
                float y = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
                move = new Vector2(x, y);

                jumpPressed |= kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame;
                jumpReleased |= kb.spaceKey.wasReleasedThisFrame || kb.zKey.wasReleasedThisFrame;

                dashPressed |= kb.leftShiftKey.wasPressedThisFrame
                            || kb.rightShiftKey.wasPressedThisFrame
                            || kb.kKey.wasPressedThisFrame
                            || kb.cKey.wasPressedThisFrame;

                attackPressed |= kb.jKey.wasPressedThisFrame
                              || kb.xKey.wasPressedThisFrame
                              || kb.enterKey.wasPressedThisFrame;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                attackPressed |= mouse.leftButton.wasPressedThisFrame;
                dashPressed |= mouse.rightButton.wasPressedThisFrame;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                Vector2 dpad = pad.dpad.ReadValue();
                Vector2 padMove = stick.sqrMagnitude >= dpad.sqrMagnitude ? stick : dpad;
                if (padMove.sqrMagnitude > move.sqrMagnitude)
                {
                    move = padMove;
                }

                jumpPressed |= pad.buttonSouth.wasPressedThisFrame;
                jumpReleased |= pad.buttonSouth.wasReleasedThisFrame;
                attackPressed |= pad.buttonWest.wasPressedThisFrame;
                dashPressed |= pad.buttonEast.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            jumpPressed = Input.GetButtonDown("Jump") || Input.GetKeyDown(KeyCode.Z);
            jumpReleased = Input.GetButtonUp("Jump") || Input.GetKeyUp(KeyCode.Z);
            dashPressed = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.K) || Input.GetKeyDown(KeyCode.C) || Input.GetMouseButtonDown(1);
            attackPressed = Input.GetButtonDown("Fire1") || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.X);
#endif

            m_MoveInput = Vector2.ClampMagnitude(move, 1f);
            if (Mathf.Abs(m_MoveInput.x) > 0.05f && !m_IsDashing)
            {
                m_FacingDirection = m_MoveInput.x > 0f ? 1 : -1;
            }

            if (jumpPressed)
            {
                m_JumpBufferTimer = jumpBufferTime;
            }

            if (jumpReleased)
            {
                m_JumpReleaseQueued = true;
            }

            if (dashPressed)
            {
                m_DashQueued = true;
            }

            if (attackPressed)
            {
                m_AttackQueued = true;
            }
        }

        private void UpdateTimers(float dt)
        {
            if (m_CoyoteTimer > 0f) m_CoyoteTimer -= dt;
            if (m_JumpBufferTimer > 0f) m_JumpBufferTimer -= dt;
            if (m_PogoCooldownTimer > 0f) m_PogoCooldownTimer -= dt;
            if (m_DownDashPogoWindowTimer > 0f) m_DownDashPogoWindowTimer -= dt;
            if (m_PostPogoDownDashLockTimer > 0f) m_PostPogoDownDashLockTimer -= dt;

            if (m_SlashVisualTimer > 0f)
            {
                m_SlashVisualTimer -= dt;
                if (m_SlashVisualTimer <= 0f && slashIndicatorRenderer != null)
                {
                    slashIndicatorRenderer.enabled = false;
                }
            }
        }

        private void UpdateGroundedState()
        {
            Vector2 checkPos = (Vector2)transform.position + new Vector2(0f, groundCheckOffsetY);
            int hitCount = Physics2D.OverlapBox(checkPos, groundCheckSize, 0f, m_GroundContactFilter, m_OverlapBuffer);

            bool touchingGround = false;
            for (int i = 0; i < hitCount; i++)
            {
                if (m_OverlapBuffer[i] != null && m_OverlapBuffer[i] != m_Collider)
                {
                    touchingGround = true;
                    break;
                }
            }

            // Avoid false re-grounding on the very first frame of jumping upward
            m_IsGrounded = touchingGround && Velocity.y <= 0.15f;

            if (m_IsGrounded)
            {
                m_CoyoteTimer = coyoteTime;
                m_AirJumpsRemaining = maxAirJumps;
                m_DashesRemaining = maxDashes; // Dash resets on Ground (and on Pogo Bounce)
                m_DownDashPogoWindowTimer = 0f;
                m_IsJumpAscending = false;
            }
        }

        private void HandleHorizontalMovement(float dt)
        {
            float targetSpeed = m_MoveInput.x * moveSpeed;
            float rate = Mathf.Abs(targetSpeed) > 0.01f ? acceleration : friction;
            float nextVelX = Mathf.MoveTowards(Velocity.x, targetSpeed, rate * dt);
            Velocity = new Vector2(nextVelX, Velocity.y);
        }

        private void HandleJumpAndVariableHeight()
        {
            // 1. Ground / Coyote Time Jump
            if (m_JumpBufferTimer > 0f && m_CoyoteTimer > 0f)
            {
                Velocity = new Vector2(Velocity.x, jumpForce);
                m_JumpBufferTimer = 0f;
                m_CoyoteTimer = 0f;
                m_IsGrounded = false;
                m_IsJumpAscending = true;

                ApplySquashStretch(new Vector3(0.82f, 1.18f, 1f));
                if (spriteAnimator != null)
                {
                    spriteAnimator.PlayJump();
                }

                PlayClip(m_JumpClip);
                LogMechanic("Jump State | Lompat dari tanah");
            }
            // 2. Mid-Air Double Jump (strictly consumes air jump quota in mid-air)
            else if (m_JumpBufferTimer > 0f && !m_IsGrounded && m_CoyoteTimer <= 0f && m_AirJumpsRemaining > 0)
            {
                m_AirJumpsRemaining--;
                Velocity = new Vector2(Velocity.x, doubleJumpForce);
                m_JumpBufferTimer = 0f;
                m_IsJumpAscending = true;

                ApplySquashStretch(new Vector3(0.80f, 1.22f, 1f));
                if (spriteAnimator != null)
                {
                    spriteAnimator.PlayDoubleJump();
                }

                PlayClip(m_JumpClip);
                LogMechanic("Double Jump State | Double Jump berhasil di udara");
            }

            // 3. Variable Jump Height (early button release halves upward jump velocity)
            if (m_JumpReleaseQueued)
            {
                if (m_IsJumpAscending && Velocity.y > 0f)
                {
                    Velocity = new Vector2(Velocity.x, Velocity.y * jumpCutMultiplier);
                    m_IsJumpAscending = false;
                }

                m_JumpReleaseQueued = false;
            }

            if (Velocity.y <= 0f)
            {
                m_IsJumpAscending = false;
            }
        }

        private void StartDash()
        {
            m_DashesRemaining--;
            m_IsDashing = true;
            m_IsJumpAscending = false;
            m_DashTimer = dashDuration;

            // Snap input to Horizontal or Downward directions ONLY (Upward Dash disabled so vertical gain uses Double Jump / Pogo)
            float snapX = Mathf.Abs(m_MoveInput.x) > 0.25f ? Mathf.Sign(m_MoveInput.x) : 0f;
            float snapY = m_MoveInput.y < -0.25f ? -1f : 0f;
            Vector2 dir = new Vector2(snapX, snapY);
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = new Vector2(m_FacingDirection, 0f);
            }

            m_DashDirection = dir.normalized;
            m_Rb.gravityScale = 0f;
            Velocity = m_DashDirection * dashSpeed;

            if (m_DashDirection.y < -0.1f)
            {
                // Record downward dash window so pressing Attack (Pogo Slash) during or shortly after
                // the downward dash triggers the 2x Super Pogo bounce & 2x Critical Damage.
                // Do NOT auto-activate the Pogo hitbox unless the player actually presses Attack.
                m_DownDashPogoWindowTimer = downDashPogoWindow;
            }
            else
            {
                m_DownDashPogoWindowTimer = 0f;
            }

            ApplySquashStretch(Mathf.Abs(m_DashDirection.x) >= Mathf.Abs(m_DashDirection.y)
                ? new Vector3(1.28f, 0.75f, 1f)
                : new Vector3(0.75f, 1.28f, 1f));
            if (spriteAnimator != null)
            {
                spriteAnimator.PlayDash(true);
            }

            PlayClip(m_DashClip);
            LogMechanic($"Dash State | {(m_IsGrounded ? "Ground Dash" : "Mid-Air Dash")} | dir=({m_DashDirection.x:F1}, {m_DashDirection.y:F1})");
        }

        private void UpdateActiveDash(float dt)
        {
            m_DashTimer -= dt;
            Velocity = m_DashDirection * dashSpeed;

            if (m_DashTimer <= 0f)
            {
                EndDash(dampVerticalExit: true);
            }
        }

        private void EndDash(bool dampVerticalExit)
        {
            m_IsDashing = false;
            m_Rb.gravityScale = baseGravityScale;

            if (spriteAnimator != null)
            {
                spriteAnimator.PlayDash(false);
            }

            if (dampVerticalExit && Velocity.y > jumpForce * 0.6f)
            {
                Velocity = new Vector2(Velocity.x, Velocity.y * 0.55f);
            }
        }

        private void HandleDownwardSlashAndPogo(float dt)
        {
            bool holdingDown = m_MoveInput.y < -0.35f;
            bool inDownDashWindow = (m_IsDashing && m_DashDirection.y < -0.1f) || m_DownDashPogoWindowTimer > 0f;

            if (m_AttackQueued)
            {
                m_AttackQueued = false;

                // Downward Slash requires being airborne, holding Down (or in a Downward Dash window), and off Pogo cooldown
                if (!m_IsGrounded && (holdingDown || inDownDashWindow))
                {
                    if (m_PogoCooldownTimer <= 0f)
                    {
                        m_PogoCooldownTimer = pogoCooldown;
                        // Cover Pogo Frames 0..2 (~0.16s at 18fps) plus any active downward dash duration
                        float baseWindow = Mathf.Max(slashActiveDuration, 0.16f);
                        m_SlashActiveTimer = (m_IsDashing && m_DashDirection.y < -0.1f)
                            ? Mathf.Max(baseWindow, m_DashTimer + baseWindow)
                            : baseWindow;

                        if (spriteAnimator != null)
                        {
                            spriteAnimator.PlayPogo();
                        }

                        ShowSlashVisual();
                        LogMechanic(inDownDashWindow
                            ? "Pogo State | Melakukan Pogo Slash (Down-Dash Window Aktif)"
                            : "Pogo State | Melakukan Pogo Slash");
                    }
                }
                else if (playerCombat != null)
                {
                    // Normal Horizontal Sword Attack (on ground or in air without holding Down)
                    playerCombat.TryExecuteNormalHorizontalAttack(m_FacingDirection);
                }
            }

            bool animatorHitboxActive = spriteAnimator != null && spriteAnimator.IsPogoHitboxActive;
            if (m_SlashActiveTimer <= 0f && !animatorHitboxActive)
            {
                return;
            }

            if (m_SlashActiveTimer > 0f)
            {
                m_SlashActiveTimer -= dt;
            }

            Vector2 slashCenter = (Vector2)transform.position + pogoCheckOffset;
            Vector2 checkSize = inDownDashWindow
                ? new Vector2(pogoCheckSize.x + 0.15f, pogoCheckSize.y + 0.45f)
                : pogoCheckSize;
            int hitCount = Physics2D.OverlapBox(slashCenter, checkSize, 0f, m_PogoContactFilter, m_OverlapBuffer);

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = m_OverlapBuffer[i];
                if (hit == null || hit == m_Collider)
                {
                    continue;
                }

                ExecutePogoBounce(hit, slashCenter);
                break; // Strictly 1 hit per swing
            }
        }

        private void ExecutePogoBounce(Collider2D hitCollider, Vector2 slashCenter)
        {
            // Lock out further hits during this swing immediately
            m_SlashActiveTimer = 0f;
            m_PogoCooldownTimer = pogoCooldown;
            m_BouncedThisFixedStep = true;
            m_DashQueued = false;

            bool isDownDashPogo = (m_IsDashing && m_DashDirection.y < -0.1f) || m_DownDashPogoWindowTimer > 0f;
            m_DownDashPogoWindowTimer = 0f;
            m_PostPogoDownDashLockTimer = 0.25f;
            m_LastPogoWasSuper = isDownDashPogo;

            if (m_IsDashing)
            {
                EndDash(dampVerticalExit: false);
            }
            m_IsDashing = false;
            m_DashTimer = 0f;
            m_Rb.gravityScale = baseGravityScale;

            if (spriteAnimator != null)
            {
                spriteAnimator.NotifyPogoHit();
            }

            PogoShard pogoShard = hitCollider.GetComponent<PogoShard>();
            EnemyBase enemyTarget = hitCollider.GetComponent<EnemyBase>();
            if (enemyTarget == null)
            {
                enemyTarget = hitCollider.GetComponentInParent<EnemyBase>();
            }

            float bounceVelocity = (pogoShard != null && pogoShard.OverrideBounceForce > 0f)
                ? pogoShard.OverrideBounceForce
                : pogoImpulseForce;

            // Downward Dash + Pogo doubles the vertical bounce distance (H = v^2 / 2g -> v * sqrt(2))
            if (isDownDashPogo && downDashPogoDistanceMultiplier > 1f)
            {
                bounceVelocity *= Mathf.Sqrt(downDashPogoDistanceMultiplier);
            }

            // Instant upward velocity impulse + un-cuttable bounce arc
            m_IsGrounded = false;
            m_CoyoteTimer = 0f;
            m_IsJumpAscending = false;
            Velocity = new Vector2(Velocity.x * 0.45f, bounceVelocity);

            // Instant Air-Chaining Quota Reset: Dash + Double Jump
            m_DashesRemaining = maxDashes;
            m_AirJumpsRemaining = maxAirJumps;

            // Contact point for procedural flat particle burst
            Vector2 contactPoint = hitCollider.ClosestPoint(slashCenter);
            string targetLabel = hitCollider.name;
            if (enemyTarget != null && enemyTarget.IsAlive)
            {
                targetLabel = $"Enemy ({enemyTarget.name})";
                if (playerCombat != null)
                {
                    playerCombat.ApplyPogoDamageToEnemy(enemyTarget, contactPoint, isDownDashPogo);
                }
                else
                {
                    enemyTarget.TakeDamage(isDownDashPogo ? 2 : 1, transform.position, isCriticalPogo: isDownDashPogo);
                }
            }
            else if (pogoShard != null)
            {
                targetLabel = $"PogoShard ({pogoShard.name})";
                pogoShard.OnPogoHit(contactPoint, pogoParticleTemplate);
            }
            else
            {
                GameJuice.SpawnPogoImpactFX(contactPoint, pogoParticleTemplate);
            }

            LogMechanic($"Pogo Berhasil | Target={targetLabel} | {(isDownDashPogo ? "2x Super Pogo Bounce!" : "Normal Pogo Bounce")} | Dash & Double Jump di-reset");

            if (isDownDashPogo)
            {
                // Stronger feedback for 2x Super Pogo (light hit-stop to avoid feeling like a frame drop)
                GameJuice.TriggerHitStop(0.025f, 0.15f);
                if (cameraFollow != null)
                {
                    cameraFollow.TriggerShake(0.14f, 0.22f);
                }

                ApplySquashStretch(new Vector3(0.58f, 1.48f, 1f));
                PlayClip(m_SuperPogoClip != null ? m_SuperPogoClip : m_PogoClip);
            }
            else
            {
                // Standard Pogo Game Juice stack
                GameJuice.TriggerHitStop(0.02f, 0.18f);
                if (cameraFollow != null)
                {
                    cameraFollow.TriggerShake(0.10f, 0.14f);
                }

                ApplySquashStretch(pogoSquashStretch);
                PlayClip(m_PogoClip);
            }
        }

        private void ClampFallVelocity()
        {
            if (Velocity.y < -maxFallSpeed)
            {
                Velocity = new Vector2(Velocity.x, -maxFallSpeed);
            }
        }

        private void LogMechanic(string message)
        {
            if (enableMechanicDebugLogs)
            {
                Debug.Log($"[Bouncebound Debug] {message}", this);
            }
        }

        private void UpdateVisualSquashAndSlashIndicator(float dt)
        {
            // When PlayerSpriteAnimator drives hand-drawn frames, never mutate root transform.localScale or BoxCollider2D.size
            // every frame (prevents Box2D fixture rebuilds and Rigidbody2D interpolation stutter).
            if (spriteAnimator == null || !spriteAnimator.HasValidSprites)
            {
                Vector3 currentScale = transform.localScale;
                if ((currentScale - Vector3.one).sqrMagnitude > 0.0001f)
                {
                    Vector3 nextScale = Vector3.Lerp(currentScale, Vector3.one, squashRecoverySpeed * dt);
                    ApplyTransformScaleKeepColliderBounds(nextScale);
                }
                else if (currentScale != Vector3.one)
                {
                    ApplyTransformScaleKeepColliderBounds(Vector3.one);
                }
            }

            // Subtle visual tint cue when Air Dash is expended vs ready (preserving alpha from PlayerHealth i-frames)
            if (m_SpriteRenderer != null)
            {
                Color targetColor = m_DashesRemaining > 0
                    ? m_BasePlayerColor
                    : Color.Lerp(m_BasePlayerColor, new Color32(0x94, 0xA3, 0xB8, 0xFF), 0.38f);
                float currentAlpha = m_SpriteRenderer.color.a;
                Color next = Color.Lerp(m_SpriteRenderer.color, targetColor, 18f * dt);
                next.a = currentAlpha;
                m_SpriteRenderer.color = next;
            }
        }

        public void ApplyKnockback(Vector2 knockbackVelocity, float controlLockDuration = 0.15f)
        {
            if (m_IsDashing)
            {
                EndDash(dampVerticalExit: false);
            }

            m_IsGrounded = false;
            m_IsJumpAscending = false;
            m_SlashActiveTimer = 0f;
            m_DownDashPogoWindowTimer = 0f;
            m_KnockbackLockTimer = Mathf.Max(m_KnockbackLockTimer, controlLockDuration);
            Velocity = knockbackVelocity;
        }

        public void PlayExternalClip(AudioClip clip)
        {
            PlayClip(clip);
        }

        public void SetDeathFrozen(bool frozen)
        {
            m_IsDeathFrozen = frozen;
            if (frozen)
            {
                if (m_IsDashing)
                {
                    EndDash(dampVerticalExit: false);
                }

                m_DashQueued = false;
                m_AttackQueued = false;
                m_JumpReleaseQueued = false;
                m_SlashActiveTimer = 0f;
                m_DownDashPogoWindowTimer = 0f;
                Velocity = Vector2.zero;

                if (m_Rb != null)
                {
                    m_Rb.simulated = false;
                }

                if (m_SpriteRenderer != null)
                {
                    m_SpriteRenderer.enabled = false;
                }
            }
            else
            {
                if (m_Rb != null)
                {
                    m_Rb.simulated = true;
                }

                if (m_SpriteRenderer != null)
                {
                    m_SpriteRenderer.enabled = true;
                    Color c = m_SpriteRenderer.color;
                    c.a = 1f;
                    m_SpriteRenderer.color = c;
                }
            }
        }

        private void ApplySquashStretch(Vector3 targetScale)
        {
            if (spriteAnimator != null && spriteAnimator.HasValidSprites)
            {
                return;
            }

            ApplyTransformScaleKeepColliderBounds(targetScale);
        }

        private void ApplyTransformScaleKeepColliderBounds(Vector3 newScale)
        {
            float sx = Mathf.Max(0.2f, Mathf.Abs(newScale.x));
            float sy = Mathf.Max(0.2f, Mathf.Abs(newScale.y));
            transform.localScale = new Vector3(sx, sy, 1f);

            if (m_Collider != null)
            {
                m_Collider.size = new Vector2(m_BaseColliderSize.x / sx, m_BaseColliderSize.y / sy);
            }
        }

        private void ShowSlashVisual()
        {
            if (slashIndicatorRenderer == null)
            {
                return;
            }

            // When PlayerSpriteAnimator has dedicated pogoSprites (which include the cyan sword slash arc), keep placeholder bar hidden
            if (spriteAnimator != null && spriteAnimator.HasValidSprites)
            {
                slashIndicatorRenderer.enabled = false;
                return;
            }

            slashIndicatorRenderer.enabled = true;
            m_SlashVisualTimer = slashActiveDuration;
        }

        private void PlayClip(AudioClip clip)
        {
            if (audioSource != null && clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            bool isHazardTag = false;
            try
            {
                isHazardTag = other.CompareTag("Hazard");
            }
            catch (UnityException)
            {
                // Tag may not exist in custom scenes
            }

            bool isHazardLayer = ((1 << other.gameObject.layer) & hazardLayer.value) != 0;
            if (isHazardTag || isHazardLayer)
            {
                if (TryGetComponent(out PlayerHealth health))
                {
                    health.DieAndRespawn();
                }
                else
                {
                    RespawnPlayer();
                }
            }
        }

        public void SetSpawnPoint(Vector3 worldPosition)
        {
            m_SpawnPosition = worldPosition;
        }

        public void RespawnPlayer()
        {
            if (m_IsDashing)
            {
                EndDash(dampVerticalExit: false);
            }

            transform.position = m_SpawnPosition;
            Velocity = Vector2.zero;
            m_AirJumpsRemaining = maxAirJumps;
            m_DashesRemaining = maxDashes;
            m_JumpBufferTimer = 0f;
            m_CoyoteTimer = 0f;
            m_SlashActiveTimer = 0f;
            m_PogoCooldownTimer = 0f;
            m_DownDashPogoWindowTimer = 0f;
            m_KnockbackLockTimer = 0f;

            ApplySquashStretch(new Vector3(1.25f, 0.75f, 1f));
            if (cameraFollow != null)
            {
                cameraFollow.TriggerShake(0.10f, 0.12f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f);
            Vector3 groundCenter = transform.position + new Vector3(0f, groundCheckOffsetY, 0f);
            Gizmos.DrawWireCube(groundCenter, new Vector3(groundCheckSize.x, groundCheckSize.y, 0.05f));

            Gizmos.color = new Color32(0x00, 0xF0, 0xFF, 0xE0);
            Vector3 pogoCenter = transform.position + new Vector3(pogoCheckOffset.x, pogoCheckOffset.y, 0f);
            Gizmos.DrawWireCube(pogoCenter, new Vector3(pogoCheckSize.x, pogoCheckSize.y, 0.05f));
        }
    }
}
