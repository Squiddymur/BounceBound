using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Modular Player Combat system ("Bouncebound"):
    /// 1. Normal Horizontal Sword Attack: OverlapBox2D in facing direction against Layer "Enemy" (baseDamage = 1).
    /// 2. Downward Pogo Slash on Enemy: Bounces Player upward, resets Dash & Double Jump quotas, and deals:
    ///    - 1x baseDamage on normal Pogo
    ///    - 2x baseDamage (Critical Pogo) when executed during or within 0.25s after a Downward Dash!
    /// </summary>
    [RequireComponent(typeof(PlayerController2D))]
    public class PlayerCombat : MonoBehaviour
    {
        [Header("Combat Damage & Cooldown")]
        [SerializeField] private int baseDamage = 1;
        [SerializeField] private float normalAttackCooldown = 0.22f;
        [SerializeField] private Vector2 horizontalAttackOffset = new(0.85f, 0.05f);
        [SerializeField] private Vector2 horizontalAttackSize = new(1.25f, 0.90f);

        [Header("Target Layers")]
        [SerializeField] private LayerMask enemyLayer;

        [Header("Animation Reference")]
        [SerializeField] private PlayerSpriteAnimator spriteAnimator;

        [Header("Debug Logging")]
        [SerializeField] private bool enableMechanicDebugLogs = true;

        private PlayerController2D m_Controller;
        private ContactFilter2D m_EnemyFilter;
        private readonly Collider2D[] m_HitBuffer = new Collider2D[8];
        private float m_NormalAttackCooldownTimer;
        private AudioClip m_HorizontalSlashClip;
        private AudioClip m_CriticalHitClip;

        public int BaseDamage => baseDamage;
        public LayerMask EnemyLayer => enemyLayer;

        private void Awake()
        {
            m_Controller = GetComponent<PlayerController2D>();
            if (spriteAnimator == null)
            {
                spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            }

            if (enemyLayer.value == 0)
            {
                int enemyIdx = LayerMask.NameToLayer("Enemy");
                if (enemyIdx >= 0)
                {
                    enemyLayer = 1 << enemyIdx;
                }
            }

            m_EnemyFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = enemyLayer,
                useTriggers = true
            };

            m_HorizontalSlashClip = GameJuice.CreateProceduralTone("SFX_SwordSlash", 520f, 210f, 0.08f, 0.22f);
            m_CriticalHitClip = GameJuice.CreateProceduralTone("SFX_CritPogoHit", 520f, 1380f, 0.16f, 0.36f);
        }

        private void Update()
        {
            if (m_NormalAttackCooldownTimer > 0f)
            {
                m_NormalAttackCooldownTimer -= Time.deltaTime;
            }
        }

        public void ConfigureEnemyLayer(LayerMask mask)
        {
            enemyLayer = mask;
            m_EnemyFilter.layerMask = enemyLayer;
        }

        /// <summary>
        /// Executes a horizontal sword slash in the player's facing direction (when not doing a mid-air downward Pogo slash).
        /// </summary>
        public bool TryExecuteNormalHorizontalAttack(int facingDirection)
        {
            if (m_NormalAttackCooldownTimer > 0f)
            {
                return false;
            }

            m_NormalAttackCooldownTimer = normalAttackCooldown;

            if (spriteAnimator == null)
            {
                spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            }

            if (spriteAnimator != null)
            {
                spriteAnimator.PlayAttack();
            }

            int dir = facingDirection >= 0 ? 1 : -1;
            Vector2 center = (Vector2)transform.position + new Vector2(horizontalAttackOffset.x * dir, horizontalAttackOffset.y);

            if (m_Controller != null)
            {
                m_Controller.PlayExternalClip(m_HorizontalSlashClip);
            }

            int hitCount = Physics2D.OverlapBox(center, horizontalAttackSize, 0f, m_EnemyFilter, m_HitBuffer);
            bool hitAny = false;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = m_HitBuffer[i];
                if (col == null)
                {
                    continue;
                }

                EnemyBase enemy = col.GetComponent<EnemyBase>();
                if (enemy == null)
                {
                    enemy = col.GetComponentInParent<EnemyBase>();
                }

                if (enemy != null && enemy.IsAlive)
                {
                    enemy.TakeDamage(baseDamage, transform.position, isCriticalPogo: false);
                    hitAny = true;
                }
            }

            if (hitAny)
            {
                GameJuice.TriggerHitStop(0.025f, 0.15f);
            }

            if (enableMechanicDebugLogs)
            {
                Debug.Log($"[Bouncebound Debug] Attack State | Sword Slash horizontal {(hitAny ? "(Berhasil mengenai Enemy!)" : "(Ayunan)")}", this);
            }

            return true;
        }

        /// <summary>
        /// Applies Pogo Slash damage to an EnemyBase:
        /// - 1x baseDamage on normal Pogo
        /// - 2x baseDamage (baseDamage * 2) + 0.07s Critical Hit-Stop when Downward-Dash Pogo combo is active!
        /// </summary>
        public void ApplyPogoDamageToEnemy(EnemyBase enemy, Vector2 contactPoint, bool isDownwardDashCombo)
        {
            if (enemy == null || !enemy.IsAlive)
            {
                return;
            }

            int finalDamage = isDownwardDashCombo ? baseDamage * 2 : baseDamage;
            enemy.TakeDamage(finalDamage, transform.position, isCriticalPogo: isDownwardDashCombo);

            if (enableMechanicDebugLogs)
            {
                Debug.Log($"[Bouncebound Debug] Pogo Damage Berhasil | Damage={finalDamage} {(isDownwardDashCombo ? "(2x Critical Down-Dash Pogo!)" : "(Normal)")} -> {enemy.name}", this);
            }

            if (isDownwardDashCombo)
            {
                // Critical Pogo feedback: 0.07s hit-stop + extra critical particle burst
                GameJuice.SpawnPogoImpactFX(contactPoint);
                GameJuice.TriggerHitStop(0.07f, 0.05f);
                if (m_Controller != null)
                {
                    m_Controller.PlayExternalClip(m_CriticalHitClip);
                }
            }
        }
    }
}
