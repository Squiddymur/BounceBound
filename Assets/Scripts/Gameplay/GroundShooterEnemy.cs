using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Ground Enemy 2 — Spitter / Shooter:
    /// - Patrols slowly on its platform with mandatory Raycast2D ledge check & wall check so it stays on ground.
    /// - When Player enters detection range: faces the Player, stops (or backs up on platform if too close),
    ///   and fires a flat-color EnemyProjectile on a 1.8s cooldown.
    /// </summary>
    public class GroundShooterEnemy : EnemyBase
    {
        [Header("Shooter Settings")]
        [SerializeField] private float patrolSpeed = 2.0f;
        [SerializeField] private float fireCooldown = 1.8f;
        [SerializeField] private float projectileSpeed = 8.5f;
        [SerializeField] private int projectileDamage = 1;
        [SerializeField] private float verticalDetectRange = 5.5f;
        [SerializeField] private Color projectileColor = new Color32(0xFB, 0x92, 0x3C, 0xFF); // Flat Orange (#FB923C)

        private int m_FacingDir = -1;
        private float m_FireTimer = 0.8f;

        protected override void Awake()
        {
            base.Awake();
            m_Rb.bodyType = RigidbodyType2D.Dynamic;
            m_Rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            m_Rb.gravityScale = 4.0f;
            if (detectionRadius < 9.5f)
            {
                detectionRadius = 10.5f;
            }
        }

        public override void RespawnEnemy()
        {
            base.RespawnEnemy();
            m_FireTimer = 0.8f;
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

            if (m_FireTimer > 0f)
            {
                m_FireTimer -= dt;
            }

            FindPlayerIfNeeded();

            if (m_PlayerTransform != null)
            {
                Vector2 delta = m_PlayerTransform.position - transform.position;
                float dist = delta.magnitude;
                if (dist <= detectionRadius && Mathf.Abs(delta.y) <= verticalDetectRange)
                {
                    m_FacingDir = delta.x >= 0f ? 1 : -1;
                    m_SpriteAnimator?.SetFacingDirection(m_FacingDir);

                    // Keep slight spacing if player gets very close and platform ground exists behind
                    int retreatDir = -m_FacingDir;
                    if (Mathf.Abs(delta.x) < 2.2f && HasGroundAhead(retreatDir) && !HasWallAhead(retreatDir))
                    {
                        Velocity = new Vector2(retreatDir * (patrolSpeed * 0.85f), Velocity.y);
                        m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
                    }
                    else
                    {
                        Velocity = new Vector2(0f, Velocity.y);
                        m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.WindUp);
                    }

                    if (m_FireTimer <= 0f)
                    {
                        m_FireTimer = fireCooldown;
                        m_SpriteAnimator?.TriggerOneShotAction();
                        FireProjectile(delta.normalized);
                    }

                    return;
                }
            }

            // Standard bounded platform patrol
            if (!HasGroundAhead(m_FacingDir) || HasWallAhead(m_FacingDir))
            {
                m_FacingDir = -m_FacingDir;
            }

            m_SpriteAnimator?.SetFacingDirection(m_FacingDir);
            m_SpriteAnimator?.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
            Velocity = new Vector2(m_FacingDir * patrolSpeed, Velocity.y);
        }

        private void FireProjectile(Vector2 aimDirection)
        {
            transform.localScale = new Vector3(m_BaseScale.x * 1.22f, m_BaseScale.y * 0.82f, 1f);

            var projGo = new GameObject("EnemyProjectile");
            projGo.layer = gameObject.layer;
            projGo.transform.position = transform.position + new Vector3(m_FacingDir * 0.55f, 0.1f, 0f);
            projGo.transform.localScale = new Vector3(0.32f, 0.32f, 1f);

            var sr = projGo.AddComponent<SpriteRenderer>();
            sr.sprite = GameJuice.GetFallbackUnitSquareSprite();
            sr.color = projectileColor;
            sr.sortingOrder = 6;

            var col = projGo.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            col.isTrigger = true;

            var proj = projGo.AddComponent<EnemyProjectile>();
            proj.Initialize(aimDirection, projectileSpeed, projectileDamage, groundLayer);
        }
    }
}
