using System.Collections.Generic;
using IronWasteland.Core;
using IronWasteland.Net;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Tinh Linh Nghĩa Địa - Kẻ địch thường di chuyển theo quỹ đạo (Waypoint Patrol).
    /// Luồng kiến trúc chuẩn:
    /// - Tuần tra waypoint và tạo các vùng DamageZone_TinhLinhNghiaDia qua Object Pooling.
    /// - DamageZone chỉ quét mục tiêu theo nhịp tick và bắn event OnTargetsDetected.
    /// - Brain lắng nghe event, chống cộng dồn sát thương nhiều vùng theo damageTickInterval,
    ///   và trực tiếp gọi EnemyTargetUtility.TryDealDamage + ApplyCrowdControl(Slow).
    /// </summary>
    [DisallowMultipleComponent]
    public class NormalEnemy_TinhLinhNghiaDia : NormalEnemy_BasePatrol
    {
        [Header("Hazard Zone Settings (Vùng Nghĩa Địa)")]
        [Tooltip("Template vùng sát thương (nằm trong Children của TinhLinhNghiaDia Prefab). Cấu hình bán kính và thời gian tồn tại trực tiếp trên component này.")]
        [SerializeField] private DamageZone_TinhLinhNghiaDia zoneTemplate;

        [Tooltip("Khoảng cách di chuyển giữa mỗi lần tạo vùng (mét).")]
        [SerializeField, Min(0.2f)] private float spawnDistanceInterval = 3.0f;

        [Header("Damage Tick Settings")]
        [Tooltip("Chu kỳ gây sát thương lên xe tăng trong các vùng (giây).")]
        [SerializeField, Min(0.1f)] private float damageTickInterval = 1.0f;

        [Tooltip("Tỷ lệ sát thương dựa trên chỉ số tấn công Stats.Attack ở mỗi nhịp tick (ví dụ: 0.5 = 50% Attack, 1.0 = 100% Attack).")]
        [SerializeField, Min(0.1f)] private float damageMultiplierPerTick = 1.0f;

        [Tooltip("Dọn dẹp toàn bộ các vùng khi quái chết.")]
        [SerializeField] private bool clearZonesOnDeath = true;

        [Header("Runtime Info (Pooling & Stats)")]
        [SerializeField, ReadOnly] private int activeZoneCount;
        [SerializeField, ReadOnly] private int pooledZoneCount;

        private Vector2 m_LastSpawnPosition;
        private bool m_HasSpawnedFirstZone;
        private readonly Dictionary<Component, float> m_LastHitTimes = new Dictionary<Component, float>();
        private readonly Queue<DamageZone_TinhLinhNghiaDia> m_ZonePool = new Queue<DamageZone_TinhLinhNghiaDia>();
        private readonly List<DamageZone_TinhLinhNghiaDia> m_ActiveZones = new List<DamageZone_TinhLinhNghiaDia>();

        public DamageZone_TinhLinhNghiaDia ZoneTemplate { get => zoneTemplate; set => zoneTemplate = value; }
        public float ZoneDuration => zoneTemplate != null ? zoneTemplate.Lifetime : 4.0f;
        public float SpawnDistanceInterval { get => spawnDistanceInterval; set => spawnDistanceInterval = value; }
        public float DamageTickInterval { get => damageTickInterval; set => damageTickInterval = value; }
        public float DamageMultiplierPerTick { get => damageMultiplierPerTick; set => damageMultiplierPerTick = value; }
        public int ActiveZoneCount => m_ActiveZones.Count;
        public int PooledZoneCount => m_ZonePool.Count;

        protected override void Awake()
        {
            base.Awake();

            if (zoneTemplate == null)
            {
                zoneTemplate = GetComponentInChildren<DamageZone_TinhLinhNghiaDia>(true);
            }

            if (zoneTemplate != null)
            {
                zoneTemplate.gameObject.SetActive(false);
            }
        }

        protected override void Start()
        {
            base.Start();

            m_LastSpawnPosition = transform.position;
            m_HasSpawnedFirstZone = false;
        }

        protected override void OnRespawnReset()
        {
            m_LastSpawnPosition = transform.position;
            m_HasSpawnedFirstZone = false;
            m_LastHitTimes.Clear();
        }

        protected override void OnBrainTick(float deltaTime)
        {
            base.OnBrainTick(deltaTime);

            Vector2 currentPos = transform.position;

            if (!m_HasSpawnedFirstZone || Vector2.Distance(currentPos, m_LastSpawnPosition) >= spawnDistanceInterval)
            {
                SpawnZone(currentPos);
            }

            activeZoneCount = m_ActiveZones.Count;
            pooledZoneCount = m_ZonePool.Count;
        }

        public void SpawnZone(Vector2 position)
        {
            if (zoneTemplate == null) return;

            DamageZone_TinhLinhNghiaDia zone = null;

            while (m_ZonePool.Count > 0)
            {
                DamageZone_TinhLinhNghiaDia candidate = m_ZonePool.Dequeue();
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
            }

            zone.SpawnAt(position, damageTickInterval, ReturnZoneToPool);
            // Online: client chỉ dựng bản sao visual của vùng, tự thu hồi khi host trả vùng về pool.
            NetVisualSpawn.Follow(zoneTemplate != null ? zoneTemplate.gameObject : null, zone.gameObject);
            m_ActiveZones.Add(zone);
            m_LastSpawnPosition = position;
            m_HasSpawnedFirstZone = true;
        }

        private void HandleZoneTargetsDetected(DamageZone_TinhLinhNghiaDia zone, HashSet<Component> targets)
        {
            if (targets == null || targets.Count == 0) return;

            float now = Time.time;
            float dedupWindow = Mathf.Max(0.05f, damageTickInterval - 0.05f);
            float baseAtk = Stats != null ? Stats.Attack : 10f;
            float damage = baseAtk * damageMultiplierPerTick;

            foreach (Component target in targets)
            {
                if (!EnemyTargetUtility.IsTargetAlive(target)) continue;

                // Chống cộng dồn sát thương nếu mục tiêu đứng đè trên nhiều vùng giao nhau
                if (m_LastHitTimes.TryGetValue(target, out float lastHit) && (now - lastHit) < dedupWindow)
                {
                    continue;
                }

                m_LastHitTimes[target] = now;
                EnemyTargetUtility.TryDealDamage(this, target, damage, target.transform.position);

                if (target is TankBrain tank)
                {
                    // GDD: Giảm 20% Tốc độ trong 2s, kích hoạt lại sẽ đặt lại thời gian duy trì
                    tank.ApplyCrowdControl(CrowdControlType.Slow, 2.0f, 0.20f);
                }
            }
        }

        private void ReturnZoneToPool(DamageZone_TinhLinhNghiaDia zone)
        {
            if (zone == null) return;

            NetVisualSpawn.End(zone.gameObject);
            m_ActiveZones.Remove(zone);
            m_ZonePool.Enqueue(zone);
        }

        protected override void Die()
        {
            if (clearZonesOnDeath)
            {
                for (int i = m_ActiveZones.Count - 1; i >= 0; i--)
                {
                    if (m_ActiveZones[i] != null)
                    {
                        m_ActiveZones[i].Despawn();
                    }
                }
                m_ActiveZones.Clear();
            }

            base.Die();
        }

        protected virtual void OnDestroy()
        {
            while (m_ZonePool.Count > 0)
            {
                DamageZone_TinhLinhNghiaDia pooled = m_ZonePool.Dequeue();
                if (pooled != null && pooled != zoneTemplate)
                {
                    pooled.OnTargetsDetected -= HandleZoneTargetsDetected;
                    Destroy(pooled.gameObject);
                }
            }

            for (int i = 0; i < m_ActiveZones.Count; i++)
            {
                if (m_ActiveZones[i] != null && m_ActiveZones[i] != zoneTemplate)
                {
                    m_ActiveZones[i].OnTargetsDetected -= HandleZoneTargetsDetected;
                    Destroy(m_ActiveZones[i].gameObject);
                }
            }
            m_ActiveZones.Clear();
            m_LastHitTimes.Clear();
        }
    }
}
