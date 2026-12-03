using System.Collections;
using IronWasteland.Core;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Xén Nước - Kẻ địch thường có di chuyển và tìm đường (kế thừa NormalEnemy_BaseChaser).
    /// Luồng kiến trúc chuẩn:
    /// - Xác định mục tiêu & di chuyển tiếp cận (NormalEnemy_BaseChaser).
    /// - Trong phạm vi B: kích hoạt đối tượng kỹ năng Skill_Charge_XenNuoc.
    /// - Lắng nghe event OnTargetHit / OnTerrainHit / OnChargeEnded từ Skill_Charge_XenNuoc
    ///   để Brain trực tiếp gây sát thương, đẩy lùi Knockback, và xử lý giật lùi / khựng 1.5s.
    /// </summary>
    [DisallowMultipleComponent]
    public class NormalEnemy_XenNuoc : NormalEnemy_BaseChaser
    {
        [Header("Charge Skill Settings")]
        [Tooltip("ColliderOwnerRef quản lý va chạm khi lao (nếu để trống sẽ tự động lấy từ Model).")]
        [SerializeField] private ColliderOwnerRef chargeColliderRef;

        [Tooltip("Đối tượng kỹ năng điều khiển pha lao (nếu để trống sẽ tự tìm hoặc gắn runtime).")]
        [SerializeField] private Skill_Charge_XenNuoc chargeSkill;

        [Tooltip("Tốc độ khi phóng người lao đi (m/s).")]
        [SerializeField, Min(5f)] private float chargeSpeed = 12.0f;

        [Tooltip("Quãng đường lao cố định theo hướng mục tiêu (m).")]
        [SerializeField, Min(1f)] private float maxChargeDistance = 7.0f;

        [Tooltip("Thời gian chuẩn bị khựng lại trước khi lao (giây).")]
        [SerializeField, Min(0f)] private float chargeWindup = 0.25f;

        [Tooltip("Khoảng cách bản thân lùi lại phía sau khi va chạm mục tiêu hoặc địa hình (m).")]
        [SerializeField, Min(0.2f)] private float recoilDistance = 1.2f;

        [Tooltip("Tốc độ khi giật lùi về phía sau (m/s).")]
        [SerializeField, Min(1f)] private float recoilSpeed = 5.0f;

        [Tooltip("Khoảng cách dự kiến đẩy lùi Xe Tăng (m).")]
        [SerializeField, Min(0.5f)] private float knockbackDistance = 2.5f;

        [Tooltip("Tỷ lệ sát thương gây ra khi đâm trúng Xe Tăng (1.0 = 100% Stats.Attack).")]
        [SerializeField, Min(0.1f)] private float damageMultiplier = 1.0f;

        [Tooltip("Thời gian hồi kỹ năng giữa các lần lao (giây).")]
        [SerializeField, Min(1f)] private float skillCooldown = 2.5f;

        [Header("Runtime Info")]
        [SerializeField, ReadOnly] private float currentCooldownTimer;
        [SerializeField, ReadOnly] private bool isCharging;
        [SerializeField, ReadOnly] private bool isRecoiling;

        private Coroutine m_RecoveryCoroutine;
        private Rigidbody2D m_Rigidbody;

        public ColliderOwnerRef ChargeColliderRef { get => chargeColliderRef; set => chargeColliderRef = value; }
        public float ChargeSpeed { get => chargeSpeed; set => chargeSpeed = value; }
        public float MaxChargeDistance { get => maxChargeDistance; set => maxChargeDistance = value; }
        public float ChargeWindup { get => chargeWindup; set => chargeWindup = value; }
        public float RecoilDistance { get => recoilDistance; set => recoilDistance = value; }
        public float RecoilSpeed { get => recoilSpeed; set => recoilSpeed = value; }
        public float KnockbackDistance { get => knockbackDistance; set => knockbackDistance = value; }
        public float DamageMultiplier { get => damageMultiplier; set => damageMultiplier = value; }
        public float SkillCooldown { get => skillCooldown; set => skillCooldown = value; }
        public float CurrentCooldownTimer => currentCooldownTimer;
        public bool IsCharging => isCharging;
        public bool IsRecoiling => isRecoiling;

        protected override void Awake()
        {
            base.Awake();

            m_Rigidbody = GetComponent<Rigidbody2D>();

            if (chargeColliderRef == null && Model != null)
            {
                chargeColliderRef = Model.OwnerRef;
            }

            if (chargeColliderRef != null && !chargeColliderRef.HasExplicitOwner)
            {
                chargeColliderRef.SetOwner(this);
            }

            if (chargeSkill == null)
            {
                chargeSkill = GetComponent<Skill_Charge_XenNuoc>() ?? GetComponentInChildren<Skill_Charge_XenNuoc>(true);
                if (chargeSkill == null)
                {
                    chargeSkill = gameObject.AddComponent<Skill_Charge_XenNuoc>();
                }
            }

            chargeSkill.Configure(chargeColliderRef, m_Rigidbody, terrainLayer);
            chargeSkill.OnTargetHit += HandleSkillTargetHit;
            chargeSkill.OnTerrainHit += HandleSkillTerrainHit;
            chargeSkill.OnChargeEnded += HandleSkillChargeEnded;
        }

        protected virtual void OnDestroy()
        {
            if (chargeSkill != null)
            {
                chargeSkill.OnTargetHit -= HandleSkillTargetHit;
                chargeSkill.OnTerrainHit -= HandleSkillTerrainHit;
                chargeSkill.OnChargeEnded -= HandleSkillChargeEnded;
            }
        }

        protected override void OnRespawnReset()
        {
            chargeSkill?.CancelCharge();
            if (m_RecoveryCoroutine != null)
            {
                StopCoroutine(m_RecoveryCoroutine);
                m_RecoveryCoroutine = null;
            }
            isCharging = false;
            isRecoiling = false;
            currentCooldownTimer = 0f;
        }

        protected override bool OnTickTimers(float deltaTime)
        {
            if (currentCooldownTimer > 0f)
            {
                currentCooldownTimer = Mathf.Max(0f, currentCooldownTimer - deltaTime);
            }
            return true;
        }

        protected override bool CanMoveAndTrack()
        {
            return !isCharging && !isRecoiling;
        }

        protected override void OnStandStillWithTarget(Transform target, float deltaTime)
        {
            if (currentCooldownTimer <= 0f)
            {
                StartCharge(target.position);
            }
        }

        public void StartCharge(Vector2 targetPosition)
        {
            if (isCharging || isRecoiling || chargeSkill == null) return;

            isCharging = true;
            isRecoiling = false;
            movementAgent?.Stop();
            RotateTowards(targetPosition);

            chargeSkill.StartCharge(
                targetPosition,
                chargeSpeed,
                maxChargeDistance,
                chargeWindup,
                () => IsMovementLocked);
        }

        private void HandleSkillTargetHit(Skill_Charge_XenNuoc skill, Component target, Vector2 chargeDirection)
        {
            if (!EnemyTargetUtility.IsTargetAlive(target)) return;

            float baseAtk = Stats != null ? Stats.Attack : 10f;
            float damage = baseAtk * damageMultiplier;

            EnemyTargetUtility.TryDealDamage(this, target, damage, target.transform.position);

            if (target is TankBrain tank)
            {
                tank.ApplyCrowdControl(CrowdControlType.Knockback, 0.3f, knockbackDistance);
            }
        }

        private void HandleSkillTerrainHit(Skill_Charge_XenNuoc skill, Vector2 chargeDirection)
        {
            Debug.Log($"[{name}] Xén Nước va chạm địa hình khi lao -> dừng lại và giật lùi về sau.");
        }

        private void HandleSkillChargeEnded(Skill_Charge_XenNuoc skill, bool hitObstacle, Vector2 chargeDirection)
        {
            isCharging = false;

            if (!IsAlive) return;

            if (m_RecoveryCoroutine != null)
            {
                StopCoroutine(m_RecoveryCoroutine);
            }
            m_RecoveryCoroutine = StartCoroutine(RecoveryRoutine(hitObstacle, chargeDirection));
        }

        private IEnumerator RecoveryRoutine(bool hitObstacle, Vector2 chargeDirection)
        {
            if (hitObstacle)
            {
                yield return StartCoroutine(RecoilRoutine(-chargeDirection));
            }
            else
            {
                isRecoiling = true;
                yield return new WaitForSeconds(1.5f);
                isRecoiling = false;
            }

            currentCooldownTimer = skillCooldown;
            m_RecoveryCoroutine = null;
        }

        private IEnumerator RecoilRoutine(Vector2 recoilDirection)
        {
            isRecoiling = true;

            float recoilDuration = recoilDistance / Mathf.Max(0.1f, recoilSpeed);
            float elapsed = 0f;
            Vector2 recoilStartPos = transform.position;
            Vector2 targetRecoilPos = recoilStartPos + recoilDirection * recoilDistance;

            while (elapsed < recoilDuration)
            {
                if (IsMovementLocked)
                {
                    if (m_Rigidbody != null) m_Rigidbody.linearVelocity = Vector2.zero;
                    break;
                }

                elapsed += Time.deltaTime;
                Vector2 currentPos = transform.position;
                Vector2 nextPos = Vector2.MoveTowards(currentPos, targetRecoilPos, recoilSpeed * Time.deltaTime);

                if (chargeSkill != null && chargeSkill.IsTouchingTerrain())
                {
                    break;
                }

                if (m_Rigidbody != null)
                {
                    m_Rigidbody.MovePosition(nextPos);
                }
                transform.position = nextPos;

                yield return null;
            }

            isRecoiling = false;
        }

        private void RotateTowards(Vector2 targetPos)
        {
            Vector2 dir = (targetPos - (Vector2)transform.position).normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        #region Debug / Context Menu

        [ContextMenu("Test/Start Charge At Target")]
        public void TestStartCharge()
        {
            Vector2 targetPos = currentTarget != null ? (Vector2)currentTarget.position : (Vector2)transform.position + Vector2.up * 4f;
            StartCharge(targetPos);
        }

        #endregion

        protected override void OnDeath()
        {
            chargeSkill?.CancelCharge();
            if (m_RecoveryCoroutine != null)
            {
                StopCoroutine(m_RecoveryCoroutine);
                m_RecoveryCoroutine = null;
            }
            isCharging = false;
            isRecoiling = false;
            base.OnDeath();
        }
    }
}
