using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper.Hitboxes
{
    /// <summary>
    /// Vệt lửa dung nham trên đường lướt Hỏa Tốc (HoaTocFireTrailZone):
    /// - BoxCollider2D kéo dài trên quãng đường lướt, isTrigger = true.
    /// - Tồn tại 10s, mỗi 0.5s quét mục tiêu qua EnemyTargetUtility và bắn event OnTickTargetsDetected.
    /// - KHÔNG tự gây sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public class HoaTocFireTrailZone : MonoBehaviour
    {
        [Header("Visual Components")]
        [SerializeField] private SpriteRenderer trailSprite;
        [SerializeField] private ParticleSystem groundFlamesParticles;

        [Header("Trail Specs")]
        [Tooltip("Bề rộng vệt lửa (m).")]
        [SerializeField, Min(0.5f)] private float trailWidth = 2.0f;

        [Tooltip("Tỷ lệ sát thương mỗi tick theo ATK của Boss (0.2 = 20%).")]
        [SerializeField, Min(0f)] private float damagePerTickRatio = 0.2f;

        [Tooltip("Chu kỳ quét (giây). Chuẩn GDD là 0.5s.")]
        [SerializeField, Min(0.1f)] private float tickInterval = 0.5f;

        [Tooltip("Thời gian tồn tại của vệt lửa (giây). Chuẩn GDD là 10.0s.")]
        [SerializeField, Min(1f)] private float duration = 10.0f;

        public event Action<HoaTocFireTrailZone, HashSet<Component>> OnTickTargetsDetected;

        private readonly List<Component> m_InsideTargets = new List<Component>();
        private readonly HashSet<Component> m_TickBatch = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private float m_Age;
        private float m_NextTickTime;
        private bool m_Initialized;
        private BoxCollider2D m_BoxCollider;

        public float TrailWidth => trailWidth;
        public float DamagePerTickRatio => damagePerTickRatio;
        public float Duration => duration;
        public bool IsInitialized => m_Initialized;

        private void Awake()
        {
            m_BoxCollider = GetComponent<BoxCollider2D>();
            if (m_BoxCollider != null)
            {
                m_BoxCollider.isTrigger = true;
                UpdateDimensions(m_BoxCollider.size.x, trailWidth);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (m_BoxCollider == null) m_BoxCollider = GetComponent<BoxCollider2D>();
            float len = m_BoxCollider != null ? m_BoxCollider.size.x : 4f;
            UpdateDimensions(len, trailWidth);
        }
#endif

        public void SetupTrail(Vector2 startPoint, Vector2 endPoint, EnemyBrain owner, float bossAttack)
        {
            m_Owner = owner;
            m_BossAttack = bossAttack;
            m_InsideTargets.Clear();
            m_Initialized = true;
            m_Age = 0f;
            m_NextTickTime = 0f;

            Vector2 diff = endPoint - startPoint;
            float length = diff.magnitude;
            Vector2 mid = (startPoint + endPoint) * 0.5f;

            transform.position = mid;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            UpdateDimensions(length, trailWidth);
        }

        public void UpdateDimensions(float length, float width)
        {
            float actualLength = Mathf.Max(0.5f, length);
            if (m_BoxCollider == null) m_BoxCollider = GetComponent<BoxCollider2D>();
            if (m_BoxCollider != null)
            {
                m_BoxCollider.size = new Vector2(actualLength, width);
                m_BoxCollider.offset = Vector2.zero;
            }

            if (trailSprite != null && trailSprite.sprite != null)
            {
                Vector2 spriteBounds = trailSprite.sprite.bounds.size;
                float sx = spriteBounds.x > 0.01f ? (actualLength / spriteBounds.x) : actualLength;
                float sy = spriteBounds.y > 0.01f ? (width / spriteBounds.y) : width;
                trailSprite.transform.localScale = new Vector3(sx, sy, 1f);
            }

            if (groundFlamesParticles != null)
            {
                var shape = groundFlamesParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(actualLength, width, 0.1f);
                var emission = groundFlamesParticles.emission;
                emission.rateOverTime = Mathf.Max(10f, actualLength * 5f);
            }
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
