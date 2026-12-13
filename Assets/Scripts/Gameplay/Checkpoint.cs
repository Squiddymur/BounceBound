using System.Collections.Generic;
using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Area Checkpoint & Monolith Goal Portal trigger.
    /// Stores the player's latest respawn point and restores HP to 5/5 on activation.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Checkpoint : MonoBehaviour
    {
        private static readonly List<Checkpoint> s_AllCheckpoints = new();

        [Header("Checkpoint Settings")]
        [SerializeField] private string areaTitle = "Area 1 - Open Field";
        [SerializeField] private Vector3 spawnOffset = new(0f, 0.8f, 0f);
        [SerializeField] private bool isGoalPortal = false;

        [Header("Visual Colors")]
        [SerializeField] private SpriteRenderer beaconRenderer;
        [SerializeField] private Color inactiveColor = new Color32(0x64, 0x74, 0x8B, 0xFF); // Slate (#64748B)
        [SerializeField] private Color activeColor = new Color32(0x10, 0xB9, 0x81, 0xFF);   // Emerald (#10B981)
        [SerializeField] private Color goalPortalColor = new Color32(0xF5, 0x9E, 0x0B, 0xFF); // Gold (#F59E0B)

        private bool m_IsActivated;

        public string AreaTitle => areaTitle;
        public bool IsGoalPortal => isGoalPortal;

        private void Awake()
        {
            if (!s_AllCheckpoints.Contains(this))
            {
                s_AllCheckpoints.Add(this);
            }

            if (beaconRenderer == null)
            {
                beaconRenderer = GetComponent<SpriteRenderer>();
            }

            BoxCollider2D col = GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            UpdateVisualColor();
        }

        private void OnDestroy()
        {
            s_AllCheckpoints.Remove(this);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            PlayerController2D player = other.GetComponent<PlayerController2D>();
            if (player == null)
            {
                player = other.GetComponentInParent<PlayerController2D>();
            }

            if (player == null)
            {
                return;
            }

            ActivateCheckpoint(player);
        }

        public void ActivateCheckpoint(PlayerController2D player)
        {
            foreach (Checkpoint cp in s_AllCheckpoints)
            {
                if (cp != null && cp != this && !cp.isGoalPortal)
                {
                    cp.m_IsActivated = false;
                    cp.UpdateVisualColor();
                }
            }

            bool firstTimeActivation = !m_IsActivated;
            m_IsActivated = true;
            UpdateVisualColor();

            Vector3 respawnPos = transform.position + spawnOffset;
            if (player.TryGetComponent(out PlayerHealth playerHealth))
            {
                playerHealth.RegisterCheckpoint(this, respawnPos);
            }
            else
            {
                player.SetSpawnPoint(respawnPos);
            }

            if (firstTimeActivation)
            {
                GameJuice.SpawnPogoImpactFX(transform.position + new Vector3(0f, 0.5f, 0f));
                Debug.Log(isGoalPortal
                    ? $"[Bouncebound Debug] Goal Reached | {areaTitle}"
                    : $"[Bouncebound Debug] Checkpoint Berhasil | {areaTitle}", this);
            }

            if (isGoalPortal)
            {
                HealthUI ui = FindFirstObjectByType<HealthUI>();
                if (ui != null)
                {
                    ui.ShowVictoryBanner();
                }
            }
        }

        private void UpdateVisualColor()
        {
            if (beaconRenderer == null)
            {
                return;
            }

            if (isGoalPortal)
            {
                beaconRenderer.color = goalPortalColor;
            }
            else
            {
                beaconRenderer.color = m_IsActivated ? activeColor : inactiveColor;
            }
        }
    }
}
