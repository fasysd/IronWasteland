using System;
using UnityEngine;

namespace IronWasteland.Enemies.D1onk.VFX
{
    /// <summary>
    /// Đạn tên lửa bắn từ 14 nòng súng của Trưởng Quản Ngục D1onk (Bị động Pháo Hạm Đa Nòng).
    /// - Quản lý quỹ đạo bay và phát hiện va chạm mục tiêu qua EnemyTargetUtility.
    /// - KHÔNG tự gây sát thương: chỉ bắn event OnTargetHit để Brain/Heart xử lý sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    public class D1onkMissileProjectile : MonoBehaviour
    {
        [Header("Flight Settings")]
        [Tooltip("Tốc độ bay của tên lửa (m/s).")]
        [SerializeField, Min(1f)] private float flySpeed = 12f;

        [Tooltip("Gia tốc tăng tốc khi bay (m/s^2).")]
        [SerializeField, Min(0f)] private float acceleration = 6f;

        [Tooltip("Tốc độ quay bẻ lái hướng về mục tiêu (độ/giây, 0 = bay thẳng).")]
        [SerializeField, Min(0f)] private float turnSpeed = 60f;

        [Tooltip("Thời gian sống tối đa trước khi tự phát nổ (giây).")]
        [SerializeField, Min(0.5f)] private float maxLifetime = 5f;

        [Tooltip("Bán kính nổ va chạm.")]
        [SerializeField, Min(0.2f)] private float hitRadius = 0.8f;

        [Header("Components & Prefabs")]
        [SerializeField] private SpriteRenderer missileSprite;
        [SerializeField] private TrailRenderer thrusterTrail;
        [SerializeField] private ParticleSystem exhaustParticles;
        [SerializeField] private GameObject impactExplosionPrefab;

        /// <summary>Kích hoạt khi tên lửa chạm mục tiêu hợp lệ (trước khi Detonate).</summary>
        public event Action<D1onkMissileProjectile, Component> OnTargetHit;

        private Transform m_Target;
        private Vector2 m_FlyDirection = Vector2.right;
        private float m_CurrentSpeed;
        private float m_Age = 0f;
        private bool m_Detonated = false;
        private float m_Damage = 25f;
        private EnemyBrain m_Owner = null;

        public float Damage => m_Damage;
        public float CurrentSpeed => m_CurrentSpeed;
        public Vector2 FlyDirection => m_FlyDirection;
        public bool IsDetonated => m_Detonated;
        public EnemyBrain Owner => m_Owner;

        public void Initialize(Vector2 initialDirection, Transform target = null, float initialSpeed = -1f, float damage = 25f, EnemyBrain owner = null)
        {
            m_FlyDirection = initialDirection.sqrMagnitude > 0.001f ? initialDirection.normalized : Vector2.right;
            m_Target = target;
            m_CurrentSpeed = initialSpeed > 0f ? initialSpeed : flySpeed;
            m_Damage = damage;
            m_Owner = owner;
            m_Age = 0f;
            m_Detonated = false;

            float angle = Mathf.Atan2(m_FlyDirection.y, m_FlyDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            if (exhaustParticles != null)
            {
                exhaustParticles.Play();
            }
        }

        private void Update()
        {
            ManualTick(Time.deltaTime);
        }

        public void ManualTick(float dt)
        {
            if (m_Detonated) return;

            m_Age += dt;
            m_CurrentSpeed += acceleration * dt;

            if (m_Target != null && m_Target.gameObject.activeInHierarchy && turnSpeed > 0f)
            {
                Vector2 toTarget = (Vector2)m_Target.position - (Vector2)transform.position;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    m_FlyDirection = Vector3.RotateTowards(m_FlyDirection, toTarget.normalized, turnSpeed * Mathf.Deg2Rad * dt, 0f);
                    m_FlyDirection.Normalize();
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

            transform.position += (Vector3)(m_FlyDirection * (m_CurrentSpeed * dt));
            float angle = Mathf.Atan2(m_FlyDirection.y, m_FlyDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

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

            if (thrusterTrail != null)
            {
                thrusterTrail.transform.SetParent(null);
                thrusterTrail.emitting = false;
                if (Application.isPlaying)
                    Destroy(thrusterTrail.gameObject, Mathf.Max(0.5f, thrusterTrail.time + 0.1f));
                else
                    DestroyImmediate(thrusterTrail.gameObject);
            }

            if (exhaustParticles != null)
            {
                exhaustParticles.transform.SetParent(null);
                exhaustParticles.Stop();
                if (Application.isPlaying)
                    Destroy(exhaustParticles.gameObject, 1.0f);
                else
                    DestroyImmediate(exhaustParticles.gameObject);
            }

            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
