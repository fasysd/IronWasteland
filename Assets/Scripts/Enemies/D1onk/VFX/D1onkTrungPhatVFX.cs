using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.D1onk.VFX
{
    /// <summary>
    /// Kỹ năng Trừng Phạt (TrungPhat): Sấm sét trừng phạt giáng từ trên trời xuống điểm chỉ định.
    /// - Pha 1: Cảnh báo. Pha 2: Sét giáng & quét mục tiêu trong bán kính blastRadius qua EnemyTargetUtility.
    /// - KHÔNG tự gây sát thương: chỉ bắn event OnImpactTargetsDetected về Brain/Heart.
    /// </summary>
    [DisallowMultipleComponent]
    public class D1onkTrungPhatVFX : MonoBehaviour
    {
        [Header("Timing Settings")]
        [Tooltip("Thời gian hiện cảnh báo trước khi sét giáng (giây).")]
        [SerializeField, Min(0.1f)] private float warningDuration = 0.6f;

        [Tooltip("Thời gian cột sét lưu lại và phát sáng (giây).")]
        [SerializeField, Min(0.1f)] private float strikeDuration = 0.5f;

        [Tooltip("Bán kính ảnh hưởng của sét đánh (m).")]
        [SerializeField, Min(0.5f)] private float blastRadius = 2.5f;

        [Header("Components")]
        [SerializeField] private SpriteRenderer warningReticle;
        [SerializeField] private LineRenderer lightningBoltLine;
        [SerializeField] private ParticleSystem groundImpactSparks;
        [SerializeField] private SpriteRenderer lightningBoltSprite;

        /// <summary>Kích hoạt đúng thời điểm sét giáng xuống mặt đất với danh sách mục tiêu trong bán kính nổ.</summary>
        public event Action<D1onkTrungPhatVFX, HashSet<Component>> OnImpactTargetsDetected;

        private float m_Timer = 0f;
        private bool m_HasStruck = false;
        private bool m_IsFinished = false;
        private float m_Damage = 0f;
        private EnemyBrain m_Owner = null;
        private Action m_OnComplete = null;
        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();

        public float BlastRadius => blastRadius;
        public float Damage => m_Damage;
        public bool HasStruck => m_HasStruck;
        public bool IsFinished => m_IsFinished;

        public void Initialize(Vector3 targetPosition, float damage = 50f, EnemyBrain owner = null, Action onComplete = null)
        {
            transform.position = targetPosition;
            m_Damage = damage;
            m_Owner = owner;
            m_OnComplete = onComplete;
            m_Timer = 0f;
            m_HasStruck = false;
            m_IsFinished = false;
            m_DetectedTargets.Clear();

            if (warningReticle != null)
            {
                warningReticle.gameObject.SetActive(true);
                warningReticle.transform.localScale = Vector3.one * (blastRadius * 0.8f);
            }

            if (lightningBoltLine != null) lightningBoltLine.enabled = false;
            if (lightningBoltSprite != null) lightningBoltSprite.gameObject.SetActive(false);
        }

        private void Update()
        {
            ManualTick(Time.deltaTime);
        }

        public void ManualTick(float dt)
        {
            if (m_IsFinished) return;

            m_Timer += dt;

            if (!m_HasStruck)
            {
                if (warningReticle != null)
                {
                    float alpha = Mathf.PingPong(m_Timer * 8f, 0.6f) + 0.3f;
                    Color c = warningReticle.color;
                    c.a = alpha;
                    warningReticle.color = c;
                }

                if (m_Timer >= warningDuration)
                {
                    ExecuteStrike();
                }
            }

            if (m_HasStruck)
            {
                float strikeElapsed = m_Timer - warningDuration;
                float progress = Mathf.Clamp01(strikeElapsed / strikeDuration);

                if (lightningBoltSprite != null)
                {
                    Color c = lightningBoltSprite.color;
                    c.a = 1f - progress;
                    lightningBoltSprite.color = c;
                }

                if (progress >= 1f)
                {
                    m_IsFinished = true;
                    m_OnComplete?.Invoke();
                    if (Application.isPlaying)
                        Destroy(gameObject);
                    else
                        DestroyImmediate(gameObject);
                }
            }
        }

        private void ExecuteStrike()
        {
            m_HasStruck = true;

            if (warningReticle != null)
                warningReticle.gameObject.SetActive(false);

            if (lightningBoltSprite != null)
            {
                lightningBoltSprite.gameObject.SetActive(true);
                Color c = lightningBoltSprite.color;
                c.a = 1f;
                lightningBoltSprite.color = c;
            }

            if (lightningBoltLine != null)
            {
                lightningBoltLine.enabled = true;
                lightningBoltLine.positionCount = 6;
                Vector3 start = transform.position + new Vector3(0f, 15f, 0f);
                Vector3 end = transform.position;
                for (int i = 0; i < 6; i++)
                {
                    float t = i / 5f;
                    Vector3 pt = Vector3.Lerp(start, end, t);
                    if (i > 0 && i < 5)
                    {
                        pt.x += UnityEngine.Random.Range(-0.4f, 0.4f);
                    }
                    lightningBoltLine.SetPosition(i, pt);
                }
            }

            if (groundImpactSparks != null)
            {
                groundImpactSparks.Play();
            }

            DetectTargetsInRadius();
        }

        private void DetectTargetsInRadius()
        {
            m_DetectedTargets.Clear();

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, blastRadius);
            foreach (var hit in hits)
            {
                if (hit == null || hit.GetComponentInParent<EnemyBrain>() != null) continue;

                if (EnemyTargetUtility.TryResolveTargetComponent(hit, out Component target, out bool isAlive) && isAlive)
                {
                    m_DetectedTargets.Add(target);
                }
            }

            OnImpactTargetsDetected?.Invoke(this, m_DetectedTargets);
        }
    }
}
