using System.Collections.Generic;
using IronWasteland.Core;
using IronWasteland.Net;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Quái Vật Đầm Lầy - Kẻ địch thường có di chuyển và tìm đường.
    /// Luồng kiến trúc chuẩn:
    /// - Xác định mục tiêu & di chuyển tiếp cận (NormalEnemy_BaseChaser).
    /// - Trong phạm vi B: kích hoạt đối tượng kỹ năng Skill_Charge_QuaiVatDamLay.
    /// - Lắng nghe event OnChargeFinished → spawn SwampZone_QuaiVatDamLay.
    /// - Lắng nghe event OnTargetEntered / OnTargetExited / OnTargetsDetected từ SwampZone
    ///   để Brain trực tiếp áp/gỡ làm chậm và gây sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    public class NormalEnemy_QuaiVatDamLay : NormalEnemy_BaseChaser
    {
        [Header("Skill & Charge Settings")]
        [Tooltip("Template vùng đầm lầy (nằm trong Children của QuaiVatDamLay Prefab). Cấu hình bán kính, thời gian nổ và tỷ lệ làm chậm trực tiếp trên template này.")]
        [SerializeField] private SwampZone_QuaiVatDamLay zoneTemplate;

        [Tooltip("ColliderOwnerRef quản lý va chạm khi lao (nếu để trống sẽ tự động dùng ColliderOwnerRef của Model).")]
        [SerializeField] private ColliderOwnerRef chargeColliderRef;

        [Tooltip("Đối tượng kỹ năng điều khiển pha lao (nếu để trống sẽ tự tìm hoặc gắn runtime).")]
        [SerializeField] private Skill_Charge_QuaiVatDamLay chargeSkill;

        [Tooltip("Tốc độ khi lao vào mục tiêu (m/s).")]
        [SerializeField, Min(5f)] private float chargeSpeed = 10f;

        [Tooltip("Thời gian chuẩn bị trước khi phóng người lao đi (giây).")]
        [SerializeField, Min(0f)] private float chargeWindup = 0.25f;

        [Tooltip("Thời gian hồi kỹ năng giữa các lần lao (giây).")]
        [SerializeField, Min(1f)] private float skillCooldown = 3.5f;

        [Header("Runtime Info")]
        [SerializeField, ReadOnly] private float currentCooldownTimer;
        [SerializeField, ReadOnly] private bool isCharging;
        [SerializeField, ReadOnly] private int activeZoneCount;
        [SerializeField, ReadOnly] private int pooledZoneCount;

        private string m_SwampSlowKey;
        private readonly Dictionary<TankBrain, int> m_TankZoneOverlapCounts = new Dictionary<TankBrain, int>();
        private readonly Queue<SwampZone_QuaiVatDamLay> m_ZonePool = new Queue<SwampZone_QuaiVatDamLay>();
        private readonly List<SwampZone_QuaiVatDamLay> m_ActiveZones = new List<SwampZone_QuaiVatDamLay>();

        public SwampZone_QuaiVatDamLay ZoneTemplate { get => zoneTemplate; set => zoneTemplate = value; }
        public ColliderOwnerRef ChargeColliderRef { get => chargeColliderRef; set => chargeColliderRef = value; }
        public float ChargeSpeed { get => chargeSpeed; set => chargeSpeed = value; }
        public float ChargeWindup { get => chargeWindup; set => chargeWindup = value; }
        public float SkillCooldown { get => skillCooldown; set => skillCooldown = value; }
        public float CurrentCooldownTimer => currentCooldownTimer;
        public bool IsCharging => isCharging;
        public int ActiveZoneCount => m_ActiveZones.Count;
        public int PooledZoneCount => m_ZonePool.Count;

        protected override void Awake()
        {
            base.Awake();

            m_SwampSlowKey = "Swamp_Slow_" + System.Guid.NewGuid().ToString("N");

            if (zoneTemplate == null)
            {
                zoneTemplate = GetComponentInChildren<SwampZone_QuaiVatDamLay>(true);
            }

            if (zoneTemplate != null)
            {
                zoneTemplate.gameObject.SetActive(false);
            }

            if (chargeColliderRef == null && Model != null)
            {
                chargeColliderRef = Model.OwnerRef;
            }

            if (chargeSkill == null)
            {
                chargeSkill = GetComponent<Skill_Charge_QuaiVatDamLay>() ?? GetComponentInChildren<Skill_Charge_QuaiVatDamLay>(true);
                if (chargeSkill == null)
                {
                    chargeSkill = gameObject.AddComponent<Skill_Charge_QuaiVatDamLay>();
                }
            }

            chargeSkill.Configure(chargeColliderRef, GetComponent<Rigidbody2D>());
            chargeSkill.OnChargeFinished += HandleChargeFinished;
        }

        protected override void OnRespawnReset()
        {
            chargeSkill?.CancelCharge();
            isCharging = false;
            currentCooldownTimer = 0f;
            ClearAllAppliedSlows();
        }

        protected override void OnContact(ColliderOwnerRef other)
        {
            base.OnContact(other);
            chargeSkill?.NotifyContact(other);
        }

        protected override bool OnTickTimers(float deltaTime)
        {
            if (currentCooldownTimer > 0f)
            {
                currentCooldownTimer = Mathf.Max(0f, currentCooldownTimer - deltaTime);
            }

            activeZoneCount = m_ActiveZones.Count;
            pooledZoneCount = m_ZonePool.Count;
            return true;
        }

        protected override bool CanMoveAndTrack()
        {
            return !isCharging;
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
            if (isCharging || chargeSkill == null) return;

            isCharging = true;
            movementAgent?.Stop();
            RotateTowards(targetPosition);
            chargeSkill.StartCharge(targetPosition, chargeSpeed, chargeWindup, () => IsMovementLocked);
        }

        private void HandleChargeFinished(Skill_Charge_QuaiVatDamLay skill, Vector2 endPosition)
        {
            SpawnSwampZone(endPosition);
            isCharging = false;
            currentCooldownTimer = skillCooldown;
        }

        private void SpawnSwampZone(Vector2 position)
        {
            if (zoneTemplate == null) return;

            SwampZone_QuaiVatDamLay zone = null;

            while (m_ZonePool.Count > 0)
            {
                SwampZone_QuaiVatDamLay candidate = m_ZonePool.Dequeue();
                if (candidate != null)
                {
                    zone = candidate;
                    break;
                }
            }

            if (zone == null)
            {
                zone = Instantiate(zoneTemplate, null);
                zone.OnTargetsDetected += HandleZoneTargetsDetected;
                zone.OnTargetEntered += HandleZoneTargetEntered;
                zone.OnTargetExited += HandleZoneTargetExited;
            }

            zone.SpawnAt(position, ReturnZoneToPool);
            // Online: client chỉ dựng bản sao visual của vùng, tự thu hồi khi host trả vùng về pool.
            NetVisualSpawn.Follow(zoneTemplate != null ? zoneTemplate.gameObject : null, zone.gameObject);
            m_ActiveZones.Add(zone);
        }

        private void HandleZoneTargetEntered(SwampZone_QuaiVatDamLay zone, Component target)
        {
            if (target is not TankBrain tank || !tank.IsAlive) return;

            m_TankZoneOverlapCounts.TryGetValue(tank, out int count);
            m_TankZoneOverlapCounts[tank] = count + 1;

            if (count == 0)
            {
                float slowPercent = zone != null ? zone.SlowPercent : 0.4f;
                float slowAmount = tank.BaseStats.MoveSpeed * slowPercent;
                tank.AddBonusStats(m_SwampSlowKey, new TankStats { MoveSpeed = -slowAmount });
            }
        }

        private void HandleZoneTargetExited(SwampZone_QuaiVatDamLay zone, Component target)
        {
            if (target is not TankBrain tank) return;

            if (!m_TankZoneOverlapCounts.TryGetValue(tank, out int count)) return;

            count--;
            if (count <= 0)
            {
                m_TankZoneOverlapCounts.Remove(tank);
                if (tank != null)
                {
                    tank.RemoveBonusStats(m_SwampSlowKey);
                }
            }
            else
            {
                m_TankZoneOverlapCounts[tank] = count;
            }
        }

        private void HandleZoneTargetsDetected(SwampZone_QuaiVatDamLay zone, HashSet<Component> targets)
        {
            if (targets == null || targets.Count == 0) return;

            float damage = Stats != null ? Stats.Attack : 10f;
            foreach (Component target in targets)
            {
                if (EnemyTargetUtility.IsTargetAlive(target))
                {
                    EnemyTargetUtility.TryDealDamage(this, target, damage, target.transform.position);
                }
            }
        }

        private void ReturnZoneToPool(SwampZone_QuaiVatDamLay zone)
        {
            if (zone == null) return;

            NetVisualSpawn.End(zone.gameObject);
            m_ActiveZones.Remove(zone);
            m_ZonePool.Enqueue(zone);
        }

        private void ClearAllAppliedSlows()
        {
            foreach (KeyValuePair<TankBrain, int> pair in m_TankZoneOverlapCounts)
            {
                if (pair.Key != null)
                {
                    pair.Key.RemoveBonusStats(m_SwampSlowKey);
                }
            }
            m_TankZoneOverlapCounts.Clear();
        }

        public void RotateTowards(Vector2 targetPosition)
        {
            Vector2 dir = targetPosition - (Vector2)transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                float offset = movementAgent != null ? movementAgent.RotationOffset : 90f;
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + offset;
                Transform targetTransform = Model != null ? Model.transform : transform;
                targetTransform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        protected override void Die()
        {
            chargeSkill?.CancelCharge();
            isCharging = false;

            base.Die();
        }

        protected virtual void OnDestroy()
        {
            if (chargeSkill != null)
            {
                chargeSkill.OnChargeFinished -= HandleChargeFinished;
            }

            ClearAllAppliedSlows();

            while (m_ZonePool.Count > 0)
            {
                SwampZone_QuaiVatDamLay pooled = m_ZonePool.Dequeue();
                if (pooled != null && pooled != zoneTemplate)
                {
                    pooled.OnTargetsDetected -= HandleZoneTargetsDetected;
                    pooled.OnTargetEntered -= HandleZoneTargetEntered;
                    pooled.OnTargetExited -= HandleZoneTargetExited;
                    Destroy(pooled.gameObject);
                }
            }

            for (int i = 0; i < m_ActiveZones.Count; i++)
            {
                if (m_ActiveZones[i] != null && m_ActiveZones[i] != zoneTemplate)
                {
                    m_ActiveZones[i].OnTargetsDetected -= HandleZoneTargetsDetected;
                    m_ActiveZones[i].OnTargetEntered -= HandleZoneTargetEntered;
                    m_ActiveZones[i].OnTargetExited -= HandleZoneTargetExited;
                    Destroy(m_ActiveZones[i].gameObject);
                }
            }
            m_ActiveZones.Clear();
        }
    }
}
