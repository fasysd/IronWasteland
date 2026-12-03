using System;
using System.Collections;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Đối tượng kỹ năng điều khiển pha lao của Xén Nước.
    /// Chỉ xử lý di chuyển lao thẳng và phát hiện va chạm mục tiêu / địa hình qua ColliderOwnerRef + EnemyTargetUtility.
    /// KHÔNG tự gây sát thương, KHÔNG tự áp hiệu ứng Knockback.
    /// </summary>
    [DisallowMultipleComponent]
    public class Skill_Charge_XenNuoc : MonoBehaviour
    {
        public event Action<Skill_Charge_XenNuoc, Component, Vector2> OnTargetHit;
        public event Action<Skill_Charge_XenNuoc, Vector2> OnTerrainHit;
        public event Action<Skill_Charge_XenNuoc, bool, Vector2> OnChargeEnded;

        private ColliderOwnerRef m_ColliderRef;
        private Rigidbody2D m_Rigidbody;
        private LayerMask m_TerrainLayer;
        private Coroutine m_ChargeCoroutine;
        private Component m_HitTarget;
        private bool m_HitTerrain;
        private bool m_IsCharging;

        public bool IsCharging => m_IsCharging;

        public void Configure(ColliderOwnerRef colliderRef, Rigidbody2D body, LayerMask terrainLayer)
        {
            UnregisterColliderEvents();
            m_ColliderRef = colliderRef;
            m_Rigidbody = body;
            m_TerrainLayer = terrainLayer;

            if (isActiveAndEnabled)
            {
                RegisterColliderEvents();
            }
        }

        private void OnEnable()
        {
            RegisterColliderEvents();
        }

        private void OnDisable()
        {
            UnregisterColliderEvents();
            CancelCharge();
        }

        public void StartCharge(
            Vector2 targetPosition,
            float chargeSpeed,
            float maxChargeDistance,
            float chargeWindup,
            Func<bool> isMovementLocked)
        {
            if (m_IsCharging) return;

            if (m_ChargeCoroutine != null)
            {
                StopCoroutine(m_ChargeCoroutine);
            }

            m_ChargeCoroutine = StartCoroutine(ChargeRoutine(
                targetPosition,
                chargeSpeed,
                maxChargeDistance,
                chargeWindup,
                isMovementLocked));
        }

        public void CancelCharge()
        {
            if (m_ChargeCoroutine != null)
            {
                StopCoroutine(m_ChargeCoroutine);
                m_ChargeCoroutine = null;
            }

            m_IsCharging = false;
            m_HitTarget = null;
            m_HitTerrain = false;
        }

        public bool IsTouchingTerrain()
        {
            if (m_ColliderRef == null) return false;

            foreach (Collider2D col in m_ColliderRef.GetTriggerColliders())
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                if (m_TerrainLayer.value != 0 && (m_TerrainLayer.value & (1 << col.gameObject.layer)) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private void RegisterColliderEvents()
        {
            if (m_ColliderRef == null) return;
            m_ColliderRef.TriggerEnter += HandleTriggerEnter;
            m_ColliderRef.CollisionEnter += HandleCollisionEnter;
        }

        private void UnregisterColliderEvents()
        {
            if (m_ColliderRef == null) return;
            m_ColliderRef.TriggerEnter -= HandleTriggerEnter;
            m_ColliderRef.CollisionEnter -= HandleCollisionEnter;
        }

        private void HandleTriggerEnter(Collider2D other)
        {
            if (!m_IsCharging || other == null) return;
            ProcessHitCollider(other);
        }

        private void HandleCollisionEnter(Collision2D collision)
        {
            if (!m_IsCharging || collision == null || collision.collider == null) return;
            ProcessHitCollider(collision.collider);
        }

        private void ProcessHitCollider(Collider2D col)
        {
            if (!m_IsCharging || col == null) return;

            if (m_HitTarget == null)
            {
                if (EnemyTargetUtility.TryResolveTargetComponent(col, out Component target, out bool isAlive) && isAlive)
                {
                    m_HitTarget = target;
                    return;
                }
            }

            if (!m_HitTerrain)
            {
                if (m_TerrainLayer.value != 0 && (m_TerrainLayer.value & (1 << col.gameObject.layer)) != 0)
                {
                    m_HitTerrain = true;
                }
            }
        }

        private void CheckRealtimeColliders()
        {
            if (m_ColliderRef == null) return;

            foreach (Collider2D col in m_ColliderRef.GetTriggerColliders())
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                ProcessHitCollider(col);
                if (m_HitTarget != null || m_HitTerrain) return;
            }

            foreach (Collider2D col in m_ColliderRef.GetCollisionColliders())
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                ProcessHitCollider(col);
                if (m_HitTarget != null || m_HitTerrain) return;
            }
        }

        private IEnumerator ChargeRoutine(
            Vector2 targetPosition,
            float chargeSpeed,
            float maxChargeDistance,
            float chargeWindup,
            Func<bool> isMovementLocked)
        {
            m_IsCharging = true;
            m_HitTarget = null;
            m_HitTerrain = false;

            Vector2 startPos = transform.position;
            Vector2 chargeDirection = (targetPosition - startPos).normalized;
            if (chargeDirection.sqrMagnitude < 0.001f)
            {
                chargeDirection = transform.up;
            }

            if (chargeWindup > 0f)
            {
                yield return new WaitForSeconds(chargeWindup);
            }

            Vector2 endPoint = startPos + chargeDirection * maxChargeDistance;
            float maxDuration = (maxChargeDistance / Mathf.Max(0.1f, chargeSpeed)) * 1.5f;
            float elapsed = 0f;
            bool hitObstacle = false;

            while (elapsed < maxDuration && m_IsCharging)
            {
                if (isMovementLocked != null && isMovementLocked())
                {
                    if (m_Rigidbody != null) m_Rigidbody.linearVelocity = Vector2.zero;
                    break;
                }

                elapsed += Time.deltaTime;
                Vector2 currentPos = transform.position;
                Vector2 nextPos = Vector2.MoveTowards(currentPos, endPoint, chargeSpeed * Time.deltaTime);

                if (m_Rigidbody != null)
                {
                    m_Rigidbody.MovePosition(nextPos);
                }
                transform.position = nextPos;

                CheckRealtimeColliders();

                if (EnemyTargetUtility.IsTargetAlive(m_HitTarget))
                {
                    hitObstacle = true;
                    Component hit = m_HitTarget;
                    OnTargetHit?.Invoke(this, hit, chargeDirection);
                    break;
                }

                if (m_HitTerrain)
                {
                    hitObstacle = true;
                    OnTerrainHit?.Invoke(this, chargeDirection);
                    break;
                }

                if (Vector2.Distance(nextPos, endPoint) <= 0.15f)
                {
                    break;
                }

                yield return null;
            }

            m_IsCharging = false;
            m_HitTarget = null;
            m_HitTerrain = false;
            m_ChargeCoroutine = null;

            OnChargeEnded?.Invoke(this, hitObstacle, chargeDirection);
        }
    }
}
