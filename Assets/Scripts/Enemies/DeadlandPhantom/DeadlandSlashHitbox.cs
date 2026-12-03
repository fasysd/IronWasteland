using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.DeadlandPhantom
{
    /// <summary>
    /// Hitbox của kỹ năng Vết Chém Tử Địa (DeadlandSlash):
    /// - Phát hiện mục tiêu qua Trigger Collider + EnemyTargetUtility.
    /// - KHÔNG tự gây sát thương: chỉ bắn event OnTargetHit để Brain tính phân tầng sát thương và gây damage.
    /// </summary>
    [DisallowMultipleComponent]
    public class DeadlandSlashHitbox : MonoBehaviour
    {
        [Header("Hitbox Specs")]
        [Tooltip("Ngưỡng cự ly cận chiến chịu đòn nặng (m). Chuẩn GDD là 2m.")]
        [SerializeField, Min(0.1f)] private float innerThreshold = 2.0f;

        [Tooltip("Tỷ lệ sát thương vùng trong (<= innerThreshold). 1.5 = 150% ATK.")]
        [SerializeField, Min(0f)] private float innerDamageRatio = 1.5f;

        [Tooltip("Tỷ lệ sát thương vùng ngoài (innerThreshold -> maxRadius). 1.0 = 100% ATK.")]
        [SerializeField, Min(0f)] private float outerDamageRatio = 1.0f;

        [Tooltip("Thời gian tồn tại của hitbox trước khi tự hủy (giây).")]
        [SerializeField, Min(0.05f)] private float lifetime = 0.35f;

        /// <summary>Kích hoạt khi phát hiện một mục tiêu hợp lệ trong phạm vi vết chém (mỗi mục tiêu tối đa 1 lần).</summary>
        public event Action<DeadlandSlashHitbox, Component> OnTargetHit;

        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private CircleCollider2D m_CircleCollider;
        private float m_Age;
        private bool m_Initialized;

        public float InnerThreshold => innerThreshold;
        public float InnerDamageRatio => innerDamageRatio;
        public float OuterDamageRatio => outerDamageRatio;
        public float BossAttack => m_BossAttack;
        public IReadOnlyCollection<Component> DetectedTargets => m_DetectedTargets;
        public bool IsInitialized => m_Initialized;

        private void Awake()
        {
            m_CircleCollider = GetComponent<CircleCollider2D>();

            if (m_CircleCollider == null)
            {
                Debug.LogWarning($"[DeadlandSlashHitbox] CircleCollider2D is not found on '{gameObject.name}'. Hitbox cannot detect collisions.");
            }
        }

        public void Initialize(EnemyBrain owner, float bossAttack, float customRadius = -1f)
        {
            m_Owner = owner;
            m_BossAttack = bossAttack;
            m_DetectedTargets.Clear();

            m_Initialized = true;
            m_Age = 0f;
        }

        public float GetDamageRatio(Component target)
        {
            if (target == null) return outerDamageRatio;
            float distance = Vector2.Distance(transform.position, target.transform.position);
            return distance <= innerThreshold ? innerDamageRatio : outerDamageRatio;
        }

        private void Update()
        {
            m_Age += Time.deltaTime;
            if (m_Age >= lifetime)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandleTriggerEnter(other);
        }

        private void HandleTriggerEnter(Collider2D other)
        {
            if (!m_Initialized || other == null) return;

            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out bool isAlive) && isAlive)
            {
                NotifyTargetHit(target);
            }
        }

        public void NotifyTargetHit(Component target)
        {
            if (target == null || !EnemyTargetUtility.IsTargetAlive(target)) return;
            if (!m_DetectedTargets.Add(target)) return;

            OnTargetHit?.Invoke(this, target);
        }
    }
}
