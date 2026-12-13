using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Smooth 2D camera follow controller with unscaled-time trauma/magnitude screen shake.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        [Header("Follow Target")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 followOffset = new(0f, 1.25f, -10f);
        [SerializeField] private float smoothSpeed = 10f;

        [Header("Vertical Clamp")]
        [SerializeField] private bool clampMinY = true;
        [SerializeField] private float minCameraY = -1.2f;

        private Vector3 m_CurrentBasePosition;
        private float m_ShakeTimer;
        private float m_ShakeDuration;
        private float m_ShakeMagnitude;
        private bool m_Initialized;

        public Transform Target
        {
            get => target;
            set
            {
                target = value;
                SnapToTarget();
            }
        }

        private void Awake()
        {
            m_CurrentBasePosition = transform.position;
        }

        private void Start()
        {
            if (target == null)
            {
                PlayerController2D player = FindFirstObjectByType<PlayerController2D>();
                if (player != null)
                {
                    target = player.transform;
                }
            }

            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target != null)
            {
                Vector3 desired = target.position + followOffset;
                desired.z = followOffset.z;
                if (clampMinY && desired.y < minCameraY)
                {
                    desired.y = minCameraY;
                }

                if (!m_Initialized)
                {
                    m_CurrentBasePosition = desired;
                    m_Initialized = true;
                }
                else
                {
                    float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
                    float t = 1f - Mathf.Exp(-smoothSpeed * dt);
                    m_CurrentBasePosition = Vector3.Lerp(m_CurrentBasePosition, desired, t);
                }
            }

            Vector3 shakeOffset = Vector3.zero;
            if (m_ShakeTimer > 0f)
            {
                m_ShakeTimer -= Time.unscaledDeltaTime;
                float normalizedRemaining = m_ShakeDuration > 0.0001f
                    ? Mathf.Clamp01(m_ShakeTimer / m_ShakeDuration)
                    : 0f;
                float currentMag = m_ShakeMagnitude * normalizedRemaining;
                Vector2 rand = Random.insideUnitCircle * currentMag;
                shakeOffset = new Vector3(rand.x, rand.y, 0f);
            }

            transform.position = m_CurrentBasePosition + shakeOffset;
        }

        /// <summary>
        /// Triggers an immediate 2D camera shake (default duration: 0.12s, magnitude: 0.15f).
        /// </summary>
        public void TriggerShake(float duration = 0.12f, float magnitude = 0.15f)
        {
            m_ShakeDuration = Mathf.Max(0.01f, duration);
            m_ShakeTimer = m_ShakeDuration;
            m_ShakeMagnitude = Mathf.Max(0f, magnitude);
        }

        public void SnapToTarget()
        {
            if (target == null)
            {
                return;
            }

            Vector3 desired = target.position + followOffset;
            desired.z = followOffset.z;
            if (clampMinY && desired.y < minCameraY)
            {
                desired.y = minCameraY;
            }

            m_CurrentBasePosition = desired;
            m_Initialized = true;
            transform.position = m_CurrentBasePosition;
        }
    }
}
