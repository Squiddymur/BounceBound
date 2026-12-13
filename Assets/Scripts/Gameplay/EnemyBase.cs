using System.Collections.Generic;
using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Base class for all Bouncebound enemies (Layer: "Enemy", Tag: "Enemy"):
    /// - Health & TakeDamage(int dmg, Vector2 attackerPos, bool isCriticalPogo)
    /// - Directional knockback impulse + white/critical-gold hit flash
    /// - Contact damage (1 HP + knockback) when touching Player
    /// - Automatic Respawn at initial position when Player dies and returns to Checkpoint
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(SpriteRenderer))]
    public abstract class EnemyBase : MonoBehaviour
    {
        private static readonly List<EnemyBase> s_AllEnemies = new();
        [Header("Enemy Base Stats")]
        [SerializeField] protected int maxHealth = 3;
        [SerializeField] protected int currentHealth = 3;
        [SerializeField] protected int contactDamage = 1;
        [SerializeField] protected float knockbackSpeed = 7.5f;
        [SerializeField] protected float knockbackStunDuration = 0.14f;

        [Header("Detection & Layers")]
        [SerializeField] protected LayerMask groundLayer;
        [SerializeField] protected float detectionRadius = 8.0f;

        [Header("Visual Feedback")]
        [SerializeField] protected SpriteRenderer spriteRenderer;
        [SerializeField] protected Color normalHitFlashColor = Color.white;
        [SerializeField] protected Color criticalPogoFlashColor = new Color32(0xFA, 0xCC, 0x15, 0xFF); // Gold (#FACC15)

        protected Rigidbody2D m_Rb;
        protected BoxCollider2D m_Collider;
        protected EnemySpriteAnimator m_SpriteAnimator;
        protected Transform m_PlayerTransform;
        protected Color m_BaseColor;
        protected Vector3 m_BaseScale;
        protected Vector3 m_SpawnPosition;
        protected float m_KnockbackStunTimer;
        protected float m_FlashTimer;
        protected float m_LastPogoedByPlayerTime = -10f;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsAlive => currentHealth > 0 && gameObject.activeInHierarchy;

        protected Vector2 Velocity
        {
#if UNITY_6000_0_OR_NEWER
            get => m_Rb.linearVelocity;
            set => m_Rb.linearVelocity = value;
#else
            get => m_Rb.velocity;
            set => m_Rb.velocity = value;
#endif
        }

        protected virtual void Awake()
        {
            if (!s_AllEnemies.Contains(this))
            {
                s_AllEnemies.Add(this);
            }

            m_Rb = GetComponent<Rigidbody2D>();
            m_Collider = GetComponent<BoxCollider2D>();
            m_SpriteAnimator = GetComponent<EnemySpriteAnimator>();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            m_BaseScale = transform.localScale;
            m_SpawnPosition = transform.position;
            if (spriteRenderer != null)
            {
                if (m_SpriteAnimator != null && m_SpriteAnimator.HasValidSprites)
                {
                    m_BaseColor = Color.white;
                    spriteRenderer.color = Color.white;
                }
                else
                {
                    m_BaseColor = spriteRenderer.color;
                }
            }

            currentHealth = maxHealth;

            if (groundLayer.value == 0)
            {
                int groundIdx = LayerMask.NameToLayer("Ground");
                groundLayer = groundIdx >= 0 ? (1 << groundIdx) : 1;
            }
        }

        protected virtual void Start()
        {
            FindPlayerIfNeeded();
        }

        protected virtual void OnDestroy()
        {
            s_AllEnemies.Remove(this);
        }

        protected virtual void Update()
        {
            if (m_FlashTimer > 0f)
            {
                m_FlashTimer -= Time.deltaTime;
                if (m_FlashTimer <= 0f && spriteRenderer != null)
                {
                    spriteRenderer.color = m_BaseColor;
                }
            }

            if ((transform.localScale - m_BaseScale).sqrMagnitude > 0.0002f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, m_BaseScale, 15f * Time.deltaTime);
            }
        }

        protected void FindPlayerIfNeeded()
        {
            if (m_PlayerTransform == null)
            {
                PlayerController2D player = FindFirstObjectByType<PlayerController2D>();
                if (player != null)
                {
                    m_PlayerTransform = player.transform;
                }
            }
        }

        /// <summary>
        /// Applies damage to this enemy from a Player normal slash or Pogo slash.
        /// Supports 2x Critical Pogo feedback when hit by a Downward-Dash Pogo combo.
        /// </summary>
        public virtual void TakeDamage(int dmg, Vector2 attackerPos, bool isCriticalPogo = false)
        {
            if (currentHealth <= 0 || dmg <= 0)
            {
                return;
            }

            m_LastPogoedByPlayerTime = Time.time;
            currentHealth = Mathf.Max(0, currentHealth - dmg);

            // Hit flash + scale punch
            if (spriteRenderer != null)
            {
                spriteRenderer.color = isCriticalPogo ? criticalPogoFlashColor : normalHitFlashColor;
                m_FlashTimer = isCriticalPogo ? 0.16f : 0.10f;
            }

            float punch = isCriticalPogo ? 1.35f : 1.18f;
            transform.localScale = new Vector3(m_BaseScale.x * punch, m_BaseScale.y * (2f - punch), 1f);

            // Knockback impulse away from attacker
            Vector2 dir = ((Vector2)transform.position - attackerPos).normalized;
            if (dir.sqrMagnitude < 0.001f)
            {
                dir = Vector2.right;
            }

            m_KnockbackStunTimer = knockbackStunDuration;
            ApplyHitKnockback(dir, isCriticalPogo ? knockbackSpeed * 1.35f : knockbackSpeed);

            GameJuice.SpawnPogoImpactFX(transform.position);

            if (currentHealth <= 0)
            {
                Die(isCriticalPogo);
            }
        }

        protected virtual void ApplyHitKnockback(Vector2 dir, float speed)
        {
            Velocity = new Vector2(Mathf.Sign(dir.x) * speed, Mathf.Max(Velocity.y, 2.5f));
        }

        protected virtual void Die(bool wasCriticalPogo)
        {
            GameJuice.SpawnPogoImpactFX(transform.position);
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Restores this enemy to full health at its initial spawn position when the Player respawns at a checkpoint.
        /// </summary>
        public virtual void RespawnEnemy()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            currentHealth = maxHealth;
            transform.position = m_SpawnPosition;
            transform.localScale = m_BaseScale;
            m_KnockbackStunTimer = 0f;
            m_FlashTimer = 0f;
            m_LastPogoedByPlayerTime = -10f;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = m_BaseColor;
            }

            if (m_SpriteAnimator != null)
            {
                m_SpriteAnimator.SetState(EnemySpriteAnimator.EnemyAnimState.Patrol);
            }

            if (m_Rb != null)
            {
                Velocity = Vector2.zero;
            }
        }

        public static void RespawnAllEnemiesInScene()
        {
            EnemyProjectile[] activeProjectiles = FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None);
            for (int i = 0; i < activeProjectiles.Length; i++)
            {
                if (activeProjectiles[i] != null)
                {
                    Destroy(activeProjectiles[i].gameObject);
                }
            }

            for (int i = s_AllEnemies.Count - 1; i >= 0; i--)
            {
                EnemyBase enemy = s_AllEnemies[i];
                if (enemy != null)
                {
                    enemy.RespawnEnemy();
                }
            }
        }

        protected bool HasGroundAhead(float dirX, float forwardOffset = 0.48f, float downLength = 0.85f)
        {
            Bounds b = m_Collider.bounds;
            Vector2 origin = new Vector2(
                b.center.x + Mathf.Sign(dirX) * (b.extents.x + forwardOffset * 0.35f),
                b.min.y + 0.08f);
            RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, downLength, groundLayer);
            return hit.collider != null;
        }

        protected bool HasWallAhead(float dirX, float checkDistance = 0.22f)
        {
            Bounds b = m_Collider.bounds;
            Vector2 origin = new Vector2(
                b.center.x + Mathf.Sign(dirX) * (b.extents.x + 0.02f),
                b.center.y);
            RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(Mathf.Sign(dirX), 0f), checkDistance, groundLayer);
            return hit.collider != null && hit.collider != m_Collider;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryDamagePlayerOnContact(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryDamagePlayerOnContact(collision.collider);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryDamagePlayerOnContact(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryDamagePlayerOnContact(other);
        }

        private void TryDamagePlayerOnContact(Collider2D other)
        {
            if (currentHealth <= 0 || Time.time - m_LastPogoedByPlayerTime < 0.16f || other == null)
            {
                return;
            }

            PlayerController2D player = other.GetComponent<PlayerController2D>();
            if (player == null)
            {
                player = other.GetComponentInParent<PlayerController2D>();
            }

            if (player == null || player.IsPogoSlashActive)
            {
                return;
            }

            if (player.TryGetComponent(out PlayerHealth playerHealth))
            {
                playerHealth.TakeDamage(contactDamage, transform.position);
            }
        }
    }
}
