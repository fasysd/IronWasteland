using System;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.DeadlandPhantom
{
    /// <summary>
    /// Thực thể Vết Nứt Không Gian (SpatialRift):
    /// - Quản lý vòng đời vết nứt (tồn tại lifetime giây, định kỳ triệu hồi quái Chương 1).
    /// - Khi mục tiêu chạm vào Trigger Collider: phát hiện qua EnemyTargetUtility,
    ///   bắn event OnTargetTriggered về Brain để Brain tự dịch chuyển và gây sát thương,
    ///   sau đó kích hoạt VFX nổ xoáy và tự hủy vết nứt.
    /// - KHÔNG tự dịch chuyển Tank và KHÔNG tự gây sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    public class SpatialRift : MonoBehaviour
    {
        [Header("Rift Lifespan & Spawning")]
        [Tooltip("Thời gian tồn tại tối đa trước khi tự biến mất (giây). GDD: 14s.")]
        [SerializeField, Min(1f)] private float lifetime = 14f;

        [Tooltip("Chu kỳ triệu hồi quái thường Chương 1 (giây). GDD: 8s.")]
        [SerializeField, Min(1f)] private float spawnInterval = 8f;

        [Tooltip("Tỷ lệ sát thương gây lên Tank khi chạm vết nứt (1.0 = 100% ATK Boss).")]
        [SerializeField, Min(0f)] private float damageRatio = 1.0f;

        [Tooltip("Bán kính tương tác của vết nứt (m). Nếu <= 0 sẽ tự lấy từ CircleCollider2D.")]
        [SerializeField] private float riftRadius = 1.8f;

        [Header("Chapter 1 Minion Pool (Ải 1-4)")]
        [SerializeField] private GameObject[] chapter1MinionPrefabs;

        private EnemyBrain m_Boss;
        private CircleCollider2D m_Collider;
        private SpatialRiftVFX m_Vfx;
        private float m_Age;
        private float m_SpawnTimer;
        private bool m_Triggered;
        private bool m_IsDestroyed;

        public event Action<SpatialRift, Component> OnTargetTriggered;
        public event Action<SpatialRift> OnRiftDestroyed;

        public float Lifetime => lifetime;
        public float SpawnInterval => spawnInterval;
        public float DamageRatio => damageRatio;
        public float RiftRadius => m_Collider != null ? m_Collider.radius : riftRadius;
        public float Age => m_Age;
        public float SpawnTimer => m_SpawnTimer;
        public bool IsTriggered => m_Triggered;
        public EnemyBrain Boss => m_Boss;

        private void Awake()
        {
            m_Collider = GetComponent<CircleCollider2D>();
            m_Vfx = GetComponent<SpatialRiftVFX>() ?? GetComponentInChildren<SpatialRiftVFX>();

            if (m_Collider == null)
            {
                Debug.LogWarning($"[SpatialRift] CircleCollider2D is not found on '{gameObject.name}'. Contact absorption via physical collider is disabled.");
            }
            else
            {
                SyncColliderRadius();
            }

            if (m_Vfx != null)
            {
                m_Vfx.TankEntered += HandleVfxTankEntered;
            }
        }

        private void OnDestroy()
        {
            if (m_Vfx != null)
            {
                m_Vfx.TankEntered -= HandleVfxTankEntered;
            }

            if (!m_IsDestroyed)
            {
                m_IsDestroyed = true;
                OnRiftDestroyed?.Invoke(this);
            }
        }

        private void SyncColliderRadius()
        {
            if (m_Collider == null) m_Collider = GetComponent<CircleCollider2D>();
            if (m_Collider != null)
            {
                m_Collider.isTrigger = true;
                if (m_Collider.radius > 0f)
                {
                    riftRadius = m_Collider.radius;
                }
                else if (riftRadius > 0f)
                {
                    m_Collider.radius = riftRadius;
                }
            }
        }

        public void Initialize(EnemyBrain boss, GameObject[] minionPrefabs = null)
        {
            m_Boss = boss;
            if (minionPrefabs != null && minionPrefabs.Length > 0)
            {
                chapter1MinionPrefabs = minionPrefabs;
            }

            SyncColliderRadius();

            m_Age = 0f;
            m_SpawnTimer = 0f;
            m_Triggered = false;
            m_IsDestroyed = false;
        }

        private void Update()
        {
            if (TankBrain.NetworkSessionActive)
            {
                var manager = Unity.Netcode.NetworkManager.Singleton;
                if (manager == null || !manager.IsServer) return;
            }

            if (m_Triggered || m_IsDestroyed) return;

            float dt = Time.deltaTime;
            m_Age += dt;
            m_SpawnTimer += dt;

            if (m_SpawnTimer >= spawnInterval)
            {
                m_SpawnTimer = 0f;
                SpawnChapterOneMinion();
            }

            if (m_Age >= lifetime)
            {
                DestroyRift();
            }
        }

        public void ManualTick(float dt)
        {
            if (m_Triggered || m_IsDestroyed) return;

            m_Age += dt;
            m_SpawnTimer += dt;

            if (m_SpawnTimer >= spawnInterval)
            {
                m_SpawnTimer = 0f;
                SpawnChapterOneMinion();
            }

            if (m_Age >= lifetime)
            {
                DestroyRift();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandleTriggerEnter(other);
        }

        private void HandleTriggerEnter(Collider2D other)
        {
            if (TankBrain.NetworkSessionActive)
            {
                var manager = Unity.Netcode.NetworkManager.Singleton;
                if (manager == null || !manager.IsServer) return;
            }

            if (m_Triggered || m_IsDestroyed || other == null) return;

            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out bool isAlive) && isAlive)
            {
                TriggerAbsorbTarget(target);
            }
        }

        private void HandleVfxTankEntered(SpatialRiftVFX sender, TankBrain tank)
        {
            if (m_Triggered || m_IsDestroyed || tank == null || !tank.IsTargetableByEnemy) return;
            TriggerAbsorbTarget(tank);
        }

        public void TriggerRiftAbsorption(Component target)
        {
            TriggerAbsorbTarget(target);
        }

        public void TriggerAbsorbTarget(Component target)
        {
            if (m_Triggered || m_IsDestroyed || !EnemyTargetUtility.IsTargetAlive(target)) return;
            m_Triggered = true;

            OnTargetTriggered?.Invoke(this, target);

            if (m_Vfx != null)
            {
                m_Vfx.TriggerExplosion();
            }

            DestroyRift();
        }

        public GameObject SpawnChapterOneMinion()
        {
            if (this == null || gameObject == null || m_Triggered || m_IsDestroyed) return null;

            if (chapter1MinionPrefabs == null || chapter1MinionPrefabs.Length == 0)
            {
                Debug.LogWarning($"[SpatialRift] chapter1MinionPrefabs is empty on '{gameObject.name}'. Cannot spawn Chapter 1 minion.");
                return null;
            }

            int index = UnityEngine.Random.Range(0, chapter1MinionPrefabs.Length);
            GameObject prefab = chapter1MinionPrefabs[index];
            if (prefab == null)
            {
                Debug.LogWarning($"[SpatialRift] Minion prefab at index {index} is null on '{gameObject.name}'.");
                return null;
            }

            if (TankBrain.NetworkSessionActive)
            {
                var manager = Unity.Netcode.NetworkManager.Singleton;
                if (manager == null || !manager.IsServer) return null;

                if (prefab.TryGetComponent(out EnemyBrain enemyPrefab) &&
                    Net.NetSpawnService.Instance != null)
                {
                    EnemyStats spawnStats = enemyPrefab.Stats != null ? enemyPrefab.Stats.Clone() : new EnemyStats();
                    if (IronWasteland.UI.CoopEntry.IsCoop)
                    {
                        spawnStats.MaxHealth *= 2f;
                    }
                    EnemyBrain spawned = Net.NetSpawnService.Instance.SpawnEnemy(
                        enemyPrefab, transform.position, spawnStats);
                    return spawned != null ? spawned.gameObject : null;
                }
            }

            return Instantiate(prefab, transform.position, Quaternion.identity);
        }

        public void DestroyRift()
        {
            if (m_IsDestroyed) return;
            m_IsDestroyed = true;

            OnRiftDestroyed?.Invoke(this);

            if (TankBrain.NetworkSessionActive &&
                TryGetComponent(out Unity.Netcode.NetworkObject netObj) && netObj.IsSpawned)
            {
                var manager = Unity.Netcode.NetworkManager.Singleton;
                if (manager != null && manager.IsServer)
                {
                    netObj.Despawn(true);
                }
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        private void OnValidate()
        {
            SyncColliderRadius();
        }
    }
}
