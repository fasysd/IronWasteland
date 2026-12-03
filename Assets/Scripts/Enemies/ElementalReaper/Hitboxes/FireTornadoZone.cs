using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper.Hitboxes
{
    /// <summary>
    /// Vùng kỹ năng Lốc Xoáy Lửa (FireTornadoZone):
    /// - CircleCollider2D bán kính 2m, isTrigger = true.
    /// - Tồn tại 1.5s, mỗi 0.5s quét mục tiêu trong vùng qua EnemyTargetUtility và bắn event OnTickTargetsDetected.
    /// - KHÔNG tự gây sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CircleCollider2D))]
    public class FireTornadoZone : MonoBehaviour
    {
        [Header("Zone Specs")]
        [Tooltip("Bán kính lốc xoáy (m). Chuẩn GDD là 2m.")]
        [SerializeField, Min(0.5f)] private float radius = 2.0f;

        [Tooltip("Tỷ lệ sát thương mỗi tick theo ATK của Boss (0.1 = 10%).")]
        [SerializeField, Min(0f)] private float damagePerTickRatio = 0.1f;

        [Tooltip("Chu kỳ quét (giây). Chuẩn GDD là 0.5s.")]
        [SerializeField, Min(0.1f)] private float tickInterval = 0.5f;

        [Tooltip("Thời gian tồn tại của lốc xoáy (giây). Chuẩn GDD là 1.5s.")]
        [SerializeField, Min(0.2f)] private float duration = 1.5f;

        public event Action<FireTornadoZone, HashSet<Component>> OnTickTargetsDetected;

        private readonly List<Component> m_InsideTargets = new List<Component>();
        private readonly HashSet<Component> m_TickBatch = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private float m_Age;
        private float m_NextTickTime;
        private bool m_Initialized;

        public float Radius => radius;
        public float DamagePerTickRatio => damagePerTickRatio;
        public float TickInterval => tickInterval;
        public float Duration => duration;
        public bool IsInitialized => m_Initialized;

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
            var col = GetComponent<CircleCollider2D>();
            if (col != null)
            {
                col.isTrigger = true;
                col.radius = radius;
            }
        }

        public void Initialize(EnemyBrain owner, float bossAttack)
        {
            m_Owner = owner;
            m_BossAttack = bossAttack;
            m_InsideTargets.Clear();
            m_Initialized = true;
            m_Age = 0f;
            m_NextTickTime = 0f;
            UpdateCollider();
        }

        private void Update()
        {
            m_Age += Time.deltaTime;

            if (m_Age >= m_NextTickTime)
            {
                EmitTargetsTick();
                m_NextTickTime += tickInterval;
            }

            if (m_Age >= duration)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        private void EmitTargetsTick()
        {
            m_TickBatch.Clear();
            for (int i = m_InsideTargets.Count - 1; i >= 0; i--)
            {
                Component target = m_InsideTargets[i];
                if (target == null || !EnemyTargetUtility.IsTargetAlive(target))
                {
                    m_InsideTargets.RemoveAt(i);
                    continue;
                }
                m_TickBatch.Add(target);
            }

            if (m_TickBatch.Count > 0)
            {
                OnTickTargetsDetected?.Invoke(this, m_TickBatch);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out bool isAlive) && isAlive)
            {
                if (!m_InsideTargets.Contains(target))
                {
                    m_InsideTargets.Add(target);
                }
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out _))
            {
                m_InsideTargets.Remove(target);
            }
        }
    }
}
