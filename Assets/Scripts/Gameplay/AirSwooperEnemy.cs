using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Air Enemy — Flying Chaser / Swooper:
    /// - Flies freely in mid-air around its anchored homePosition inside maxRoamRadius.
    /// - Roams in a figure-8 pattern inside its bounded patrol zone.
    /// - Chases and executes a fast Swoop/Dive lunge when the Player is inside the zone.
    /// - Strictly aborts chase and returns to homePosition if distance exceeds maxRoamRadius.
    /// </summary>
    public class AirSwooperEnemy : EnemyBase
    {
        private enum State
        {
            Roam,
            Chase,
            SwoopWindUp,
            Swooping,
            ReturnHome
        }

        [Header("Bounded Aerial Patrol & Swoop")]
        [SerializeField] private Vector2 homePosition;
        [SerializeField] private bool useInitialTransformAsHome = true;
        [SerializeField] private float maxRoamRadius = 8.5f;
        [SerializeField] private Vector2 roamFigureEightAmplitude = new(3.2f, 1.4f);
        [SerializeField] private float roamFrequency = 1.3f;
        [SerializeField] private float chaseSpeed = 4.8f;
        [SerializeField] private float swoopTriggerDistance = 4.5f;
        [SerializeField] private float swoopWindUpDuration = 0.25f;
        [SerializeField] private float swoopSpeed = 12.2f;
        [SerializeField] private float swoopDuration = 0.36f;
        [SerializeField] private float swoopCooldown = 1.1f;

        private State m_State = State.Roam;
        private Vector2 m_SwoopDirection;
        private float m_StateTimer;
        private float m_SwoopCooldownTimer;
        private float m_PhaseOffset;

        protected override void Awake()
        {
            base.Awake();
            if (useInitialTransformAsHome || homePosition.sqrMagnitude < 0.001f)
            {
                homePosition = transform.position;
            }

            m_Rb.bodyType = RigidbodyType2D.Kinematic;
            m_Rb.gravityScale = 0f;
            m_Rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            if (m_Collider != null)
            {
                m_Collider.isTrigger = true;
            }

            m_PhaseOffset = Mathf.Abs(homePosition.x * 0.37f);
        }

        public void SetHomePosition(Vector2 home, float radius = 8.5f)
        {
            homePosition = home;
            m_SpawnPosition = new Vector3(home.x, home.y, 0f);
            useInitialTransformAsHome = false;
            maxRoamRadius = radius;
        }

        public override void RespawnEnemy()
        {
            m_SpawnPosition = new Vector3(homePosition.x, homePosition.y, 0f);
            base.RespawnEnemy();
            m_State = State.Roam;
            m_StateTimer = 0f;
            m_SwoopCooldownTimer = 0f;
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
                ClampWithinMaxRoamRadius();
                return;
            }

            if (m_SwoopCooldownTimer > 0f)
            {
                m_SwoopCooldownTimer -= dt;
            }

            FindPlayerIfNeeded();

            Vector2 currentPos = transform.position;
            float distFromHome = Vector2.Distance(currentPos, homePosition);

            // Strict leash: if pushed or swooped outside maxRoamRadius, return home immediately
            if (distFromHome > maxRoamRadius && m_State != State.ReturnHome)
            {
                m_State = State.ReturnHome;
            }

            switch (m_State)
            {
                case State.Roam:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
                    UpdateRoam(currentPos);
                    break;

                case State.Chase:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
                    UpdateChase(currentPos);
                    break;

                case State.SwoopWindUp:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.WindUp);
                    if (m_SwoopDirection.x != 0f) m_SpriteAnimator?.SetFacingDirection(m_SwoopDirection.x > 0f ? 1 : -1);
                    Velocity = Vector2.zero;
                    m_StateTimer -= dt;
                    if (m_StateTimer <= 0f)
                    {
                        m_State = State.Swooping;
                        m_StateTimer = swoopDuration;
                        transform.localScale = new Vector3(m_BaseScale.x * 1.25f, m_BaseScale.y * 0.78f, 1f);
                    }
                    break;

                case State.Swooping:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Action, loopAction: true);
                    if (m_SwoopDirection.x != 0f) m_SpriteAnimator?.SetFacingDirection(m_SwoopDirection.x > 0f ? 1 : -1);
                    Velocity = m_SwoopDirection * swoopSpeed;
                    m_StateTimer -= dt;
                    if (m_StateTimer <= 0f || Vector2.Distance(transform.position, homePosition) >= maxRoamRadius)
                    {
                        Velocity = Vector2.zero;
                        m_SwoopCooldownTimer = swoopCooldown;
                        m_State = State.ReturnHome;
                    }
                    break;

                case State.ReturnHome:
                    m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
                    Vector2 toHome = homePosition - currentPos;
                    if (toHome.magnitude <= 1.2f)
                    {
                        m_State = State.Roam;
                    }
                    else
                    {
                        Velocity = toHome.normalized * (chaseSpeed * 1.15f);
                    }
                    break;
            }

            if (Mathf.Abs(Velocity.x) > 0.1f)
            {
                m_SpriteAnimator?.SetFacingDirection(Velocity.x > 0f ? 1 : -1);
            }

            ClampWithinMaxRoamRadius();
        }

        private void UpdateRoam(Vector2 currentPos)
        {
            float t = (Time.time + m_PhaseOffset) * roamFrequency;
            Vector2 targetPos = homePosition + new Vector2(
                Mathf.Sin(t) * roamFigureEightAmplitude.x,
                Mathf.Sin(t * 2f) * roamFigureEightAmplitude.y);

            Vector2 toTarget = targetPos - currentPos;
            Velocity = Vector2.ClampMagnitude(toTarget * 4f, chaseSpeed);

            if (IsPlayerInsidePatrolZone(out Vector2 playerPos))
            {
                if (Vector2.Distance(currentPos, playerPos) <= detectionRadius)
                {
                    m_State = State.Chase;
                }
            }
        }

        private void UpdateChase(Vector2 currentPos)
        {
            if (!IsPlayerInsidePatrolZone(out Vector2 playerPos))
            {
                m_State = State.ReturnHome;
                return;
            }

            Vector2 toPlayer = playerPos - currentPos;
            float distToPlayer = toPlayer.magnitude;

            if (distToPlayer > detectionRadius * 1.25f)
            {
                m_State = State.ReturnHome;
                return;
            }

            if (m_SwoopCooldownTimer <= 0f && distToPlayer <= swoopTriggerDistance)
            {
                m_SwoopDirection = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.down;
                m_State = State.SwoopWindUp;
                m_StateTimer = swoopWindUpDuration;
                Velocity = Vector2.zero;
                transform.localScale = new Vector3(m_BaseScale.x * 0.82f, m_BaseScale.y * 1.22f, 1f);
                return;
            }

            Velocity = toPlayer.normalized * chaseSpeed;
        }

        private bool IsPlayerInsidePatrolZone(out Vector2 playerPos)
        {
            if (m_PlayerTransform == null)
            {
                playerPos = Vector2.zero;
                return false;
            }

            playerPos = m_PlayerTransform.position;
            return Vector2.Distance(playerPos, homePosition) <= maxRoamRadius * 1.1f;
        }

        protected override void ApplyHitKnockback(Vector2 dir, float speed)
        {
            Velocity = dir.normalized * speed;
        }

        private void ClampWithinMaxRoamRadius()
        {
            Vector2 pos = transform.position;
            Vector2 offset = pos - homePosition;
            float maxAllowed = maxRoamRadius * 1.05f;
            if (offset.sqrMagnitude > maxAllowed * maxAllowed)
            {
                transform.position = homePosition + offset.normalized * maxAllowed;
            }
        }
    }
}
