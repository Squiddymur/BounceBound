using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Flat-color projectile fired by GroundShooterEnemy.
    /// Deals 1 damage + directional knockback when hitting the Player.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
    public class EnemyProjectile : MonoBehaviour
    {
        [SerializeField] private float speed = 8.5f;
        [SerializeField] private float maxLifetime = 3.5f;
        [SerializeField] private int damage = 1;
        [SerializeField] private LayerMask groundLayer;

        private Vector2 m_Direction = Vector2.right;
        private float m_LifetimeTimer;

        public void Initialize(Vector2 direction, float projectileSpeed, int projectileDamage, LayerMask groundMask)
        {
            m_Direction = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
            speed = projectileSpeed;
            damage = projectileDamage;
            groundLayer = groundMask;
            m_LifetimeTimer = maxLifetime;
        }

        private void Awake()
        {
            m_LifetimeTimer = maxLifetime;
            BoxCollider2D col = GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Update()
        {
            transform.position += (Vector3)(m_Direction * (speed * Time.deltaTime));
            m_LifetimeTimer -= Time.deltaTime;
            if (m_LifetimeTimer <= 0f)
            {
                Destroy(gameObject);
            }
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

            if (player != null)
            {
                if (player.TryGetComponent(out PlayerHealth health))
                {
                    health.TakeDamage(damage, transform.position);
                }

                Destroy(gameObject);
                return;
            }

            if (((1 << other.gameObject.layer) & groundLayer.value) != 0)
            {
                Destroy(gameObject);
            }
        }
    }
}
