using System;
using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Pure C# 2D Sprite Sheet Animator for "Bouncebound" (no Animator Controller required).
    /// Drives SpriteRenderer directly from sliced Sprite[] arrays with frame-accurate rules for:
    /// - Idle (4f loop) & Run (8f loop)
    /// - Dash (4f: F1 Launch, F2-F3 Hold while dashing, F4 Recovery on dash end)
    /// - Jump (6f: play once rising, hold F5-F6 apex until velocity.y <= 0)
    /// - Double Jump (4f: play once, F4 transitions to Fall)
    /// - Fall & Ground-Gated Landing (4f: F1-F3 airborne clamping/looping F2-F3; F4 exclusively on ground landing for ~0.07s with Celeste-style interrupt)
    /// - Pogo Slash Conditional Frame 4 (4f: F1-F3 slash swing with active hitbox on F2-F3; F4 Bounce Recovery ONLY plays if NotifyPogoHit() was triggered)
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class PlayerSpriteAnimator : MonoBehaviour
    {
        public enum AnimState
        {
            Idle,
            Run,
            Jump,
            DoubleJump,
            Fall,
            Landing,
            Dash,
            DashRecovery,
            Pogo,
            Attack
        }

        [Header("Core References")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Rigidbody2D rb;

        [Header("Sprite Sheet Frame Arrays (Default Facing Right)")]
        [Tooltip("Idle (4 frames) - loop")]
        [SerializeField] private Sprite[] idleSprites = Array.Empty<Sprite>();

        [Tooltip("Run (8 frames) - loop")]
        [SerializeField] private Sprite[] runSprites = Array.Empty<Sprite>();

        [Tooltip("Dash (4 frames) - F1 Launch, F2-F3 Hold during dash, F4 Recovery after dash")]
        [SerializeField] private Sprite[] dashSprites = Array.Empty<Sprite>();

        [Tooltip("Jump (6 frames) - play once going up, hold F5-F6 (apex) until velocity.y <= 0")]
        [SerializeField] private Sprite[] jumpSprites = Array.Empty<Sprite>();

        [Tooltip("Double Jump (4 frames) - play once on double jump, F4 transitions to Fall")]
        [SerializeField] private Sprite[] doubleJumpSprites = Array.Empty<Sprite>();

        [Tooltip("Fall (4 frames) - F1-F3 in air (hold/loop F2-F3), F4 exclusively on landing")]
        [SerializeField] private Sprite[] fallSprites = Array.Empty<Sprite>();

        [Tooltip("Pogo (4 frames) - F1 Wind-up, F2 Active Hitbox, F3 Follow-through, F4 Bounce Recovery (only if hit)")]
        [SerializeField] private Sprite[] pogoSprites = Array.Empty<Sprite>();

        [Tooltip("Normal Horizontal Attack (3 frames) - F1 Wind-up, F2 Active Slash, F3 Recovery")]
        [SerializeField] private Sprite[] attackSprites = Array.Empty<Sprite>();

        [Header("Animation Timing & FPS")]
        [Tooltip("Base playback speed in frames per second.")]
        [SerializeField] private float fps = 12f;
        [SerializeField] private float idleFps = 8f;
        [SerializeField] private float runFps = 14f;
        [SerializeField] private float dashFps = 18f;
        [SerializeField] private float jumpFps = 15f;
        [SerializeField] private float doubleJumpFps = 16f;
        [SerializeField] private float fallFps = 12f;
        [SerializeField] private float pogoFps = 18f;
        [SerializeField] private float attackFps = 18f;

        [Header("Special State Durations")]
        [Tooltip("Hold duration (seconds) for Fall Frame 4 (index 3) landing squash before Idle/Run.")]
        [SerializeField] private float landingHoldDuration = 0.07f;
        [Tooltip("Hold duration (seconds) for Dash Frame 4 (index 3) recovery after dash ends.")]
        [SerializeField] private float dashRecoveryDuration = 0.06f;

        [Header("Optional Runtime Fallback Sheet Textures")]
        [SerializeField] private Texture2D idleSheetTexture;
        [SerializeField] private Texture2D runSheetTexture;
        [SerializeField] private Texture2D dashSheetTexture;
        [SerializeField] private Texture2D jumpSheetTexture;
        [SerializeField] private Texture2D doubleJumpSheetTexture;
        [SerializeField] private Texture2D fallSheetTexture;
        [SerializeField] private Texture2D pogoSheetTexture;
        [SerializeField] private Texture2D attackSheetTexture;

        private AnimState m_CurrentState = AnimState.Idle;
        private int m_CurrentFrame;
        private float m_FrameTimer;
        private float m_StateHoldTimer;

        // Tracked locomotion & conditional flags
        private bool m_IsGrounded = true;
        private bool m_WasGrounded = true;
        private bool m_IsDashing;
        private bool m_HasHitPogo;
        private int m_FacingDirection = 1;
        private Vector2 m_Velocity;
        private float m_MoveInputX;
        private bool m_ExternalLocomotionUpdatedThisFrame;

        public AnimState CurrentState => m_CurrentState;
        public int CurrentFrame => m_CurrentFrame;
        public bool HasHitPogo => m_HasHitPogo;

        /// <summary>
        /// True during Pogo Slash active hitbox frames (Frame 1-2, i.e., index 1..2, plus initial wind-up transition).
        /// </summary>
        public bool IsPogoHitboxActive =>
            m_CurrentState == AnimState.Pogo && !m_HasHitPogo && m_CurrentFrame >= 1 && m_CurrentFrame <= 2;

        /// <summary>
        /// True while the Pogo Slash swing (Frames 0..2) is in progress prior to recovery.
        /// </summary>
        public bool IsPogoSwingActive =>
            m_CurrentState == AnimState.Pogo && m_CurrentFrame <= 2;

        public bool HasValidSprites =>
            HasFrames(idleSprites) || HasFrames(runSprites) || HasFrames(jumpSprites) ||
            HasFrames(fallSprites) || HasFrames(dashSprites) || HasFrames(pogoSprites) ||
            HasFrames(attackSprites);

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (rb == null)
            {
                rb = GetComponent<Rigidbody2D>();
            }

            EnsureRuntimeFallbackSpritesIfNeeded();

            if (spriteRenderer != null && HasValidSprites)
            {
                // Ensure untinted white color so full-color character sprites render accurately
                spriteRenderer.color = Color.white;
            }

            ApplyCurrentFrameSprite();
        }

        private void Update()
        {
            if (!m_ExternalLocomotionUpdatedThisFrame && rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                Vector2 vel = rb.linearVelocity;
#else
                Vector2 vel = rb.velocity;
#endif
                int facing = m_FacingDirection;
                if (Mathf.Abs(vel.x) > 0.1f)
                {
                    facing = vel.x > 0f ? 1 : -1;
                }

                UpdateLocomotionState(m_IsGrounded, vel, vel.x, facing);
            }

            m_ExternalLocomotionUpdatedThisFrame = false;
            StepAnimation(Time.deltaTime);
        }

        // =====================================================================
        // PUBLIC API FOR PlayerController2D
        // =====================================================================

        /// <summary>
        /// Updates continuous locomotion parameters (isGrounded, velocity, horizontal input, facing direction)
        /// and handles automatic transitions between Idle, Run, Fall, and Ground-Gated Landing (Frame 4).
        /// </summary>
        public void UpdateLocomotionState(bool isGrounded, Vector2 velocity, float moveInputX, int facingDirection)
        {
            m_ExternalLocomotionUpdatedThisFrame = true;
            m_Velocity = velocity;
            m_MoveInputX = moveInputX;

            if (facingDirection != 0)
            {
                m_FacingDirection = facingDirection > 0 ? 1 : -1;
            }

            if (spriteRenderer != null)
            {
                // All sprites face right by default: flipX = true when facing left
                spriteRenderer.flipX = m_FacingDirection < 0;
            }

            bool justLanded = !m_WasGrounded && isGrounded;
            m_WasGrounded = m_IsGrounded;
            m_IsGrounded = isGrounded;

            // Ground-Gated Frame 4 Landing Rule:
            // When isGrounded transitions from false -> true, jump directly to fallSprites[3] (Frame 4 Landing Squash)
            if (justLanded && !m_IsDashing)
            {
                EnterLandingState();
                return;
            }

            // Evaluate automatic transitions if not locked in a high-priority action state
            EvaluateAutomaticStateTransitions();
        }

        /// <summary>
        /// Triggers the 6-frame Jump animation (plays F1-F6 ascending, holds F5-F6 apex until velocity.y <= 0).
        /// Also interrupts Landing state immediately for Celeste-style responsiveness.
        /// </summary>
        public void PlayJump()
        {
            if (m_IsDashing)
            {
                return;
            }

            m_IsGrounded = false;
            m_WasGrounded = false;
            EnterState(AnimState.Jump, startFrame: 0);
        }

        /// <summary>
        /// Triggers the 4-frame Double Jump animation (plays F1-F4 once, then transitions to Fall).
        /// </summary>
        public void PlayDoubleJump()
        {
            if (m_IsDashing)
            {
                return;
            }

            m_IsGrounded = false;
            m_WasGrounded = false;
            EnterState(AnimState.DoubleJump, startFrame: 0);
        }

        /// <summary>
        /// Controls the 4-frame Dash animation:
        /// - PlayDash(true): F1 Launch (index 0) -> F2-F3 Hold (index 1..2) while dashing.
        /// - PlayDash(false): F4 Recovery (index 3) briefly when dash ends.
        /// </summary>
        public void PlayDash(bool isDashing)
        {
            if (isDashing)
            {
                m_IsDashing = true;
                if (m_CurrentState != AnimState.Dash)
                {
                    EnterState(AnimState.Dash, startFrame: 0);
                }
            }
            else if (m_IsDashing)
            {
                m_IsDashing = false;
                if (m_CurrentState == AnimState.Dash)
                {
                    // Enter F4 Recovery (index 3 of dashSprites)
                    m_CurrentState = AnimState.DashRecovery;
                    m_CurrentFrame = 3;
                    m_FrameTimer = 0f;
                    m_StateHoldTimer = dashRecoveryDuration;
                    ApplyCurrentFrameSprite();
                }
            }
        }

        /// <summary>
        /// Triggers the Downward Slash / Pogo animation starting at Frame 0 (F1 Wind-up -> F2 Active Hitbox -> F3 Follow-through).
        /// Frame 4 (index 3 Bounce Recovery) is gated and will ONLY play if NotifyPogoHit() is called!
        /// </summary>
        public void PlayPogo()
        {
            m_HasHitPogo = false;
            EnterState(AnimState.Pogo, startFrame: 0);
        }

        /// <summary>
        /// Called by PlayerController2D the instant OverlapBox2D hits a PogoObject.
        /// Unlocks Frame 4 (index 3 Bounce Recovery) of pogoSprites and immediately displays it while bouncing up.
        /// </summary>
        public void NotifyPogoHit()
        {
            m_HasHitPogo = true;
            m_IsDashing = false;

            if (m_CurrentState != AnimState.Pogo)
            {
                m_CurrentState = AnimState.Pogo;
            }

            // Advance into Frame 4 (index 3: Bounce Recovery) if already past wind-up/active frames
            if (m_CurrentFrame >= 1)
            {
                m_CurrentFrame = 3;
                m_FrameTimer = 0f;
                ApplyCurrentFrameSprite();
            }
        }

        /// <summary>
        /// Triggers the 3-frame Normal Horizontal Sword Attack animation (F1 Wind-up -> F2 Active Slash -> F3 Recovery).
        /// </summary>
        public void PlayAttack()
        {
            if (m_IsDashing || m_CurrentState == AnimState.Pogo)
            {
                return;
            }

            EnterState(AnimState.Attack, startFrame: 0);
        }

        /// <summary>
        /// Assigns all 8 sprite arrays programmatically (used by Editor setup or custom initialization).
        /// </summary>
        public void ConfigureSpriteArrays(
            Sprite[] idle,
            Sprite[] run,
            Sprite[] dash,
            Sprite[] jump,
            Sprite[] doubleJump,
            Sprite[] fall,
            Sprite[] pogo,
            Sprite[] attack = null)
        {
            idleSprites = idle ?? Array.Empty<Sprite>();
            runSprites = run ?? Array.Empty<Sprite>();
            dashSprites = dash ?? Array.Empty<Sprite>();
            jumpSprites = jump ?? Array.Empty<Sprite>();
            doubleJumpSprites = doubleJump ?? Array.Empty<Sprite>();
            fallSprites = fall ?? Array.Empty<Sprite>();
            pogoSprites = pogo ?? Array.Empty<Sprite>();
            if (attack != null)
            {
                attackSprites = attack;
            }
        }

        public void ConfigureFallbackTextures(
            Texture2D idleTex,
            Texture2D runTex,
            Texture2D dashTex,
            Texture2D jumpTex,
            Texture2D doubleJumpTex,
            Texture2D fallTex,
            Texture2D pogoTex,
            Texture2D attackTex = null)
        {
            idleSheetTexture = idleTex;
            runSheetTexture = runTex;
            dashSheetTexture = dashTex;
            jumpSheetTexture = jumpTex;
            doubleJumpSheetTexture = doubleJumpTex;
            fallSheetTexture = fallTex;
            pogoSheetTexture = pogoTex;
            if (attackTex != null)
            {
                attackSheetTexture = attackTex;
            }
        }

        // =====================================================================
        // INTERNAL STATE & FRAME STEPPING LOGIC
        // =====================================================================

        private void EnterLandingState()
        {
            // If Pogo bounce is actively ascending, do not overwrite with Landing
            if (m_CurrentState == AnimState.Pogo && m_HasHitPogo && m_Velocity.y > 0.5f)
            {
                return;
            }

            m_CurrentState = AnimState.Landing;
            m_CurrentFrame = 3; // Frame 4 (index 3) of fallSprites = Landing Squash
            m_FrameTimer = 0f;
            m_StateHoldTimer = Mathf.Max(0.01f, landingHoldDuration);
            ApplyCurrentFrameSprite();
        }

        private void EnterState(AnimState nextState, int startFrame = 0)
        {
            m_CurrentState = nextState;
            m_CurrentFrame = Mathf.Max(0, startFrame);
            m_FrameTimer = 0f;
            m_StateHoldTimer = 0f;
            ApplyCurrentFrameSprite();
        }

        private void EvaluateAutomaticStateTransitions()
        {
            // 1. Dash overrides locomotion while active
            if (m_IsDashing)
            {
                if (m_CurrentState != AnimState.Dash && m_CurrentState != AnimState.Pogo)
                {
                    EnterState(AnimState.Dash, startFrame: 0);
                }

                return;
            }

            // 2. Pogo Slash stays in Pogo until F3 (miss) or F4 (hit recovery) finishes, unless player lands on ground
            if (m_CurrentState == AnimState.Pogo)
            {
                if (m_IsGrounded && m_Velocity.y <= 0.1f && !m_HasHitPogo)
                {
                    EnterLandingState();
                }

                return;
            }

            // 3. Dash Recovery & Normal Attack hold/play until finished unless interrupted by Jump/Pogo/Dash
            if (m_CurrentState == AnimState.DashRecovery || m_CurrentState == AnimState.Attack)
            {
                return;
            }

            // 4. Grounded states: Landing (with Celeste-style Run/Jump interrupt), Run, Idle
            if (m_IsGrounded)
            {
                bool wantsToRun = Mathf.Abs(m_MoveInputX) > 0.1f || Mathf.Abs(m_Velocity.x) > 0.6f;

                if (m_CurrentState == AnimState.Landing)
                {
                    // Celeste-style responsive interrupt: allow immediate Run transition if player actively holds movement after initial contact frame
                    if (wantsToRun && m_StateHoldTimer < landingHoldDuration * 0.65f)
                    {
                        EnterState(AnimState.Run, startFrame: 0);
                    }

                    return;
                }

                AnimState desiredGroundState = wantsToRun ? AnimState.Run : AnimState.Idle;
                if (m_CurrentState != desiredGroundState)
                {
                    EnterState(desiredGroundState, startFrame: 0);
                }

                return;
            }

            // 5. Airborne states: Jump, DoubleJump, Fall
            if (m_CurrentState == AnimState.DoubleJump)
            {
                // Let DoubleJump finish its 4 frames before transitioning to Fall
                return;
            }

            if (m_CurrentState == AnimState.Jump)
            {
                // Hold Jump apex (F5-F6) until velocity.y <= 0, then transition to Fall
                if (m_Velocity.y <= 0f)
                {
                    EnterState(AnimState.Fall, startFrame: 0);
                }

                return;
            }

            // If leaving ground without Jump/DoubleJump (e.g., walking off ledge) or falling
            if (m_Velocity.y > 0.2f)
            {
                if (m_CurrentState != AnimState.Jump)
                {
                    EnterState(AnimState.Jump, startFrame: 1);
                }
            }
            else if (m_CurrentState != AnimState.Fall)
            {
                EnterState(AnimState.Fall, startFrame: 0);
            }
        }

        private void StepAnimation(float dt)
        {
            // Handle timed hold states first (Landing F4 & DashRecovery F4)
            if (m_CurrentState == AnimState.Landing)
            {
                m_CurrentFrame = 3; // Strictly Frame 4 (index 3) of fallSprites
                m_StateHoldTimer -= dt;
                if (m_StateHoldTimer <= 0f)
                {
                    if (!m_IsGrounded)
                    {
                        EnterState(m_Velocity.y > 0f ? AnimState.Jump : AnimState.Fall, 0);
                    }
                    else
                    {
                        bool isRunning = Mathf.Abs(m_MoveInputX) > 0.1f || Mathf.Abs(m_Velocity.x) > 0.4f;
                        EnterState(isRunning ? AnimState.Run : AnimState.Idle, 0);
                    }
                }

                return;
            }

            if (m_CurrentState == AnimState.DashRecovery)
            {
                m_CurrentFrame = 3; // Frame 4 (index 3) of dashSprites
                m_StateHoldTimer -= dt;
                if (m_StateHoldTimer <= 0f)
                {
                    TransitionToDefaultLocomotionState();
                }

                return;
            }

            float activeFps = GetCurrentStateFps();
            float frameDuration = 1f / Mathf.Max(1f, activeFps);
            m_FrameTimer += dt;

            if (m_FrameTimer < frameDuration)
            {
                return;
            }

            m_FrameTimer -= frameDuration;
            int prevFrame = m_CurrentFrame;
            AnimState prevState = m_CurrentState;

            switch (m_CurrentState)
            {
                case AnimState.Idle:
                {
                    int count = Mathf.Max(1, GetFrameCount(idleSprites, 4));
                    m_CurrentFrame = (m_CurrentFrame + 1) % count;
                    break;
                }

                case AnimState.Run:
                {
                    int count = Mathf.Max(1, GetFrameCount(runSprites, 8));
                    m_CurrentFrame = (m_CurrentFrame + 1) % count;
                    break;
                }

                case AnimState.Dash:
                {
                    // F1 (index 0) Launch -> loop/hold F2-F3 (index 1..2) while dashing; F4 (index 3) is reserved for DashRecovery
                    if (m_CurrentFrame < 1)
                    {
                        m_CurrentFrame = 1;
                    }
                    else
                    {
                        m_CurrentFrame = m_CurrentFrame == 1 ? 2 : 1;
                    }

                    break;
                }

                case AnimState.Jump:
                {
                    // Play once F1..F6 (0..5) while rising; hold/oscillate at F5-F6 (index 4..5) apex until velocity.y <= 0
                    if (m_CurrentFrame < 4)
                    {
                        m_CurrentFrame++;
                    }
                    else
                    {
                        m_CurrentFrame = m_CurrentFrame == 4 ? 5 : 4;
                    }

                    if (m_Velocity.y <= 0f && !m_IsGrounded)
                    {
                        EnterState(AnimState.Fall, startFrame: 0);
                    }

                    break;
                }

                case AnimState.DoubleJump:
                {
                    // Play once F1..F4 (index 0..3), then transition to Fall after F4 completes
                    if (m_CurrentFrame < 3)
                    {
                        m_CurrentFrame++;
                    }
                    else
                    {
                        EnterState(AnimState.Fall, startFrame: 0);
                    }

                    break;
                }

                case AnimState.Fall:
                {
                    // MANDATORY RULE: In mid-air, play F1..F3 (index 0..2) and hold/loop smoothly on F2-F3 (index 1..2).
                    // NEVER enter Frame 4 (index 3) while airborne!
                    if (m_CurrentFrame < 1)
                    {
                        m_CurrentFrame = 1;
                    }
                    else
                    {
                        m_CurrentFrame = m_CurrentFrame == 1 ? 2 : 1;
                    }

                    break;
                }

                case AnimState.Pogo:
                {
                    // MANDATORY RULE:
                    // - Play F1..F3 (index 0..2).
                    // - If hasHitPogo == true: advance to F4 (index 3 Bounce Recovery) while bouncing up, then return to air state.
                    // - If hasHitPogo == false: DO NOT play F4 (index 3); exit immediately after F3 (index 2) to Fall/Jump.
                    if (m_CurrentFrame < 2)
                    {
                        m_CurrentFrame++;
                    }
                    else if (m_CurrentFrame == 2)
                    {
                        if (m_HasHitPogo)
                        {
                            m_CurrentFrame = 3; // Play Frame 4 (Bounce Recovery)
                        }
                        else
                        {
                            TransitionToDefaultLocomotionState();
                        }
                    }
                    else
                    {
                        // Frame 4 (index 3) Bounce Recovery finished -> return to air state (Jump/Fall)
                        m_HasHitPogo = false;
                        TransitionToDefaultLocomotionState();
                    }

                    break;
                }

                case AnimState.Attack:
                {
                    // Play once F1..F3 (index 0..2), then return to default locomotion state
                    int maxIndex = Mathf.Max(2, GetFrameCount(attackSprites, 3) - 1);
                    if (m_CurrentFrame < maxIndex)
                    {
                        m_CurrentFrame++;
                    }
                    else
                    {
                        TransitionToDefaultLocomotionState();
                    }

                    break;
                }
            }

            if (m_CurrentFrame != prevFrame || m_CurrentState != prevState)
            {
                ApplyCurrentFrameSprite();
            }
        }

        private void TransitionToDefaultLocomotionState()
        {
            if (m_IsGrounded)
            {
                bool isRunning = Mathf.Abs(m_MoveInputX) > 0.1f || Mathf.Abs(m_Velocity.x) > 0.4f;
                EnterState(isRunning ? AnimState.Run : AnimState.Idle, startFrame: 0);
            }
            else if (m_Velocity.y > 0.15f)
            {
                // Entering Jump after a Pogo Bounce or mid-air impulse: start at rising/apex frames
                EnterState(AnimState.Jump, startFrame: 2);
            }
            else
            {
                EnterState(AnimState.Fall, startFrame: 0);
            }
        }

        private float GetCurrentStateFps()
        {
            float baseRate = fps > 0.1f ? fps : 12f;
            return m_CurrentState switch
            {
                AnimState.Idle => idleFps > 0.1f ? idleFps : baseRate,
                AnimState.Run => runFps > 0.1f ? runFps : baseRate,
                AnimState.Dash => dashFps > 0.1f ? dashFps : baseRate,
                AnimState.Jump => jumpFps > 0.1f ? jumpFps : baseRate,
                AnimState.DoubleJump => doubleJumpFps > 0.1f ? doubleJumpFps : baseRate,
                AnimState.Fall => fallFps > 0.1f ? fallFps : baseRate,
                AnimState.Pogo => pogoFps > 0.1f ? pogoFps : baseRate,
                AnimState.Attack => attackFps > 0.1f ? attackFps : baseRate,
                _ => baseRate
            };
        }

        private void ApplyCurrentFrameSprite()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            Sprite[] activeArray = m_CurrentState switch
            {
                AnimState.Idle => idleSprites,
                AnimState.Run => runSprites,
                AnimState.Dash => dashSprites,
                AnimState.DashRecovery => dashSprites,
                AnimState.Jump => jumpSprites,
                AnimState.DoubleJump => doubleJumpSprites,
                AnimState.Fall => fallSprites,
                AnimState.Landing => fallSprites,
                AnimState.Pogo => pogoSprites,
                AnimState.Attack => attackSprites,
                _ => idleSprites
            };

            Sprite chosen = GetSafeSprite(activeArray, m_CurrentFrame);
            if (chosen == null && activeArray != idleSprites)
            {
                chosen = GetSafeSprite(idleSprites, 0);
            }

            if (chosen != null && spriteRenderer.sprite != chosen)
            {
                spriteRenderer.sprite = chosen;
            }
        }

        private static bool HasFrames(Sprite[] sprites)
        {
            if (sprites == null || sprites.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static int GetFrameCount(Sprite[] sprites, int fallbackCount)
        {
            return (sprites != null && sprites.Length > 0) ? sprites.Length : fallbackCount;
        }

        private static Sprite GetSafeSprite(Sprite[] sprites, int requestedIndex)
        {
            if (sprites == null || sprites.Length == 0)
            {
                return null;
            }

            int clamped = Mathf.Clamp(requestedIndex, 0, sprites.Length - 1);
            if (sprites[clamped] != null)
            {
                return sprites[clamped];
            }

            // Fallback to first non-null sprite in array if a slot was left empty
            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null)
                {
                    return sprites[i];
                }
            }

            return null;
        }

        // =====================================================================
        // RUNTIME FALLBACK SLICER (Zero-Fail Guard if Texture Not Yet Multi-Sliced)
        // =====================================================================

        public struct FrameSliceSpec
        {
            public Rect rect;
            public Vector2 pivot;

            public FrameSliceSpec(float x, float y, float w, float h, float px, float py)
            {
                rect = new Rect(x, y, w, h);
                pivot = new Vector2(px, py);
            }
        }

        public static readonly FrameSliceSpec[] IdleSliceSpecs =
        {
            new(52f, 58f, 192f, 438f, 0.50f, 0.48f),
            new(280f, 58f, 204f, 438f, 0.50f, 0.48f),
            new(518f, 58f, 212f, 442f, 0.50f, 0.48f),
            new(778f, 58f, 194f, 438f, 0.50f, 0.48f)
        };

        public static readonly FrameSliceSpec[] RunSliceSpecs =
        {
            new(62f, 292f, 176f, 222f, 0.50f, 0.48f),
            new(312f, 286f, 162f, 208f, 0.50f, 0.48f),
            new(568f, 284f, 160f, 226f, 0.50f, 0.48f),
            new(792f, 298f, 186f, 214f, 0.50f, 0.48f),
            new(64f, 22f, 168f, 224f, 0.50f, 0.48f),
            new(306f, 16f, 168f, 218f, 0.50f, 0.48f),
            new(566f, 20f, 160f, 220f, 0.50f, 0.48f),
            new(792f, 30f, 186f, 214f, 0.50f, 0.48f)
        };

        public static readonly FrameSliceSpec[] DashSliceSpecs =
        {
            new(192f, 296f, 262f, 194f, 0.62f, 0.48f),
            new(574f, 296f, 284f, 196f, 0.64f, 0.48f),
            new(152f, 30f, 314f, 202f, 0.65f, 0.48f),
            new(658f, 30f, 152f, 232f, 0.50f, 0.48f)
        };

        public static readonly FrameSliceSpec[] JumpSliceSpecs =
        {
            new(40f, 392f, 240f, 250f, 0.52f, 0.48f),
            new(390f, 392f, 242f, 320f, 0.52f, 0.50f),
            new(776f, 392f, 182f, 344f, 0.50f, 0.50f),
            new(88f, 20f, 174f, 322f, 0.50f, 0.50f),
            new(416f, 36f, 188f, 330f, 0.50f, 0.50f),
            new(790f, 18f, 152f, 334f, 0.50f, 0.50f)
        };

        public static readonly FrameSliceSpec[] DoubleJumpSliceSpecs =
        {
            new(54f, 188f, 198f, 284f, 0.50f, 0.48f),
            new(276f, 98f, 232f, 394f, 0.52f, 0.58f),
            new(532f, 102f, 208f, 398f, 0.52f, 0.58f),
            new(790f, 20f, 188f, 344f, 0.50f, 0.50f)
        };

        public static readonly FrameSliceSpec[] FallSliceSpecs =
        {
            new(84f, 182f, 162f, 366f, 0.50f, 0.44f),
            new(312f, 122f, 170f, 374f, 0.50f, 0.44f),
            new(536f, 34f, 202f, 414f, 0.50f, 0.44f),
            new(784f, 14f, 194f, 278f, 0.50f, 0.38f)
        };

        public static readonly FrameSliceSpec[] PogoSliceSpecs =
        {
            new(228f, 324f, 166f, 222f, 0.50f, 0.50f),
            new(610f, 288f, 222f, 238f, 0.48f, 0.55f),
            new(214f, 18f, 218f, 236f, 0.52f, 0.55f),
            new(654f, 12f, 132f, 260f, 0.50f, 0.50f)
        };

        public static readonly FrameSliceSpec[] AttackSliceSpecs =
        {
            new(86f, 138f, 222f, 344f, 0.50f, 0.48f),
            new(358f, 138f, 376f, 314f, 0.42f, 0.48f),
            new(738f, 138f, 210f, 330f, 0.50f, 0.48f)
        };

        public static readonly FrameSliceSpec[] PogoShardIdleSliceSpecs =
        {
            new(28f, 490f, 294f, 226f, 0.50f, 0.50f),
            new(330f, 466f, 352f, 198f, 0.50f, 0.50f),
            new(684f, 450f, 312f, 202f, 0.50f, 0.50f),
            new(44f, 96f, 272f, 162f, 0.50f, 0.50f),
            new(348f, 106f, 316f, 204f, 0.50f, 0.50f),
            new(696f, 106f, 300f, 220f, 0.50f, 0.50f)
        };

        public const float IdlePpu = 410f;
        public const float RunPpu = 200f;
        public const float DashPpu = 195f;
        public const float JumpPpu = 295f;
        public const float DoubleJumpPpu = 300f;
        public const float FallPpu = 300f;
        public const float PogoPpu = 205f;
        public const float AttackPpu = 315f;
        public const float PogoShardIdlePpu = 165f;

        private void EnsureRuntimeFallbackSpritesIfNeeded()
        {
            idleSprites = EnsureSlicedOrFallback(idleSprites, idleSheetTexture, "Player_Idle", IdleSliceSpecs, IdlePpu);
            runSprites = EnsureSlicedOrFallback(runSprites, runSheetTexture, "Player_Run", RunSliceSpecs, RunPpu);
            dashSprites = EnsureSlicedOrFallback(dashSprites, dashSheetTexture, "Player_Dash", DashSliceSpecs, DashPpu);
            jumpSprites = EnsureSlicedOrFallback(jumpSprites, jumpSheetTexture, "Player_Jump", JumpSliceSpecs, JumpPpu);
            doubleJumpSprites = EnsureSlicedOrFallback(doubleJumpSprites, doubleJumpSheetTexture, "Player_DoubleJump", DoubleJumpSliceSpecs, DoubleJumpPpu);
            fallSprites = EnsureSlicedOrFallback(fallSprites, fallSheetTexture, "Player_Fall", FallSliceSpecs, FallPpu);
            pogoSprites = EnsureSlicedOrFallback(pogoSprites, pogoSheetTexture, "Player_Pogo", PogoSliceSpecs, PogoPpu);
            attackSprites = EnsureSlicedOrFallback(attackSprites, attackSheetTexture, "Player_Attack", AttackSliceSpecs, AttackPpu);
        }

        public static Sprite[] EnsureSlicedOrFallback(
            Sprite[] currentArray,
            Texture2D fallbackTex,
            string baseName,
            FrameSliceSpec[] specs,
            float ppu)
        {
            if (currentArray != null && currentArray.Length >= specs.Length && HasAllFrames(currentArray, specs.Length, ppu))
            {
                return currentArray;
            }

            Texture2D tex = fallbackTex;
            if (tex == null && currentArray != null && currentArray.Length > 0 && currentArray[0] != null)
            {
                tex = currentArray[0].texture;
            }

            if (tex == null)
            {
                return currentArray ?? Array.Empty<Sprite>();
            }

            var generated = new Sprite[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                Rect r = specs[i].rect;
                r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, tex.width - 1f));
                r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, tex.height - 1f));
                r.width = Mathf.Clamp(r.width, 1f, tex.width - r.x);
                r.height = Mathf.Clamp(r.height, 1f, tex.height - r.y);

                Sprite sp = Sprite.Create(tex, r, specs[i].pivot, ppu, 0, SpriteMeshType.FullRect);
                sp.name = $"{baseName}_{i}";
                generated[i] = sp;
            }

            return generated;
        }

        private static bool HasAllFrames(Sprite[] arr, int expectedCount, float expectedPpu)
        {
            if (arr == null || arr.Length < expectedCount)
            {
                return false;
            }

            for (int i = 0; i < expectedCount; i++)
            {
                if (arr[i] == null)
                {
                    return false;
                }
            }

            // Guard against a single whole-sheet sprite duplicated into every slot before slicing
            if (expectedCount > 1 && arr[0] == arr[1])
            {
                return false;
            }

            // Guard against stale PPU scale from earlier import
            if (Mathf.Abs(arr[0].pixelsPerUnit - expectedPpu) > 5f)
            {
                return false;
            }

            return true;
        }
    }
}
