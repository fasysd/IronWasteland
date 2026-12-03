using System;
using System.Collections;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Đối tượng kỹ năng điều khiển pha lao của Quái Vật Đầm Lầy.
    /// Chỉ xử lý di chuyển lao tới và phát hiện va chạm mục tiêu qua ColliderOwnerRef + EnemyTargetUtility.
    /// KHÔNG tự gây sát thương, KHÔNG tự áp hiệu ứng, KHÔNG tự spawn vùng đầm lầy.
    /// </summary>
    [DisallowMultipleComponent]
    public class Skill_Charge_QuaiVatDamLay : MonoBehaviour
    {
        [Tooltip("Thời gian tối đa cho một pha lao (giây).")]
        [SerializeField, Min(0.2f)] private float maxChargeDuration = 1.2f;

        [Tooltip("Khoảng cách coi như đã chạm đích (m).")]
        [SerializeField, Min(0.05f)] private float arrivalThreshold = 0.25f;

        public event Action<Skill_Charge_QuaiVatDamLay, Component> OnTargetHit;
        public event Action<Skill_Charge_QuaiVatDamLay, Vector2> OnChargeFinished;

        private ColliderOwnerRef m_ColliderRef;
        private Rigidbody2D m_Body;
        private Coroutine m_ChargeCoroutine;
        private Component m_HitTarget;
        private bool m_IsCharging;

        public bool IsCharging => m_IsCharging;

        public void Configure(ColliderOwnerRef colliderRef, Rigidbody2D body)
        {
            if (m_ColliderRef != null)
            {
                m_ColliderRef.Contact -= HandleContact;
            }

            m_ColliderRef = colliderRef;
            m_Body = body;

            if (isActiveAndEnabled && m_ColliderRef != null)
            {
                m_ColliderRef.Contact += HandleContact;
            }
        }

        private void OnEnable()
        {
            if (m_ColliderRef != null)
            {
                m_ColliderRef.Contact += HandleContact;
            }
        }

        private void OnDisable()
        {
            if (m_ColliderRef != null)
            {
                m_ColliderRef.Contact -= HandleContact;
            }
            CancelCharge();
        }

        public void StartCharge(Vector2 targetPosition, float chargeSpeed, float chargeWindup, Func<bool> isMovementLocked)
        {
            if (m_IsCharging) return;

            if (m_ChargeCoroutine != null)
            {
                StopCoroutine(m_ChargeCoroutine);
            }

            m_ChargeCoroutine = StartCoroutine(ChargeRoutine(targetPosition, chargeSpeed, chargeWindup, isMovementLocked));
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
        }

        public void NotifyContact(ColliderOwnerRef other)
        {
            HandleContact(other);
        }

        private void HandleContact(ColliderOwnerRef other)
        {
            if (!m_IsCharging || m_HitTarget != null || other == null) return;

            if (EnemyTargetUtility.TryResolveTargetComponent(other.transform, out Component target, out bool isAlive) && isAlive)
            {
                m_HitTarget = target;
            }
        }

        private IEnumerator ChargeRoutine(Vector2 targetPosition, float chargeSpeed, float chargeWindup, Func<bool> isMovementLocked)
        {
            m_IsCharging = true;
            m_HitTarget = null;

            if (chargeWindup > 0f)
            {
                yield return new WaitForSeconds(chargeWindup);
            }

            float elapsed = 0f;
            while (elapsed < maxChargeDuration)
            {
                if (isMovementLocked != null && isMovementLocked())
                {
                    if (m_Body != null) m_Body.linearVelocity = Vector2.zero;
                    break;
                }

                elapsed += Time.deltaTime;
                Vector2 currentPos = transform.position;
                Vector2 nextPos = Vector2.MoveTowards(currentPos, targetPosition, chargeSpeed * Time.deltaTime);

                if (m_Body != null)
                {
                    m_Body.MovePosition(nextPos);
                }
                transform.position = nextPos;

                Component hitTarget = m_HitTarget ?? ScanTriggerColliders();
                if (hitTarget != null && EnemyTargetUtility.IsTargetAlive(hitTarget))
                {
                    OnTargetHit?.Invoke(this, hitTarget);
                    break;
                }

                if (Vector2.Distance(nextPos, targetPosition) <= arrivalThreshold)
                {
                    break;
                }

                yield return null;
            }

            Vector2 endPos = transform.position;
            m_IsCharging = false;
            m_HitTarget = null;
            m_ChargeCoroutine = null;

            OnChargeFinished?.Invoke(this, endPos);
        }

        private Component ScanTriggerColliders()
        {
            if (m_ColliderRef == null) return null;

            foreach (Collider2D col in m_ColliderRef.GetTriggerColliders())
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                if (EnemyTargetUtility.TryResolveTargetComponent(col, out Component target, out bool isAlive) && isAlive)
                {
                    return target;
                }
            }

            return null;
        }
    }
}
