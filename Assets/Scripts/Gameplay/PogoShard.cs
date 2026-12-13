using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Interactive Pogo Shard (Layer: "PogoObject", Tag: "Pogo"):
    /// 1. OnPogoHit(): Spawns flat Cyan shatter particles and immediately disappears/shatters
    ///    (with optional Inspector bool canRespawn & respawnTime, default = false).
    /// 2. OnCollisionEnter2D / OnTriggerEnter2D without Pogo Slash: Deals 1 damage to PlayerHealth
    ///    and knocks the player away based on relative position.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class PogoShard : MonoBehaviour
    {
        private static readonly List<PogoShard> s_AllShards = new();

        [Header("Pogo Bounce Settings")]
        [Tooltip("Optional override bounce velocity (> 0 overrides PlayerController2D.pogoImpulseForce).")]
        [SerializeField] private float overrideBounceForce = -1f;

        [Header("Break & Respawn Behavior")]
        [Tooltip("If false (default), the shard immediately disappears upon being pogoed.")]
        [SerializeField] private bool canRespawn = false;
        [Tooltip("Seconds before respawning if canRespawn is enabled.")]
        [SerializeField] private float respawnTime = 3.5f;
        [Tooltip("If true and canRespawn is false, permanently destroys the GameObject instead of deactivating it.")]
        [SerializeField] private bool destroyPermanently = false;

        [Header("Body Contact Hazard (Touch Without Pogo)")]
        [SerializeField] private int contactDamage = 1;

        [Header("Visual References")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private BoxCollider2D shardCollider;

        [Header("Idle Animation (6 Frames)")]
        [SerializeField] private Sprite[] idleSprites = Array.Empty<Sprite>();
        [SerializeField] private float idleFps = 10f;
        [SerializeField] private Texture2D idleSheetTexture;

        [Header("Events")]
        public UnityEvent onPogoHit;

        private Vector3 m_BaseScale;
        private Color m_BaseColor;
        private bool m_IsBroken;
        private float m_RespawnTimer;
        private float m_LastPogoHitTime = -10f;
        private int m_CurrentIdleFrame;
        private float m_IdleFrameTimer;
        private Sprite m_LastAssignedIdleSprite;

        public float OverrideBounceForce => overrideBounceForce;
        public bool IsBroken => m_IsBroken;
        public Sprite[] IdleSprites => idleSprites;

        protected virtual void Awake()
        {
            if (!s_AllShards.Contains(this))
            {
                s_AllShards.Add(this);
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (shardCollider == null)
            {
                shardCollider = GetComponent<BoxCollider2D>();
            }

            if (transform.localScale.x > 0.8f || transform.localScale.y > 0.8f)
            {
                transform.localScale = new Vector3(0.55f, 0.55f, 1f);
            }

            m_BaseScale = transform.localScale;

            idleSprites = PlayerSpriteAnimator.EnsureSlicedOrFallback(
                idleSprites,
                idleSheetTexture,
                "PogoShard_Idle",
                PlayerSpriteAnimator.PogoShardIdleSliceSpecs,
                PlayerSpriteAnimator.PogoShardIdlePpu);

            if (spriteRenderer != null)
            {
                if (idleSprites != null && idleSprites.Length > 0 && idleSprites[0] != null)
                {
                    m_BaseColor = Color.white;
                    spriteRenderer.color = Color.white;
                    spriteRenderer.sprite = idleSprites[0];
                    m_LastAssignedIdleSprite = idleSprites[0];
                }
                else
                {
                    m_BaseColor = spriteRenderer.color;
                }
            }
        }

        public void ConfigureRespawn(bool allowRespawn, float delaySeconds = 2.2f)
        {
            canRespawn = allowRespawn;
            respawnTime = Mathf.Max(0.2f, delaySeconds);
        }

        public void ConfigureIdleSprites(Sprite[] sprites, Texture2D fallbackTex = null)
        {
            if (sprites != null && sprites.Length > 0)
            {
                idleSprites = sprites;
            }

            if (fallbackTex != null)
            {
                idleSheetTexture = fallbackTex;
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer != null && idleSprites != null && idleSprites.Length > 0 && idleSprites[0] != null)
            {
                m_BaseColor = Color.white;
                spriteRenderer.color = Color.white;
                spriteRenderer.sprite = idleSprites[0];
                m_LastAssignedIdleSprite = idleSprites[0];
            }
        }

        protected virtual void OnDestroy()
        {
            s_AllShards.Remove(this);
        }

        protected virtual void Update()
        {
            if (!m_IsBroken)
            {
                UpdateIdleAnimation(Time.deltaTime);
                return;
            }

            if (!canRespawn)
            {
                return;
            }

            m_RespawnTimer -= Time.deltaTime;
            if (m_RespawnTimer <= 0f)
            {
                RestoreShard();
            }
        }

        private void UpdateIdleAnimation(float dt)
        {
            if (spriteRenderer == null || idleSprites == null || idleSprites.Length == 0)
            {
                return;
            }

            float step = 1f / Mathf.Max(1f, idleFps);
            m_IdleFrameTimer += dt;
            while (m_IdleFrameTimer >= step)
            {
                m_IdleFrameTimer -= step;
                m_CurrentIdleFrame = (m_CurrentIdleFrame + 1) % idleSprites.Length;
            }

            Sprite current = idleSprites[Mathf.Clamp(m_CurrentIdleFrame, 0, idleSprites.Length - 1)];
            if (current != null && !ReferenceEquals(m_LastAssignedIdleSprite, current))
            {
                m_LastAssignedIdleSprite = current;
                spriteRenderer.sprite = current;
            }
        }

        /// <summary>
        /// Called when Player's downward Pogo Slash hits this shard.
        /// Spawns flat Cyan shatter particles and immediately breaks/hides the shard.
        /// </summary>
        public virtual void OnPogoHit(Vector2 contactPoint, ParticleSystem customParticleTemplate = null)
        {
            if (m_IsBroken)
            {
                return;
            }

            m_LastPogoHitTime = Time.time;
            GameJuice.SpawnPogoImpactFX(transform.position, customParticleTemplate);
            onPogoHit?.Invoke();

            BreakShard();
        }

        private void BreakShard()
        {
            m_IsBroken = true;

            if (!canRespawn && destroyPermanently)
            {
                Destroy(gameObject);
                return;
            }

            if (canRespawn)
            {
                m_RespawnTimer = Mathf.Max(0.2f, respawnTime);
                if (shardCollider != null) shardCollider.enabled = false;
                if (spriteRenderer != null) spriteRenderer.enabled = false;
            }
            else
            {
                // Immediately disappear; kept in s_AllShards so checkpoint respawn can restore the level state
                gameObject.SetActive(false);
            }
        }

        public void RestoreShard()
        {
            m_IsBroken = false;
            m_RespawnTimer = 0f;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (shardCollider != null) shardCollider.enabled = true;
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                spriteRenderer.color = m_BaseColor;
            }

            transform.localScale = m_BaseScale;
        }

        public static void RestoreAllShardsInScene()
        {
            for (int i = s_AllShards.Count - 1; i >= 0; i--)
            {
                PogoShard shard = s_AllShards[i];
                if (shard != null)
                {
                    shard.RestoreShard();
                }
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandlePlayerBodyContact(collision.collider);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandlePlayerBodyContact(other);
        }

        private void HandlePlayerBodyContact(Collider2D other)
        {
            if (m_IsBroken || Time.time - m_LastPogoHitTime < 0.15f)
            {
                return;
            }

            if (other == null)
            {
                return;
            }

            PlayerController2D playerController = other.GetComponent<PlayerController2D>();
            if (playerController == null)
            {
                playerController = other.GetComponentInParent<PlayerController2D>();
            }

            if (playerController == null)
            {
                return;
            }

            // If the player is actively swinging a Pogo Slash as they touch the shard, let the Pogo Bounce win
            if (playerController.IsPogoSlashActive)
            {
                return;
            }

            if (playerController.TryGetComponent(out PlayerHealth playerHealth))
            {
                playerHealth.TakeDamage(contactDamage, transform.position);
            }
        }
    }
}
