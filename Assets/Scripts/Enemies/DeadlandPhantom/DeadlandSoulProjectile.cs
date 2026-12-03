using System;
using UnityEngine;

namespace IronWasteland.Enemies.DeadlandPhantom
{
    /// <summary>
    /// Đạn Linh Hồn Ma Hỏa (DeadlandSoul Projectile).
    /// - Quản lý quỹ đạo bay homing và phát hiện va chạm mục tiêu qua EnemyTargetUtility.
    /// - KHÔNG tự gây sát thương: chỉ bắn event OnTargetHit để Brain (hoặc chủ sở hữu) xử lý sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    public class DeadlandSoulProjectile : MonoBehaviour
    {
        [Header("Flight & Homing Settings")]
        [Tooltip("Tốc độ bay của linh hồn (m/s).")]
        [SerializeField, Min(1f)] private float flySpeed = 8f;

        [Tooltip("Tốc độ bẻ lái tìm mục tiêu (độ/giây).")]
        [SerializeField, Min(0f)] private float turnSpeed = 180f;

        [Tooltip("Thời gian sống tối đa trước khi tự phát nổ (giây).")]
        [SerializeField, Min(0.5f)] private float maxLifetime = 6f;

        [Tooltip("Bán kính nổ / va chạm.")]
        [SerializeField, Min(0.2f)] private float hitRadius = 0.6f;

        [Header("Components")]
        [SerializeField] private SpriteRenderer soulCoreSprite;
        [SerializeField] private ParticleSystem flameAuraParticles;
        [SerializeField] private TrailRenderer soulTrail;
        [SerializeField] private GameObject impactExplosionPrefab;

        /// <summary>Kích hoạt khi đạn chạm trúng mục tiêu hợp lệ (trước khi Detonate).</summary>
        public event Action<DeadlandSoulProjectile, Component> OnTargetHit;

        private Transform m_Target;
        private Vector2 m_FlyDirection = Vector2.right;
        private float m_Age;
        private bool m_Detonated;
        private float m_Damage;
        private EnemyBrain m_Owner;

        public float Damage => m_Damage;
        public EnemyBrain Owner => m_Owner;

        public void Initialize(Transform target, Vector2 initialDirection, float speed = 8f)
        {
            Initialize(target, initialDirection, speed, 0f, null);
        }

        public void Initialize(Transform target, Vector2 initialDirection, float speed, float damage, EnemyBrain owner)
        {
            m_Target = target;
            m_FlyDirection = initialDirection.sqrMagnitude > 0.001f ? initialDirection.normalized : Vector2.right;
            flySpeed = speed;
            m_Damage = damage;
            m_Owner = owner;
            m_Age = 0f;
            m_Detonated = false;

            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(m_FlyDirection.y, m_FlyDirection.x) * Mathf.Rad2Deg);
        }

        private void Update()
        {
            SimulateFlight(Time.deltaTime);
        }

        public void ManualTick(float dt)
        {
            SimulateFlight(dt);
        }

        private void SimulateFlight(float dt)
        {
            if (m_Detonated) return;

            m_Age += dt;

            if (m_Target != null)
            {
                Vector2 toTarget = (Vector2)m_Target.position - (Vector2)transform.position;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    Vector2 desiredDir = toTarget.normalized;
                    m_FlyDirection = Vector3.RotateTowards(m_FlyDirection, desiredDir, turnSpeed * Mathf.Deg2Rad * dt, 0f);
                }

                if (toTarget.magnitude <= hitRadius)
                {
                    if (EnemyTargetUtility.TryResolveTargetComponent(m_Target, out Component resolved, out bool isAlive) && isAlive)
                    {
                        OnTargetHit?.Invoke(this, resolved);
                    }
                    Detonate();
                    return;
                }
            }

            transform.position += (Vector3)(m_FlyDirection * (flySpeed * dt));
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(m_FlyDirection.y, m_FlyDirection.x) * Mathf.Rad2Deg);

            if (soulCoreSprite != null)
            {
                float pulse = 1f + 0.15f * Mathf.Sin(m_Age * 12f);
                soulCoreSprite.transform.localScale = new Vector3(pulse, pulse, 1f);
            }

            if (m_Age >= maxLifetime)
            {
                Detonate();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (m_Detonated || other == null) return;

            if (other.GetComponentInParent<EnemyBrain>() != null) return;

            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out bool isAlive) && isAlive)
            {
                OnTargetHit?.Invoke(this, target);
                Detonate();
                return;
            }

            if (!other.isTrigger)
            {
                Detonate();
            }
        }

        public void Detonate()
        {
            if (m_Detonated) return;
            m_Detonated = true;

            if (impactExplosionPrefab != null)
            {
                Instantiate(impactExplosionPrefab, transform.position, Quaternion.identity);
            }

            if (soulTrail != null)
            {
                soulTrail.transform.SetParent(null);
                soulTrail.emitting = false;
                if (Application.isPlaying)
                    Destroy(soulTrail.gameObject, Mathf.Max(0.5f, soulTrail.time + 0.1f));
                else
                    DestroyImmediate(soulTrail.gameObject);
            }

            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
