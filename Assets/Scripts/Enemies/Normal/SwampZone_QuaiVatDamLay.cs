using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Vùng đầm lầy do Quái Vật Đầm Lầy tạo ra.
    /// - Quản lý mục tiêu và va chạm 100% thông qua ColliderOwnerRef + EnemyTargetUtility.
    /// - KHÔNG tự gây sát thương và KHÔNG tự áp/gỡ hiệu ứng làm chậm.
    /// - Chỉ phát ra các event thuần túy để EnemyBrain xử lý sát thương và hiệu ứng:
    ///   + OnTargetEntered / OnTargetExited: mục tiêu đi vào / rời khỏi vùng (hoặc khi vùng biến mất).
    ///   + OnAppearTargets: mục tiêu có mặt khi vùng vừa xuất hiện.
    ///   + OnExplodeTargets & OnTargetsDetected: mục tiêu có mặt khi vùng phát nổ.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    [RequireComponent(typeof(ColliderOwnerRef))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class SwampZone_QuaiVatDamLay : MonoBehaviour
    {
        [Header("Swamp Zone Settings")]
        [Tooltip("Thời gian tồn tại của vùng trước khi phát nổ và biến mất (giây).")]
        [SerializeField, Min(0.5f)] private float swampDuration = 3.0f;

        [Tooltip("Tỷ lệ giảm tốc độ di chuyển (tham số cấu hình đọc bởi Brain, 0.4 = giảm 40%).")]
        [SerializeField, Range(0.1f, 0.9f)] private float slowPercent = 0.4f;

        [Tooltip("Thời gian chờ ngắn để physics nạp trigger collider khi vừa kích hoạt (giây).")]
        [SerializeField, Min(0f)] private float hitCheckDelay = 0.05f;

        [Header("Layers")]
        [SerializeField] private LayerMask tankLayer;

        [Header("Visual")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color activeColor = new Color(0.35f, 0.45f, 0.2f, 0.45f);
        [SerializeField] private Color warningColor = new Color(0.55f, 0.25f, 0.1f, 0.65f);

        /// <summary>Kích hoạt khi vùng phát nổ trả về danh sách mục tiêu để Brain gây sát thương.</summary>
        public event Action<SwampZone_QuaiVatDamLay, HashSet<Component>> OnTargetsDetected;

        /// <summary>Kích hoạt riêng khi vừa xuất hiện (sau hitCheckDelay).</summary>
        public event Action<SwampZone_QuaiVatDamLay, HashSet<Component>> OnAppearTargets;

        /// <summary>Kích hoạt riêng khi hết thời gian và phát nổ (trước khi Despawn).</summary>
        public event Action<SwampZone_QuaiVatDamLay, HashSet<Component>> OnExplodeTargets;

        /// <summary>Kích hoạt khi một mục tiêu đi vào vùng đầm lầy để Brain áp hiệu ứng làm chậm.</summary>
        public event Action<SwampZone_QuaiVatDamLay, Component> OnTargetEntered;

        /// <summary>Kích hoạt khi một mục tiêu rời vùng (hoặc vùng biến mất / mục tiêu chết) để Brain gỡ hiệu ứng làm chậm.</summary>
        public event Action<SwampZone_QuaiVatDamLay, Component> OnTargetExited;

        private Collider2D m_Collider;
        private ColliderOwnerRef m_OwnerRef;
        private Rigidbody2D m_Rigidbody;
        private float m_ElapsedTime;
        private bool m_IsActive;
        private Coroutine m_AppearCoroutine;
        private Action<SwampZone_QuaiVatDamLay> m_OnDespawn;

        private readonly HashSet<Component> m_TargetsInside = new HashSet<Component>();

        public float SwampDuration { get => swampDuration; set => swampDuration = value; }
        public float SlowPercent { get => slowPercent; set => slowPercent = value; }
        public float RemainingTime => Mathf.Max(0f, swampDuration - m_ElapsedTime);
        public bool IsActive => m_IsActive;

        private void Awake()
        {
            m_Collider = GetComponent<Collider2D>();
            m_OwnerRef = GetComponent<ColliderOwnerRef>();
            m_Rigidbody = GetComponent<Rigidbody2D>();

            if (m_Rigidbody == null)
            {
                m_Rigidbody = gameObject.AddComponent<Rigidbody2D>();
            }
            m_Rigidbody.bodyType = RigidbodyType2D.Kinematic;
            m_Rigidbody.simulated = true;
            m_Rigidbody.useFullKinematicContacts = true;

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

        private void OnEnable()
        {
            if (m_OwnerRef != null)
            {
                m_OwnerRef.TriggerEnter += HandleTriggerEntered;
                m_OwnerRef.TriggerStay += HandleTriggerStay;
                m_OwnerRef.TriggerExit += HandleTriggerExited;
            }
        }

        private void OnDisable()
        {
            if (m_OwnerRef != null)
            {
                m_OwnerRef.TriggerEnter -= HandleTriggerEntered;
                m_OwnerRef.TriggerStay -= HandleTriggerStay;
                m_OwnerRef.TriggerExit -= HandleTriggerExited;
            }
            ClearTrackedTargets();
        }

        public void SpawnAt(Vector2 position, Action<SwampZone_QuaiVatDamLay> onDespawn = null)
        {
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            m_OnDespawn = onDespawn;
            m_ElapsedTime = 0f;
            m_IsActive = true;
            m_TargetsInside.Clear();

            if (spriteRenderer != null)
            {
                spriteRenderer.color = activeColor;
            }

            gameObject.SetActive(true);

            if (m_AppearCoroutine != null)
            {
                StopCoroutine(m_AppearCoroutine);
            }
            m_AppearCoroutine = StartCoroutine(AppearDamageRoutine());
        }

        private IEnumerator AppearDamageRoutine()
        {
            if (hitCheckDelay > 0f)
            {
                yield return new WaitForSeconds(hitCheckDelay);
            }
            else
            {
                yield return new WaitForFixedUpdate();
            }

            if (!m_IsActive) yield break;

            HashSet<Component> targets = GetCurrentTargets();
            foreach (Component target in targets)
            {
                if (m_TargetsInside.Add(target))
                {
                    OnTargetEntered?.Invoke(this, target);
                }
            }
            OnAppearTargets?.Invoke(this, targets);

            m_AppearCoroutine = null;
        }

        private void Update()
        {
            if (!m_IsActive) return;

            m_ElapsedTime += Time.deltaTime;

            float timeLeft = swampDuration - m_ElapsedTime;
            if (spriteRenderer != null && timeLeft <= 0.8f)
            {
                float t = Mathf.PingPong(m_ElapsedTime * 6f, 1f);
                spriteRenderer.color = Color.Lerp(activeColor, warningColor, t);
            }

            ValidateTargetsInside();

            if (m_ElapsedTime >= swampDuration)
            {
                ExplodeAndDespawn();
            }
        }

        public HashSet<Component> GetCurrentTargets()
        {
            var targets = new HashSet<Component>();
            CollectTargetsInZone(targets);
            return targets;
        }

        public void CollectTargetsInZone(HashSet<Component> results)
        {
            if (results == null || m_OwnerRef == null) return;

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

        private void ExplodeAndDespawn()
        {
            HashSet<Component> targets = GetCurrentTargets();
            OnExplodeTargets?.Invoke(this, targets);
            OnTargetsDetected?.Invoke(this, targets);

            Despawn();
        }

        private void HandleTriggerEntered(Collider2D other)
        {
            TryNotifyEnter(other);
        }

        private void HandleTriggerStay(Collider2D other)
        {
            TryNotifyEnter(other);
        }

        private void TryNotifyEnter(Collider2D other)
        {
            if (!m_IsActive || other == null) return;

            if (tankLayer.value != 0 && (tankLayer.value & (1 << other.gameObject.layer)) == 0)
            {
                return;
            }

            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out bool isAlive) && isAlive)
            {
                if (m_TargetsInside.Add(target))
                {
                    OnTargetEntered?.Invoke(this, target);
                }
            }
        }

        private void HandleTriggerExited(Collider2D other)
        {
            if (other == null) return;

            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out _) && m_TargetsInside.Contains(target))
            {
                if (!IsTargetStillInZone(target))
                {
                    m_TargetsInside.Remove(target);
                    OnTargetExited?.Invoke(this, target);
                }
            }
        }

        private bool IsTargetStillInZone(Component target)
        {
            if (target == null || !EnemyTargetUtility.IsTargetAlive(target) || m_OwnerRef == null) return false;

            foreach (Collider2D col in m_OwnerRef.GetTriggerColliders())
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                if (EnemyTargetUtility.TryResolveTargetComponent(col, out Component resolved, out bool isAlive)
                    && isAlive && resolved == target)
                {
                    return true;
                }
            }

            return false;
        }

        private void ValidateTargetsInside()
        {
            if (m_TargetsInside.Count == 0) return;

            List<Component> toRemove = null;
            foreach (Component target in m_TargetsInside)
            {
                if (target == null || !EnemyTargetUtility.IsTargetAlive(target) || !IsTargetStillInZone(target))
                {
                    toRemove ??= new List<Component>();
                    toRemove.Add(target);
                }
            }

            if (toRemove != null)
            {
                for (int i = 0; i < toRemove.Count; i++)
                {
                    Component t = toRemove[i];
                    m_TargetsInside.Remove(t);
                    OnTargetExited?.Invoke(this, t);
                }
            }
        }

        private void ClearTrackedTargets()
        {
            if (m_TargetsInside.Count == 0) return;

            var snapshot = new List<Component>(m_TargetsInside);
            m_TargetsInside.Clear();
            for (int i = 0; i < snapshot.Count; i++)
            {
                OnTargetExited?.Invoke(this, snapshot[i]);
            }
        }

        public void Despawn()
        {
            if (!m_IsActive) return;

            m_IsActive = false;

            if (m_AppearCoroutine != null)
            {
                StopCoroutine(m_AppearCoroutine);
                m_AppearCoroutine = null;
            }

            ClearTrackedTargets();
            gameObject.SetActive(false);

            Action<SwampZone_QuaiVatDamLay> callback = m_OnDespawn;
            m_OnDespawn = null;
            callback?.Invoke(this);
        }

        private void OnValidate()
        {
            swampDuration = Mathf.Max(0.5f, swampDuration);
            slowPercent = Mathf.Clamp(slowPercent, 0.1f, 0.9f);
        }
    }
}
