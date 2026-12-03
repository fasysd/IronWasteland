using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper.Hitboxes
{
    /// <summary>
    /// Hitbox kỹ năng Loạn Chuyển & Nổ Độc (LoanChuyen):
    /// - CircleCollider2D bán kính 3m, isTrigger = true.
    /// - Phát hiện mục tiêu qua EnemyTargetUtility và bắn event OnTargetHit về Brain.
    /// - KHÔNG tự gây sát thương hay gây Choáng.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CircleCollider2D))]
    public class LoanChuyenBurstHitbox : MonoBehaviour
    {
        [Header("Visual Components")]
        [SerializeField] private SpriteRenderer shockwaveSprite;
        [SerializeField] private ParticleSystem poisonParticles;

        [Header("Hitbox Specs")]
        [Tooltip("Bán kính vùng nổ độc (m). Chuẩn GDD là 3m.")]
        [SerializeField, Min(0.5f)] private float radius = 3.0f;

        [Tooltip("Tỷ lệ sát thương theo ATK của Boss (1.0 = 100%).")]
        [SerializeField, Min(0f)] private float damageRatio = 1.0f;

        [Tooltip("Thời gian làm choáng (giây). Chuẩn GDD là 2.0s.")]
        [SerializeField, Min(0.1f)] private float stunDuration = 2.0f;

        [Tooltip("Thời gian tồn tại của hitbox (giây).")]
        [SerializeField, Min(0.05f)] private float lifetime = 0.5f;

        public event Action<LoanChuyenBurstHitbox, Component> OnTargetHit;

        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private float m_Age;
        private bool m_Initialized;

        public float Radius => radius;
        public float DamageRatio => damageRatio;
        public float StunDuration => stunDuration;
        public bool IsInitialized => m_Initialized;
        public IReadOnlyCollection<Component> DetectedTargets => m_DetectedTargets;

        private void Awake()
        {
            UpdateCollider();
            UpdateVFXScale();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            UpdateCollider();
            UpdateVFXScale();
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

        public void UpdateVFXScale()
        {
            if (shockwaveSprite == null)
            {
                shockwaveSprite = GetComponentInChildren<SpriteRenderer>();
            }
            if (shockwaveSprite != null && shockwaveSprite.sprite != null)
            {
                Vector2 spriteBounds = shockwaveSprite.sprite.bounds.size;
                float targetDiameter = radius * 2f;
                float sx = spriteBounds.x > 0.01f ? (targetDiameter / spriteBounds.x) : targetDiameter;
                float sy = spriteBounds.y > 0.01f ? (targetDiameter / spriteBounds.y) : targetDiameter;
                shockwaveSprite.transform.localScale = new Vector3(sx, sy, 1f);
            }

            if (poisonParticles == null)
            {
                poisonParticles = GetComponentInChildren<ParticleSystem>();
            }
            if (poisonParticles != null)
            {
                var shape = poisonParticles.shape;
                shape.radius = radius;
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
            UpdateVFXScale();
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
