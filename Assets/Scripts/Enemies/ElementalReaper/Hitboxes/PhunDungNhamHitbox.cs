using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper.Hitboxes
{
    /// <summary>
    /// Hitbox kỹ năng Phun Dung Nham (PhunDungNham):
    /// - BoxCollider2D kích thước 16m x 1.2m, offset = (8m, 0m), isTrigger = true.
    /// - Phát hiện mục tiêu qua EnemyTargetUtility và bắn event OnTargetHit về Brain.
    /// - KHÔNG tự gây sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PhunDungNhamHitbox : MonoBehaviour
    {
        [Header("Hitbox Specs")]
        [Tooltip("Chiều dài tia dung nham (m). Chuẩn GDD là 16m.")]
        [SerializeField, Min(1f)] private float beamLength = 16.0f;

        [Tooltip("Bề rộng tia dung nham (m). Chuẩn GDD là 1.2m.")]
        [SerializeField, Min(0.2f)] private float beamWidth = 1.2f;

        [Tooltip("Tỷ lệ sát thương theo ATK của Boss (1.2 = 120%).")]
        [SerializeField, Min(0f)] private float damageRatio = 1.2f;

        [Tooltip("Thời gian tồn tại của tia dung nham (giây).")]
        [SerializeField, Min(0.1f)] private float lifetime = 1.2f;

        public event Action<PhunDungNhamHitbox, Component> OnTargetHit;

        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private float m_Age;
        private bool m_Initialized;

        public float BeamLength => beamLength;
        public float BeamWidth => beamWidth;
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
        }
#endif

        public void UpdateCollider()
        {
            var box = GetComponent<BoxCollider2D>();
            if (box != null)
            {
                box.isTrigger = true;
                box.size = new Vector2(beamLength, beamWidth);
                box.offset = new Vector2(beamLength * 0.5f, 0f);
            }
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
