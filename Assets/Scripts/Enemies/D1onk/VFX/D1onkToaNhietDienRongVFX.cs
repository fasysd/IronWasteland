using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.D1onk.VFX
{
    /// <summary>
    /// Kỹ năng Tỏa Nhiệt Diện Rộng (ToaNhietDienRong):
    /// - Mở rộng vòng sóng nhiệt từ tâm và phát hiện các mục tiêu mới chạm sóng qua EnemyTargetUtility.
    /// - KHÔNG tự gây sát thương và KHÔNG tự gọi rb.AddForce: chỉ bắn event OnPulseTargetsDetected về Brain/Heart.
    /// </summary>
    [DisallowMultipleComponent]
    public class D1onkToaNhietDienRongVFX : MonoBehaviour
    {
        [Header("Expansion Settings")]
        [Tooltip("Bán kính tối đa của vòng nhiệt (m).")]
        [SerializeField, Min(3f)] private float maxRadius = 9f;

        [Tooltip("Thời gian mở rộng sóng nhiệt từ 0 đến maxRadius (giây).")]
        [SerializeField, Min(0.2f)] private float expansionDuration = 1.0f;

        [Tooltip("Lực / khoảng cách đẩy lùi tham chiếu cho Brain khi sóng chạm Tank.")]
        [SerializeField, Min(0f)] private float knockbackForce = 6f;

        [Header("Components")]
        [SerializeField] private SpriteRenderer heatRingSprite;
        [SerializeField] private ParticleSystem emberParticles;

        /// <summary>Kích hoạt khi sóng nhiệt chạm một đợt mục tiêu mới (mỗi mục tiêu tối đa 1 lần trong 1 lần tung chiêu).</summary>
        public event Action<D1onkToaNhietDienRongVFX, HashSet<Component>> OnPulseTargetsDetected;

        private float m_Timer = 0f;
        private float m_CurrentRadius = 0f;
        private bool m_IsActive = false;
        private float m_Damage = 40f;
        private EnemyBrain m_Owner = null;
        private Action m_OnComplete = null;
        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();
        private readonly HashSet<Component> m_NewlyDetectedBatch = new HashSet<Component>();

        public float CurrentRadius => m_CurrentRadius;
        public float MaxRadius => maxRadius;
        public float KnockbackForce => knockbackForce;
        public float Damage => m_Damage;
        public bool IsActive => m_IsActive;

        public void Initialize(float damage = 40f, EnemyBrain owner = null, Action onComplete = null)
        {
            m_Damage = damage;
            m_Owner = owner;
            m_OnComplete = onComplete;
            m_Timer = 0f;
            m_CurrentRadius = 0.5f;
            m_IsActive = true;
            m_DetectedTargets.Clear();

            if (heatRingSprite != null)
            {
                heatRingSprite.transform.localScale = Vector3.one * (m_CurrentRadius * 2f);
                Color c = heatRingSprite.color;
                c.a = 1f;
                heatRingSprite.color = c;
            }

            if (emberParticles != null)
            {
                emberParticles.Play();
            }
        }

        private void Update()
        {
            ManualTick(Time.deltaTime);
        }

        public void ManualTick(float dt)
        {
            if (!m_IsActive) return;

            m_Timer += dt;
            float progress = Mathf.Clamp01(m_Timer / expansionDuration);

            m_CurrentRadius = Mathf.Lerp(0.5f, maxRadius, Mathf.Sqrt(progress));

            if (heatRingSprite != null)
            {
                heatRingSprite.transform.localScale = Vector3.one * (m_CurrentRadius * 2f);
                Color c = heatRingSprite.color;
                c.a = Mathf.Lerp(1f, 0f, progress * progress);
                heatRingSprite.color = c;
            }

            DetectNewlyReachedTargets(m_CurrentRadius);

            if (progress >= 1f)
            {
                m_IsActive = false;
                m_OnComplete?.Invoke();

                if (Application.isPlaying)
                    Destroy(gameObject, 0.4f);
                else
                    DestroyImmediate(gameObject);
            }
        }

        private void DetectNewlyReachedTargets(float radius)
        {
            m_NewlyDetectedBatch.Clear();

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
            foreach (var h in hits)
            {
                if (h == null || h.GetComponentInParent<EnemyBrain>() != null) continue;

                if (EnemyTargetUtility.TryResolveTargetComponent(h, out Component target, out bool isAlive) && isAlive)
                {
                    if (m_DetectedTargets.Add(target))
                    {
                        m_NewlyDetectedBatch.Add(target);
                    }
                }
            }

            if (m_NewlyDetectedBatch.Count > 0)
            {
                OnPulseTargetsDetected?.Invoke(this, m_NewlyDetectedBatch);
            }
        }
    }
}
