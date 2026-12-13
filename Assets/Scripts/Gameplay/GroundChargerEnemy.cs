using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Ground Enemy 1 — Dasher / Charger:
    /// - Roams back and forth on its platform using downward Raycast2D ledge check & horizontal wall check
    ///   so it NEVER falls off its platform during patrol OR charge.
    /// - When Player enters detection radius at similar height: pauses 0.35s (wind-up telegraph) then
    ///   charges rapidly across the platform toward the Player.
    /// </summary>
    public class GroundChargerEnemy : EnemyBase
    {
        private enum State
        {
            Patrol,
            WindUp,
            Charging,
            Cooldown
        }

        [Header("Charger Settings")]
        [SerializeField] private float patrolSpeed = 3.2f;
        [SerializeField] private float windUpDuration = 0.35f;
        [SerializeField] private float chargeSpeed = 11.2f;
        [SerializeField] private float chargeDuration = 0.42f;
        [SerializeField] private float chargeCooldown = 0.75f;
        [SerializeField] private float verticalAlignTolerance = 2.2f;

        private State m_State = State.Patrol;
        private int m_FacingDir = 1;
        private float m_StateTimer;
        private float m_CooldownTimer;

        protected override void Awake()
        {
            base.Awake();
            m_Rb.bodyType = RigidbodyType2D.Dynamic;
            m_Rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            m_Rb.gravityScale = 4.0f;
        }

        public override void RespawnEnemy()
        {
            base.RespawnEnemy();
            m_State = State.Patrol;
            m_StateTimer = 0f;
            m_CooldownTimer = 0f;
        }

        private void FixedUpdate()
        {
            if (currentHealth <= 0)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (m_KnockbackStunTimer > 0f)
            {
                m_KnockbackStunTimer -= dt;
                return;
            }

            if (m_CooldownTimer > 0f)
            {
                m_CooldownTimer -= dt;
            }

            FindPlayerIfNeeded();

            switch (m_State)
            {
                case State.Patrol:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
                    m_SpriteAnimator?.SetFacingDirection(m_FacingDir);
                    UpdatePatrol();
                    break;

                case State.WindUp:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.WindUp);
                    m_SpriteAnimator?.SetFacingDirection(m_FacingDir);
                    UpdateWindUp(dt);
                    break;

                case State.Charging:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Action, loopAction: true);
                    m_SpriteAnimator?.SetFacingDirection(m_FacingDir);
                    UpdateCharging(dt);
                    break;

                case State.Cooldown:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
                    Velocity = new Vector2(0f, Velocity.y);
                    m_StateTimer -= dt;
                    if (m_StateTimer <= 0f)
                    {
                        m_State = State.Patrol;
                    }
                    break;
            }
        }

        private void UpdatePatrol()
        {
            // Mandatory Ledge Check & Wall Check to stay strictly on platform
            if (!HasGroundAhead(m_FacingDir) || HasWallAhead(m_FacingDir))
            {
                m_FacingDir = -m_FacingDir;
            }

            Velocity = new Vector2(m_FacingDir * patrolSpeed, Velocity.y);

            if (m_CooldownTimer <= 0f && m_PlayerTransform != null)
            {
                Vector2 delta = m_PlayerTransform.position - transform.position;
                if (Mathf.Abs(delta.x) <= detectionRadius && Mathf.Abs(delta.y) <= verticalAlignTolerance)
                {
                    int dirToPlayer = delta.x >= 0f ? 1 : -1;
                    if (HasGroundAhead(dirToPlayer) && !HasWallAhead(dirToPlayer))
                    {
                        m_FacingDir = dirToPlayer;
                        m_State = State.WindUp;
                        m_StateTimer = windUpDuration;
                        Velocity = new Vector2(0f, Velocity.y);
                        transform.localScale = new Vector3(m_BaseScale.x * 1.18f, m_BaseScale.y * 0.82f, 1f);
                    }
                }
            }
        }

        private void UpdateWindUp(float dt)
        {
            Velocity = new Vector2(0f, Velocity.y);
            m_StateTimer -= dt;

            if (m_StateTimer <= 0f)
            {
                m_State = State.Charging;
                m_StateTimer = chargeDuration;
                transform.localScale = new Vector3(m_BaseScale.x * 1.25f, m_BaseScale.y * 0.78f, 1f);
            }
        }

        private void UpdateCharging(float dt)
        {
            // Never fall off the platform edge even during a high-speed charge!
            if (!HasGroundAhead(m_FacingDir, forwardOffset: 0.65f) || HasWallAhead(m_FacingDir, checkDistance: 0.30f))
            {
                Velocity = new Vector2(0f, Velocity.y);
                m_State = State.Cooldown;
                m_StateTimer = 0.25f;
                m_CooldownTimer = chargeCooldown;
                return;
            }

            Velocity = new Vector2(m_FacingDir * chargeSpeed, Velocity.y);
            m_StateTimer -= dt;

            if (m_StateTimer <= 0f)
            {
                Velocity = new Vector2(0f, Velocity.y);
                m_State = State.Cooldown;
                m_StateTimer = 0.20f;
                m_CooldownTimer = chargeCooldown;
            }
        }
    }
}
