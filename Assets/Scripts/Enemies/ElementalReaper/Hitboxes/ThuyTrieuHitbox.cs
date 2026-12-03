using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper.Hitboxes
{
    /// <summary>
    /// Hitbox kỹ năng Sóng Thủy Triều (ThuyTrieu):
    /// - PolygonCollider2D hình nón bán kính 4m (cung góc 60° phía trước), isTrigger = true.
    /// - Phát hiện mục tiêu qua EnemyTargetUtility và bắn event OnTargetHit(hitbox, target, knockbackDir).
    /// - KHÔNG tự gây sát thương hay đẩy lùi.
    /// </summary>
    [DisallowMultipleComponent]
    public class ThuyTrieuHitbox : MonoBehaviour
    {
        [Header("Hitbox Specs")]
        [Tooltip("Bán kính luồng sóng nón (m). Chuẩn GDD là 4m.")]
        [SerializeField, Min(0.5f)] private float radius = 4f;

        [Tooltip("Góc mở hình nón (độ). Chuẩn GDD là 60°.")]
        [SerializeField, Range(10f, 180f)] private float coneAngle = 60f;

        [Tooltip("Khoảng cách đẩy lùi Knockback (m). Chuẩn GDD là 3m.")]
        [SerializeField, Min(0.1f)] private float knockbackDistance = 3f;

        [Tooltip("Thời gian đẩy lùi Knockback (giây). Chuẩn GDD là 0.25s.")]
        [SerializeField, Min(0.05f)] private float knockbackDuration = 0.25f;

        [Tooltip("Tỷ lệ sát thương theo ATK của Boss (1.0 = 100%).")]
        [SerializeField, Min(0f)] private float damageRatio = 1.0f;

        [Tooltip("Thời gian tồn tại của hitbox (giây).")]
        [SerializeField, Min(0.05f)] private float lifetime = 0.6f;

        public event Action<ThuyTrieuHitbox, Component, Vector2> OnTargetHit;

        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private float m_Age;
        private bool m_Initialized;

        public float Radius => radius;
        public float ConeAngle => coneAngle;
        public float KnockbackDistance => knockbackDistance;
        public float KnockbackDuration => knockbackDuration;
        public float DamageRatio => damageRatio;
        public bool IsInitialized => m_Initialized;
        public IReadOnlyCollection<Component> DetectedTargets => m_DetectedTargets;

        private void Awake()
        {
            UpdateCollider();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            UpdateCollider();
            var vfx = GetComponent<VFX.ThuyTrieuVFX>();
            if (vfx != null)
            {
                vfx.SyncSettingsFromHitbox();
            }
        }
#endif

        public void UpdateCollider()
        {
            var poly = GetComponent<PolygonCollider2D>();
            if (poly == null) return;

            poly.isTrigger = true;
            int pointCount = 13;
            Vector2[] points = new Vector2[pointCount + 1];
            points[0] = Vector2.zero;
            float halfAngle = coneAngle * 0.5f * Mathf.Deg2Rad;
            float startAngle = -halfAngle;
            float endAngle = halfAngle;
            for (int i = 0; i < pointCount; i++)
            {
                float a = Mathf.Lerp(startAngle, endAngle, (float)i / (pointCount - 1));
                points[i + 1] = new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
            }
            poly.points = points;
        }

        public void Initialize(EnemyBrain owner, float bossAttack)
        {
            m_Owner = owner;
            m_BossAttack = bossAttack;
            m_DetectedTargets.Clear();
            m_Initialized = true;
            m_Age = 0f;
            UpdateCollider();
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
            HandleTrigger(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            HandleTrigger(other);
        }

        private void HandleTrigger(Collider2D other)
        {
            if (other == null) return;

            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out bool isAlive) && isAlive)
            {
                NotifyTargetHit(target);
            }
        }

        public void NotifyTargetHit(Component target)
        {
            if (target == null || !EnemyTargetUtility.IsTargetAlive(target)) return;
            if (!m_DetectedTargets.Add(target)) return;

            Vector2 origin = m_Owner != null ? (Vector2)m_Owner.transform.position : (Vector2)transform.position;
            Vector2 dir = ((Vector2)target.transform.position - origin).normalized;
            if (dir.sqrMagnitude < 0.001f)
            {
                dir = transform.right;
            }

            OnTargetHit?.Invoke(this, target, dir);
        }
    }
}
