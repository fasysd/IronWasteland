using System;
using System.Collections;
using System.Collections.Generic;
using IronWasteland.Net;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Đối tượng kỹ năng lan truyền sấm sét (Chain Lightning) của Tinh Linh Sấm Sét Nhỏ.
    /// - Chứa toàn bộ hành vi BFS lan truyền tia sét và quét mục tiêu lân cận qua ColliderOwnerRef + EnemyTargetUtility.
    /// - KHÔNG tự gây sát thương hay áp hiệu ứng.
    /// - Phát ra event OnTargetStruck (cho mỗi mục tiêu trúng sét) và OnChainFinished về Brain.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CircleCollider2D))]
    [RequireComponent(typeof(ColliderOwnerRef))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class LightningChainScanner_TinhLinhSamSetNho : MonoBehaviour
    {
        [Header("Scanner Settings")]
        [Tooltip("Layer nhận diện Xe Tăng.")]
        [SerializeField] private LayerMask tankLayer;

        /// <summary>Bắn mỗi khi tia sét đánh trúng một mục tiêu: (scanner, vị trí xuất phát tia sét, mục tiêu, thứ tự bước nhảy).</summary>
        public event Action<LightningChainScanner_TinhLinhSamSetNho, Vector2, Component, int> OnTargetStruck;

        /// <summary>Bắn khi hoàn tất chuỗi lan truyền sét: (scanner, tổng số mục tiêu bị đánh trúng).</summary>
        public event Action<LightningChainScanner_TinhLinhSamSetNho, int> OnChainFinished;

        private CircleCollider2D m_Collider;
        private ColliderOwnerRef m_OwnerRef;
        private Rigidbody2D m_Rigidbody;
        private readonly List<Collider2D> m_OverlapBuffer = new List<Collider2D>(16);
        private ContactFilter2D m_ContactFilter;
        private Coroutine m_ChainCoroutine;
        private bool m_IsCasting;

        public CircleCollider2D Collider => m_Collider;
        public ColliderOwnerRef OwnerRef => m_OwnerRef;
        public bool IsCasting => m_IsCasting;

        private void Awake()
        {
            m_Collider = GetComponent<CircleCollider2D>();
            m_OwnerRef = GetComponent<ColliderOwnerRef>();
            m_Rigidbody = GetComponent<Rigidbody2D>();

            if (m_Rigidbody == null)
            {
                m_Rigidbody = gameObject.AddComponent<Rigidbody2D>();
            }
            m_Rigidbody.bodyType = RigidbodyType2D.Kinematic;
            m_Rigidbody.simulated = true;
            m_Rigidbody.useFullKinematicContacts = true;

            if (m_Collider != null)
            {
                m_Collider.isTrigger = true;
                m_Collider.radius = 0.5f;
            }

            if (tankLayer.value == 0)
            {
                tankLayer = LayerMask.GetMask("Tank");
            }

            m_ContactFilter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = true,
                layerMask = tankLayer
            };
        }

        public void CastChain(
            Vector2 originPos,
            Component initialTarget,
            float jumpDistance,
            int maxChainTargets,
            float jumpDelay,
            GameObject visualTemplate = null)
        {
            if (m_IsCasting) return;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (m_ChainCoroutine != null)
            {
                StopCoroutine(m_ChainCoroutine);
            }

            m_ChainCoroutine = StartCoroutine(ChainRoutine(
                originPos,
                initialTarget,
                jumpDistance,
                maxChainTargets,
                jumpDelay,
                visualTemplate));
        }

        public void CancelChain()
        {
            if (m_ChainCoroutine != null)
            {
                StopCoroutine(m_ChainCoroutine);
                m_ChainCoroutine = null;
            }

            m_IsCasting = false;
            Deactivate();
            NetVisualSpawn.End(gameObject);
        }

        private IEnumerator ChainRoutine(
            Vector2 originPos,
            Component initialTarget,
            float jumpDistance,
            int maxChainTargets,
            float jumpDelay,
            GameObject visualTemplate)
        {
            m_IsCasting = true;

            if (!EnemyTargetUtility.IsTargetAlive(initialTarget))
            {
                m_IsCasting = false;
                m_ChainCoroutine = null;
                Deactivate();
                OnChainFinished?.Invoke(this, 0);
                yield break;
            }

            var hitTargets = new HashSet<Component>();
            var chainQueue = new Queue<Component>();

            // 1. Mục tiêu đầu tiên
            hitTargets.Add(initialTarget);
            chainQueue.Enqueue(initialTarget);
            OnTargetStruck?.Invoke(this, originPos, initialTarget, 0);

            // 2. Lan truyền BFS sang các mục tiêu lân cận
            int chainedCount = 0;
            bool followedVisual = false;
            var nearbyBuffer = new HashSet<Component>();
            var sortedNeighbors = new List<Component>();

            while (chainQueue.Count > 0 && chainedCount < maxChainTargets)
            {
                Component currentSource = chainQueue.Dequeue();
                if (currentSource == null) continue;

                Vector2 sourcePos = currentSource.transform.position;
                PositionAt(sourcePos, jumpDistance);

                if (!followedVisual && visualTemplate != null)
                {
                    followedVisual = true;
                    NetVisualSpawn.Follow(visualTemplate, gameObject);
                }

                yield return new WaitForFixedUpdate();

                nearbyBuffer.Clear();
                CollectNearbyTargets(nearbyBuffer);

                sortedNeighbors.Clear();
                foreach (Component neighbor in nearbyBuffer)
                {
                    if (EnemyTargetUtility.IsTargetAlive(neighbor) && !hitTargets.Contains(neighbor))
                    {
                        sortedNeighbors.Add(neighbor);
                    }
                }

                sortedNeighbors.Sort((a, b) =>
                {
                    float d1 = Vector2.Distance(sourcePos, a.transform.position);
                    float d2 = Vector2.Distance(sourcePos, b.transform.position);
                    return d1.CompareTo(d2);
                });

                for (int i = 0; i < sortedNeighbors.Count; i++)
                {
                    Component nextTarget = sortedNeighbors[i];
                    if (!EnemyTargetUtility.IsTargetAlive(nextTarget) || hitTargets.Contains(nextTarget))
                    {
                        continue;
                    }

                    hitTargets.Add(nextTarget);
                    chainedCount++;
                    OnTargetStruck?.Invoke(this, sourcePos, nextTarget, chainedCount);

                    chainQueue.Enqueue(nextTarget);
                    if (chainedCount >= maxChainTargets) break;

                    if (jumpDelay > 0f)
                    {
                        yield return new WaitForSeconds(jumpDelay);
                    }
                }
            }

            Deactivate();
            NetVisualSpawn.End(gameObject);

            int totalHits = hitTargets.Count;
            m_IsCasting = false;
            m_ChainCoroutine = null;
            OnChainFinished?.Invoke(this, totalHits);
        }

        public void PositionAt(Vector2 centerPos, float jumpDistance)
        {
            transform.position = new Vector3(centerPos.x, centerPos.y, transform.position.z);
            float scale = Mathf.Max(0.1f, jumpDistance * 2f);
            transform.localScale = new Vector3(scale, scale, 1f);

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            Physics2D.SyncTransforms();
        }

        public void CollectNearbyTargets(HashSet<Component> results)
        {
            if (results == null || m_OwnerRef == null) return;

            foreach (Collider2D col in m_OwnerRef.GetTriggerColliders())
            {
                ProcessCollider(col, results);
            }

            if (m_Collider != null)
            {
                m_OverlapBuffer.Clear();
                int hitCount = m_Collider.Overlap(m_ContactFilter, m_OverlapBuffer);
                for (int i = 0; i < hitCount; i++)
                {
                    ProcessCollider(m_OverlapBuffer[i], results);
                }
            }
        }

        private void ProcessCollider(Collider2D col, HashSet<Component> results)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) return;

            if (tankLayer.value != 0 && (tankLayer.value & (1 << col.gameObject.layer)) == 0)
            {
                return;
            }

            if (EnemyTargetUtility.TryResolveTargetComponent(col, out Component target, out bool isAlive) && isAlive)
            {
                results.Add(target);
            }
        }

        public void Deactivate()
        {
            gameObject.SetActive(false);
        }
    }
}
