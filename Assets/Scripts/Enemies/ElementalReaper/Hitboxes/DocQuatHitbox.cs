using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper.Hitboxes
{
    /// <summary>
    /// Hitbox kỹ năng Độc Quật (DocQuat 180°):
    /// - PolygonCollider2D bán nguyệt 180 độ bán kính 4m, isTrigger = true.
    /// - Phát hiện mục tiêu qua EnemyTargetUtility và bắn event OnTargetHit về Brain.
    /// - KHÔNG tự gây sát thương, làm chậm hay giảm giáp.
    /// </summary>
    [DisallowMultipleComponent]
    public class DocQuatHitbox : MonoBehaviour
    {
        [Header("Hitbox Specs")]
        [Tooltip("Bán kính bán nguyệt quét (m). Chuẩn GDD là 4m.")]
        [SerializeField, Min(0.5f)] private float radius = 4f;

        [Tooltip("Tỷ lệ sát thương theo ATK của Boss (1.0 = 100%).")]
        [SerializeField, Min(0f)] private float damageRatio = 1.0f;

        [Tooltip("Tỷ lệ làm chậm (0.2 = 20%).")]
        [SerializeField, Range(0.01f, 1f)] private float slowRatio = 0.2f;

        [Tooltip("Thời gian làm chậm (giây).")]
        [SerializeField, Min(0.5f)] private float slowDuration = 5.0f;

        [Tooltip("Tỷ lệ giảm phòng thủ DEF (0.1 = 10%).")]
        [SerializeField, Range(0.01f, 1f)] private float defReductionRatio = 0.1f;

        [Tooltip("Thời gian giảm phòng thủ (giây).")]
        [SerializeField, Min(0.5f)] private float defReductionDuration = 5.0f;

        [Tooltip("Thời gian tồn tại của hitbox (giây).")]
        [SerializeField, Min(0.05f)] private float lifetime = 0.45f;

        public event Action<DocQuatHitbox, Component> OnTargetHit;

        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private float m_Age;
        private bool m_Initialized;

        public float Radius => radius;
        public float DamageRatio => damageRatio;
        public float SlowRatio => slowRatio;
        public float SlowDuration => slowDuration;
        public float DefReductionRatio => defReductionRatio;
        public float DefReductionDuration => defReductionDuration;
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
        }
#endif

        public void UpdateCollider()
        {
            var poly = GetComponent<PolygonCollider2D>();
            if (poly == null) return;

            poly.isTrigger = true;
            int count = 13;
            Vector2[] points = new Vector2[count + 1];
            points[0] = Vector2.zero;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, (float)i / (count - 1));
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

            OnTargetHit?.Invoke(this, target);
        }
    }
}
