using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Vùng sát thương hình tròn do Tinh Linh Nghĩa Địa tạo ra trên mặt đất.
    /// - Hỗ trợ Object Pooling (Despawn trả về Pool thay vì Destroy).
    /// - KHÔNG tự gây sát thương hay áp hiệu ứng.
    /// - Định kỳ theo tickInterval quét mục tiêu qua ColliderOwnerRef + EnemyTargetUtility
    ///   và bắn event OnTargetsDetected về NormalEnemy_TinhLinhNghiaDia.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CircleCollider2D))]
    [RequireComponent(typeof(ColliderOwnerRef))]
    public class DamageZone_TinhLinhNghiaDia : MonoBehaviour
    {
        [Tooltip("Thời gian tồn tại của vùng trước khi biến mất (giây).")]
        [SerializeField, Min(0.5f)] private float lifetime = 5.0f;

        [Tooltip("Chu kỳ quét và bắn event phát hiện mục tiêu (giây).")]
        [SerializeField, Min(0.1f)] private float defaultTickInterval = 1.0f;

        [Header("Layers")]
        [SerializeField] private LayerMask tankLayer;

        [Header("Visual")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color activeColor = new Color(0.2f, 0.8f, 0.5f, 0.35f);
        [SerializeField] private Color fadeOutColor = new Color(0.2f, 0.8f, 0.5f, 0.0f);

        /// <summary>Bắn định kỳ khi phát hiện mục tiêu nằm trong vùng để Brain xử lý sát thương & làm chậm.</summary>
        public event Action<DamageZone_TinhLinhNghiaDia, HashSet<Component>> OnTargetsDetected;

        private CircleCollider2D m_Collider;
        private ColliderOwnerRef m_OwnerRef;
        private float m_ElapsedTime;
        private float m_TickTimer;
        private float m_TickInterval;
        private bool m_IsActive;
        private Action<DamageZone_TinhLinhNghiaDia> m_OnDespawn;
        private readonly HashSet<Component> m_TickBatch = new HashSet<Component>();

        public float Lifetime { get => lifetime; set => lifetime = value; }
        public bool IsActive => m_IsActive;

        private void Awake()
        {
            m_Collider = GetComponent<CircleCollider2D>();
            m_OwnerRef = GetComponent<ColliderOwnerRef>();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (m_Collider != null)
            {
                m_Collider.isTrigger = true;
            }

            if (tankLayer.value == 0)
            {
                tankLayer = LayerMask.GetMask("Tank");
            }
        }

        public void SpawnAt(Vector2 position, Action<DamageZone_TinhLinhNghiaDia> onDespawn = null)
        {
            SpawnAt(position, defaultTickInterval, onDespawn);
        }

        public void SpawnAt(Vector2 position, float tickInterval, Action<DamageZone_TinhLinhNghiaDia> onDespawn = null)
        {
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            m_OnDespawn = onDespawn;
            m_ElapsedTime = 0f;
            m_TickTimer = 0f;
            m_TickInterval = Mathf.Max(0.1f, tickInterval);
            m_IsActive = true;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = activeColor;
            }

            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!m_IsActive) return;

            float dt = Time.deltaTime;
            m_ElapsedTime += dt;
            m_TickTimer += dt;

            if (m_TickTimer >= m_TickInterval)
            {
                m_TickTimer -= m_TickInterval;
                EmitTargetsDetected();
            }

            float timeLeft = lifetime - m_ElapsedTime;
            if (spriteRenderer != null && timeLeft <= 0.8f)
            {
                float t = Mathf.Clamp01(timeLeft / 0.8f);
                spriteRenderer.color = Color.Lerp(fadeOutColor, activeColor, t);
            }

            if (m_ElapsedTime >= lifetime)
            {
                Despawn();
            }
        }

        private void EmitTargetsDetected()
        {
            m_TickBatch.Clear();
            CollectTargetsInZone(m_TickBatch);
            if (m_TickBatch.Count > 0)
            {
                OnTargetsDetected?.Invoke(this, m_TickBatch);
            }
        }

        public void CollectTargetsInZone(HashSet<Component> results)
        {
            if (!m_IsActive || results == null || m_OwnerRef == null) return;

            foreach (Collider2D col in m_OwnerRef.GetTriggerColliders())
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                if (tankLayer.value != 0 && (tankLayer.value & (1 << col.gameObject.layer)) == 0)
                {
                    continue;
                }

                if (EnemyTargetUtility.TryResolveTargetComponent(col, out Component target, out bool isAlive) && isAlive)
                {
                    results.Add(target);
                }
            }
        }

        public void Despawn()
        {
            if (!m_IsActive) return;

            m_IsActive = false;
            gameObject.SetActive(false);

            Action<DamageZone_TinhLinhNghiaDia> callback = m_OnDespawn;
            m_OnDespawn = null;
            callback?.Invoke(this);
        }

        private void OnValidate()
        {
            lifetime = Mathf.Max(0.5f, lifetime);
            defaultTickInterval = Mathf.Max(0.1f, defaultTickInterval);
        }
    }
}
