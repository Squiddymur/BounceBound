using System;
using System.Collections;
using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// 5-Bar Player Health, Knockback, Invulnerability (i-frames), and Checkpoint Respawn system.
    /// </summary>
    [RequireComponent(typeof(PlayerController2D))]
    public class PlayerHealth : MonoBehaviour
    {
        [Header("Health Settings")]
        [SerializeField] private int maxHealth = 5;
        [SerializeField] private int currentHealth = 5;

        [Header("Knockback Settings")]
        [SerializeField] private float knockbackForce = 13.5f;
        [SerializeField] private float knockbackControlLockDuration = 0.15f;

        [Header("Invulnerability (i-Frames)")]
        [SerializeField] private float invulnerabilityDuration = 1.0f;
        [SerializeField] private float flashInterval = 0.08f;

        [Header("Death & Respawn Transition")]
        [SerializeField] private float deathFadeOutDuration = 0.18f;
        [SerializeField] private float deathBlackHoldDuration = 0.08f;
        [SerializeField] private float respawnFadeInDuration = 0.20f;

        [Header("References")]
        [SerializeField] private HealthUI healthUI;
        [SerializeField] private SpriteRenderer spriteRenderer;

        public event Action<int, int> OnHealthChanged;
        public event Action OnPlayerDied;

        private PlayerController2D m_PlayerController;
        private Checkpoint m_ActiveCheckpoint;
        private Vector3 m_CurrentCheckpointPosition;
        private float m_InvulnerabilityTimer;
        private float m_FlashTimer;
        private bool m_FlashState;
        private bool m_IsRespawning;
        private Coroutine m_RespawnCoroutine;
        private AudioClip m_HurtClip;
        private AudioClip m_HealClip;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => currentHealth;
        public bool IsInvulnerable => m_InvulnerabilityTimer > 0f || m_IsRespawning;

        private void Awake()
        {
            m_PlayerController = GetComponent<PlayerController2D>();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            currentHealth = Mathf.Clamp(currentHealth, 1, maxHealth);
            m_CurrentCheckpointPosition = transform.position;

            m_HurtClip = GameJuice.CreateProceduralTone("SFX_PlayerHurt", 220f, 95f, 0.14f, 0.30f);
            m_HealClip = GameJuice.CreateProceduralTone("SFX_CheckpointHeal", 380f, 760f, 0.18f, 0.25f);
        }

        private void Start()
        {
            if (healthUI == null)
            {
                healthUI = FindFirstObjectByType<HealthUI>();
            }

            NotifyHealthUI();
        }

        private void Update()
        {
            if (m_InvulnerabilityTimer > 0f)
            {
                m_InvulnerabilityTimer -= Time.deltaTime;
                m_FlashTimer -= Time.deltaTime;

                if (m_FlashTimer <= 0f)
                {
                    m_FlashTimer = flashInterval;
                    m_FlashState = !m_FlashState;
                    ApplyFlashVisual(m_FlashState);
                }

                if (m_InvulnerabilityTimer <= 0f)
                {
                    m_InvulnerabilityTimer = 0f;
                    ApplyFlashVisual(false);
                }
            }
        }

        public void SetHealthUI(HealthUI ui)
        {
            healthUI = ui;
            NotifyHealthUI();
        }

        /// <summary>
        /// Applies damage to the player, calculates directional knockback away from sourcePosition
        /// with a guaranteed upward lift (y >= 0.35f), locks input for 0.15s, and grants 1.0s i-frames.
        /// </summary>
        public void TakeDamage(int amount, Vector2 sourcePosition)
        {
            if (amount <= 0 || m_InvulnerabilityTimer > 0f || m_IsRespawning)
            {
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - amount);
            NotifyHealthUI();

            // Calculate relative knockback direction with upward bias so player never snags on floor
            Vector2 playerPos = transform.position;
            Vector2 delta = playerPos - sourcePosition;
            if (delta.sqrMagnitude < 0.0001f)
            {
                delta = new Vector2(-m_PlayerController.FacingDirection, 0.5f);
            }

            Vector2 knockbackDir = delta.normalized;
            knockbackDir.y = Mathf.Max(knockbackDir.y, 0.35f);
            knockbackDir.Normalize();

            if (currentHealth <= 0)
            {
                DieAndRespawn();
                return;
            }

            m_InvulnerabilityTimer = invulnerabilityDuration;
            m_FlashTimer = flashInterval;
            m_FlashState = true;
            ApplyFlashVisual(true);

            if (m_PlayerController != null)
            {
                m_PlayerController.ApplyKnockback(knockbackDir * knockbackForce, knockbackControlLockDuration);
                m_PlayerController.PlayExternalClip(m_HurtClip);
            }

            GameJuice.TriggerHitStop(0.03f, 0.12f);
            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D camFollow))
            {
                camFollow.TriggerShake(0.14f, 0.20f);
            }
        }

        /// <summary>
        /// Registers a new active checkpoint and heals the player to full HP (5/5).
        /// </summary>
        public void RegisterCheckpoint(Checkpoint checkpoint, Vector3 respawnWorldPos)
        {
            bool isNew = m_ActiveCheckpoint != checkpoint;
            m_ActiveCheckpoint = checkpoint;
            m_CurrentCheckpointPosition = respawnWorldPos;

            if (m_PlayerController != null)
            {
                m_PlayerController.SetSpawnPoint(respawnWorldPos);
            }

            if (currentHealth < maxHealth || isNew)
            {
                RestoreFullHealth(playAudio: isNew);
            }
        }

        public void RestoreFullHealth(bool playAudio = false)
        {
            currentHealth = maxHealth;
            m_InvulnerabilityTimer = 0f;
            ApplyFlashVisual(false);
            NotifyHealthUI();

            if (playAudio && m_PlayerController != null)
            {
                m_PlayerController.PlayExternalClip(m_HealClip);
            }
        }

        /// <summary>
        /// Triggers the death sequence:
        /// 1. Player disappears into a particle burst + camera shake.
        /// 2. Screen fades to dark.
        /// 3. All Enemies & Pogo Shards respawn, Player moves to active Checkpoint with 5/5 HP.
        /// 4. Screen brightens back and Player spawns.
        /// </summary>
        public void DieAndRespawn()
        {
            if (m_IsRespawning)
            {
                return;
            }

            if (m_RespawnCoroutine != null)
            {
                StopCoroutine(m_RespawnCoroutine);
            }

            m_RespawnCoroutine = StartCoroutine(DeathAndRespawnRoutine());
        }

        private IEnumerator DeathAndRespawnRoutine()
        {
            m_IsRespawning = true;
            m_InvulnerabilityTimer = 0f;
            ApplyFlashVisual(false);

            currentHealth = 0;
            NotifyHealthUI();

            // 1. Player disappears into particle burst
            Vector3 deathPos = transform.position;
            GameJuice.SpawnPlayerDeathFX(deathPos);

            if (m_PlayerController != null)
            {
                m_PlayerController.PlayExternalClip(m_HurtClip);
                m_PlayerController.SetDeathFrozen(true);
            }
            else if (spriteRenderer != null)
            {
                spriteRenderer.enabled = false;
            }

            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D camFollow))
            {
                camFollow.TriggerShake(0.18f, 0.24f);
            }

            if (healthUI == null)
            {
                healthUI = FindFirstObjectByType<HealthUI>();
            }

            // 2. Fade screen to dark over deathFadeOutDuration (~0.18s)
            float elapsed = 0f;
            float fadeOutTime = Mathf.Max(0.05f, deathFadeOutDuration);
            while (elapsed < fadeOutTime)
            {
                elapsed += Time.unscaledDeltaTime;
                if (healthUI != null)
                {
                    healthUI.SetScreenFadeAlpha(elapsed / fadeOutTime);
                }

                yield return null;
            }

            if (healthUI != null)
            {
                healthUI.SetScreenFadeAlpha(1f);
            }

            // 3. Reset world while screen is dark: respawn all Enemies & Pogo Shards, move Player to Checkpoint, heal 5/5
            PogoShard.RestoreAllShardsInScene();
            EnemyBase.RespawnAllEnemiesInScene();

            currentHealth = maxHealth;
            NotifyHealthUI();

            if (m_PlayerController != null)
            {
                m_PlayerController.SetSpawnPoint(m_CurrentCheckpointPosition);
                m_PlayerController.RespawnPlayer();
            }
            else
            {
                transform.position = m_CurrentCheckpointPosition;
            }

            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D camSnap))
            {
                camSnap.SnapToTarget();
            }

            if (deathBlackHoldDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(deathBlackHoldDuration);
            }

            // 4. Reveal Player at Checkpoint with spawn burst & brighten screen back
            if (m_PlayerController != null)
            {
                m_PlayerController.SetDeathFrozen(false);
                m_PlayerController.PlayExternalClip(m_HealClip);
            }
            else if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
            }

            GameJuice.SpawnPogoImpactFX(transform.position);
            OnPlayerDied?.Invoke();

            float fadeInElapsed = 0f;
            float fadeInTime = Mathf.Max(0.05f, respawnFadeInDuration);
            while (fadeInElapsed < fadeInTime)
            {
                fadeInElapsed += Time.unscaledDeltaTime;
                if (healthUI != null)
                {
                    healthUI.SetScreenFadeAlpha(1f - (fadeInElapsed / fadeInTime));
                }

                yield return null;
            }

            if (healthUI != null)
            {
                healthUI.SetScreenFadeAlpha(0f);
            }

            m_InvulnerabilityTimer = 0.5f;
            m_FlashTimer = flashInterval;
            m_IsRespawning = false;
            m_RespawnCoroutine = null;
        }

        private void ApplyFlashVisual(bool dimmed)
        {
            if (spriteRenderer == null)
            {
                return;
            }

            Color c = spriteRenderer.color;
            c.a = dimmed ? 0.32f : 1.0f;
            spriteRenderer.color = c;
        }

        private void NotifyHealthUI()
        {
            if (healthUI != null)
            {
                healthUI.UpdateHealthBars(currentHealth, maxHealth);
            }

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }
    }
}
