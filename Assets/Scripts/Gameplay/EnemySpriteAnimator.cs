using System;
using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Direct C# SpriteRenderer animator for the 3 Bouncebound enemy types:
    /// - Patrol (4 frames, loop)
    /// - WindUp / Aim (2 frames, loop/hold)
    /// - Action: Charging / Fire / Swooping (3 frames, loop or play-once)
    /// </summary>
    public class EnemySpriteAnimator : MonoBehaviour
    {
        public enum EnemyKind
        {
            GroundCharger,
            GroundShooter,
            AirSwooper
        }

        public enum EnemyAnimState
        {
            Patrol = 0,
            WindUp = 1,
            Action = 2
        }

        [Header("Enemy Type & References")]
        [SerializeField] private EnemyKind enemyKind = EnemyKind.GroundCharger;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Texture2D sheetTexture;

        [Header("Animation Frames (Facing Right by Default)")]
        [SerializeField] private Sprite[] patrolSprites = Array.Empty<Sprite>();
        [SerializeField] private float patrolFps = 9f;

        [SerializeField] private Sprite[] windUpSprites = Array.Empty<Sprite>();
        [SerializeField] private float windUpFps = 8f;

        [SerializeField] private Sprite[] actionSprites = Array.Empty<Sprite>();
        [SerializeField] private float actionFps = 13f;

        private EnemyAnimState m_State = EnemyAnimState.Patrol;
        private bool m_LoopAction = true;
        private int m_CurrentFrame;
        private float m_FrameTimer;
        private Sprite m_LastAssignedSprite;

        public bool HasValidSprites =>
            (patrolSprites != null && patrolSprites.Length > 0 && patrolSprites[0] != null) ||
            (windUpSprites != null && windUpSprites.Length > 0 && windUpSprites[0] != null) ||
            (actionSprites != null && actionSprites.Length > 0 && actionSprites[0] != null);

        public const float AirSwooperPpu = 165f;
        public const float GroundShooterPpu = 175f;
        public const float GroundChargerPpu = 165f;

        // 9 frames per sheet: 0..3 Patrol, 4..5 WindUp, 6..8 Action
        public static readonly PlayerSpriteAnimator.FrameSliceSpec[] AirSwooperSliceSpecs =
        {
            new(41f, 529f, 171f, 217f, 0.50f, 0.50f),
            new(284f, 529f, 183f, 198f, 0.50f, 0.50f),
            new(520f, 529f, 233f, 137f, 0.50f, 0.50f),
            new(796f, 529f, 181f, 214f, 0.50f, 0.50f),
            new(18f, 298f, 217f, 163f, 0.50f, 0.50f),
            new(292f, 305f, 194f, 151f, 0.50f, 0.50f),
            new(83f, 35f, 192f, 201f, 0.50f, 0.50f),
            new(384f, 29f, 228f, 212f, 0.50f, 0.50f),
            new(712f, 29f, 233f, 154f, 0.50f, 0.50f)
        };

        public static readonly PlayerSpriteAnimator.FrameSliceSpec[] GroundShooterSliceSpecs =
        {
            new(43f, 530f, 209f, 172f, 0.50f, 0.48f),
            new(285f, 530f, 208f, 172f, 0.50f, 0.48f),
            new(523f, 530f, 211f, 180f, 0.50f, 0.48f),
            new(766f, 530f, 207f, 177f, 0.50f, 0.48f),
            new(281f, 281f, 206f, 201f, 0.50f, 0.48f),
            new(538f, 281f, 206f, 205f, 0.50f, 0.48f),
            new(59f, 30f, 200f, 212f, 0.50f, 0.48f),
            new(349f, 31f, 373f, 196f, 0.36f, 0.48f),
            new(752f, 30f, 215f, 200f, 0.50f, 0.48f)
        };

        public static readonly PlayerSpriteAnimator.FrameSliceSpec[] GroundChargerSliceSpecs =
        {
            new(17f, 537f, 239f, 169f, 0.50f, 0.48f),
            new(266f, 537f, 241f, 169f, 0.50f, 0.48f),
            new(516f, 539f, 240f, 167f, 0.50f, 0.48f),
            new(765f, 538f, 240f, 168f, 0.50f, 0.48f),
            new(24f, 279f, 229f, 184f, 0.50f, 0.48f),
            new(278f, 280f, 235f, 159f, 0.50f, 0.48f),
            new(23f, 29f, 281f, 172f, 0.50f, 0.48f),
            new(309f, 29f, 347f, 172f, 0.58f, 0.48f),
            new(656f, 29f, 346f, 172f, 0.58f, 0.48f)
        };

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            EnsureSlicedIfNeeded();
            ApplyCurrentSprite();
        }

        private void Update()
        {
            AdvanceAnimation(Time.deltaTime);
            ApplyCurrentSprite();
        }

        public void Configure(EnemyKind kind, Sprite[] allNineFrames, Texture2D sourceTexture)
        {
            enemyKind = kind;
            sheetTexture = sourceTexture;
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (allNineFrames != null && allNineFrames.Length >= 9)
            {
                patrolSprites = new[] { allNineFrames[0], allNineFrames[1], allNineFrames[2], allNineFrames[3] };
                windUpSprites = new[] { allNineFrames[4], allNineFrames[5] };
                actionSprites = new[] { allNineFrames[6], allNineFrames[7], allNineFrames[8] };
            }

            if (spriteRenderer != null && HasValidSprites)
            {
                spriteRenderer.color = Color.white;
                spriteRenderer.sprite = patrolSprites[0];
                m_LastAssignedSprite = patrolSprites[0];
            }
        }

        public void SetFacingDirection(int dir)
        {
            if (spriteRenderer != null && dir != 0)
            {
                spriteRenderer.flipX = dir < 0;
            }
        }

        public void SetState(EnemyAnimState nextState, bool loopAction = true)
        {
            if (m_State == nextState && m_LoopAction == loopAction)
            {
                return;
            }

            m_State = nextState;
            m_LoopAction = loopAction;
            m_CurrentFrame = 0;
            m_FrameTimer = 0f;
            ApplyCurrentSprite();
        }

        public void TriggerOneShotAction()
        {
            m_State = EnemyAnimState.Action;
            m_LoopAction = false;
            m_CurrentFrame = 0;
            m_FrameTimer = 0f;
            ApplyCurrentSprite();
        }

        private void EnsureSlicedIfNeeded()
        {
            if (HasValidSprites || sheetTexture == null)
            {
                return;
            }

            PlayerSpriteAnimator.FrameSliceSpec[] specs = GetSpecs(enemyKind);
            float ppu = GetPpu(enemyKind);
            string prefix = enemyKind.ToString();

            Sprite[] sliced = PlayerSpriteAnimator.EnsureSlicedOrFallback(null, sheetTexture, prefix, specs, ppu);
            Configure(enemyKind, sliced, sheetTexture);
        }

        public static PlayerSpriteAnimator.FrameSliceSpec[] GetSpecs(EnemyKind kind)
        {
            return kind switch
            {
                EnemyKind.AirSwooper => AirSwooperSliceSpecs,
                EnemyKind.GroundShooter => GroundShooterSliceSpecs,
                _ => GroundChargerSliceSpecs
            };
        }

        public static float GetPpu(EnemyKind kind)
        {
            return kind switch
            {
                EnemyKind.AirSwooper => AirSwooperPpu,
                EnemyKind.GroundShooter => GroundShooterPpu,
                _ => GroundChargerPpu
            };
        }

        private void AdvanceAnimation(float dt)
        {
            Sprite[] arr = GetActiveArray();
            if (arr == null || arr.Length == 0)
            {
                return;
            }

            float fps = m_State switch
            {
                EnemyAnimState.WindUp => windUpFps,
                EnemyAnimState.Action => actionFps,
                _ => patrolFps
            };

            float step = 1f / Mathf.Max(1f, fps);
            m_FrameTimer += dt;
            while (m_FrameTimer >= step)
            {
                m_FrameTimer -= step;
                if (m_State == EnemyAnimState.Action && !m_LoopAction)
                {
                    if (m_CurrentFrame + 1 < arr.Length)
                    {
                        m_CurrentFrame++;
                    }
                    else
                    {
                        m_State = EnemyAnimState.WindUp;
                        m_CurrentFrame = 0;
                        m_FrameTimer = 0f;
                        break;
                    }
                }
                else
                {
                    m_CurrentFrame = (m_CurrentFrame + 1) % arr.Length;
                }
            }
        }

        private Sprite[] GetActiveArray()
        {
            return m_State switch
            {
                EnemyAnimState.WindUp => (windUpSprites != null && windUpSprites.Length > 0) ? windUpSprites : patrolSprites,
                EnemyAnimState.Action => (actionSprites != null && actionSprites.Length > 0) ? actionSprites : patrolSprites,
                _ => patrolSprites
            };
        }

        private void ApplyCurrentSprite()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            Sprite[] arr = GetActiveArray();
            if (arr == null || arr.Length == 0)
            {
                return;
            }

            Sprite sp = arr[Mathf.Clamp(m_CurrentFrame, 0, arr.Length - 1)];
            if (sp != null && !ReferenceEquals(m_LastAssignedSprite, sp))
            {
                m_LastAssignedSprite = sp;
                spriteRenderer.sprite = sp;
            }
        }
    }
}
