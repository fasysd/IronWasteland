using System;
using System.Collections.Generic;
using IronWasteland.Enemies;
using UnityEngine;

namespace IronWasteland.Stages
{
    /// <summary>
    /// Sinh quai cho man choi. Component nay SO HUU thiet ke dot quai cua man:
    /// danh sach <see cref="EnemyWave"/> (dot nao, luc nao, quai gi) va cac
    /// <see cref="SpawnZone"/> de biet quai roi o dau.
    ///
    /// Truoc day phan thiet ke nay nam trong asset <c>StageDefinition</c> va
    /// <see cref="StageDirector"/> tu bam gio tung dot. Nay StageDirector chi con
    /// nhiem vu dieu kien thang/thua; spawner tu chay lich wave qua
    /// <see cref="WaveTimeline"/> khi duoc goi BeginWaves()/TickWaves().
    ///
    /// Vi sao can Spawner thay vi dat quai san tren map:
    /// - Quai phai xuat hien theo dot (wave) va theo thoi gian, khong the dat tay.
    /// - Moi lan spawn phai Clone() chi so (EnemyStats) roi moi chinh, neu dung chung
    ///   1 instance thi HP se bi nhan don (SetCoopMode nhan doi, SpeedMultiplier nhan)
    ///   => quai thu 2, thu 3 manh dan bat thuong.
    ///
    /// Luu y ve pooling: nhieu brain quai hien tai tu goi Destroy(gameObject) trong
    /// OnDeath() (vi du NormalEnemy_BaseChaser), nen object da chet KHONG tai su dung duoc.
    /// Spawner van giu pool va chi tai su dung object con song; object da bi huy duoc
    /// bo qua (Unity tra ve null gia). Khi nao cac brain thoi tu huy thi pool se co tac dung.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemySpawner : MonoBehaviour
    {
        [Header("Thiết kế đợt quái của màn")]
        [Tooltip("Đợt thường bắt đầu theo StartTime. Cửa dùng thứ tự trong danh sách để chọn đợt bị khóa.")]
        [SerializeField] private List<EnemyWave> waves = new List<EnemyWave>();

        [Tooltip("Các vùng sinh quái trên map. Đợt nào khai báo ZoneId thì quái rơi trong vùng đó.")]
        [SerializeField] private List<SpawnZone> spawnZones = new List<SpawnZone>();

        [Header("Gioi han")]
        [Tooltip("So quai song toi da cung luc (0 = khong gioi han).")]
        [SerializeField, Min(0)] private int maxAlive = 64;

        [Header("Tuy chon")]
        [Tooltip("Cha cua cac object quai duoc sinh ra.")]
        [SerializeField] private Transform container;

        [Tooltip("Che do Co-op: nhan doi mau toi da cua quai (theo GDD).")]
        [SerializeField] private bool coopMode = false;

        [SerializeField] private bool logEvents = false;

        private readonly Dictionary<EnemyBrain, Stack<EnemyBrain>> m_Pools = new Dictionary<EnemyBrain, Stack<EnemyBrain>>();
        private readonly Dictionary<EnemyBrain, Action> m_DeathHandlers = new Dictionary<EnemyBrain, Action>();
        private readonly Dictionary<EnemyBrain, EnemyBrain> m_SourcePrefabs = new Dictionary<EnemyBrain, EnemyBrain>();
        private readonly List<EnemyBrain> m_Active = new List<EnemyBrain>();
        private readonly List<int> m_DueWaves = new List<int>();
        private readonly Dictionary<int, StageWaveGate> m_WaveGates = new Dictionary<int, StageWaveGate>();
        private readonly HashSet<int> m_StartedWaves = new HashSet<int>();
        private readonly Dictionary<EnemyBrain, int> m_EnemyWaves = new Dictionary<EnemyBrain, int>();
        private readonly Dictionary<int, int> m_LivingWaveEnemies = new Dictionary<int, int>();

        /// <summary>Id vật thể mục tiêu đã bị phá -> thời điểm phá (giây kể từ lúc màn bắt đầu).</summary>
        private readonly Dictionary<string, float> m_DestroyedTargets = new Dictionary<string, float>();

        /// <summary>Trạm radar đã bật -> thời điểm bật, để tính độ trễ của đợt chờ radar.</summary>
        private readonly Dictionary<RadarStation, float> m_RadarActivatedAt = new Dictionary<RadarStation, float>();

        private WaveTimeline m_Timeline;
        private bool m_WavesRunning;
        private int m_RemoteWavesFired;

        /// <summary>Vua sinh ra 1 quai (da Initialize xong).</summary>
        public event Action<EnemyBrain> EnemySpawned;

        /// <summary>Mot quai vua chet (truoc khi bi tra ve pool).</summary>
        public event Action<EnemyBrain> EnemyDied;

        /// <summary>Một đợt quái vừa được kích hoạt (index trong list waves, dữ liệu đợt).</summary>
        public event Action<int, EnemyWave> WaveStarted;

        public event Action<int> WaveCleared;

        public int AliveCount => m_Active.Count;
        public IReadOnlyList<EnemyBrain> Active => m_Active;
        public bool IsFull => maxAlive > 0 && m_Active.Count >= maxAlive;

        /// <summary>Thiết kế đợt quái của màn (do component này sở hữu).</summary>
        public IReadOnlyList<EnemyWave> Waves => waves;

        /// <summary>Các vùng sinh quái của màn.</summary>
        public IReadOnlyList<SpawnZone> SpawnZones => spawnZones;

        public int TotalWaves => waves != null ? waves.Count : 0;

        /// <summary>Index đợt vừa bắn gần nhất, -1 = chưa bắn đợt nào.</summary>
        public int WaveIndex { get; private set; } = -1;

        /// <summary>Lịch wave đang chạy hay không.</summary>
        public bool WavesRunning => m_WavesRunning;

        internal bool AllGatedWavesStarted
        {
            get
            {
                foreach (int index in m_WaveGates.Keys)
                    if (!m_StartedWaves.Contains(index)) return false;

                return true;
            }
        }

        internal bool RegisterWaveGate(StageWaveGate gate)
        {
            int index = gate.NextWaveIndex;
            if (gate.CompletedWaveIndex < 0 || index >= TotalWaves || gate.CompletedWaveIndex >= index ||
                waves[index] == null || m_WaveGates.ContainsKey(index))
                return false;

            m_WaveGates.Add(index, gate);
            return true;
        }

        internal void UnregisterWaveGate(StageWaveGate gate)
        {
            if (m_WaveGates.TryGetValue(gate.NextWaveIndex, out StageWaveGate registered) && registered == gate)
                m_WaveGates.Remove(gate.NextWaveIndex);
        }

        internal bool TryStartGatedWave(StageWaveGate gate)
        {
            return m_WavesRunning &&
                m_WaveGates.TryGetValue(gate.NextWaveIndex, out StageWaveGate registered) && registered == gate &&
                m_LivingWaveEnemies.TryGetValue(gate.CompletedWaveIndex, out int remaining) && remaining == 0 &&
                SpawnWave(gate.NextWaveIndex);
        }

        internal void ApplyRemoteWaveCount(int count)
        {
            m_RemoteWavesFired = Mathf.Clamp(count, 0, TotalWaves);
        }

        /// <summary>Tổng số quái mà thiết kế của màn sẽ sinh ra.</summary>
        public int TotalEnemyCount
        {
            get
            {
                int total = 0;
                if (waves == null) return total;
                for (int i = 0; i < waves.Count; i++)
                {
                    if (waves[i] != null) total += waves[i].TotalCount;
                }
                return total;
            }
        }

        public bool CoopMode
        {
            get => coopMode;
            set => coopMode = value;
        }

        private void Awake()
        {
            if (container == null) container = transform;
        }

        /// <summary>Gán thiết kế đợt quái + vùng spawn bằng code (migration, test, tool editor).</summary>
        public void ConfigureDesign(IEnumerable<EnemyWave> design, IEnumerable<SpawnZone> zones = null)
        {
            if (design != null)
            {
                waves.Clear();
                waves.AddRange(design);
            }

            if (zones != null)
            {
                spawnZones.Clear();
                spawnZones.AddRange(zones);
            }
        }

        /// <summary>Chuẩn bị lịch wave. Gọi từ StageDirector khi màn bắt đầu.</summary>
        public void BeginWaves()
        {
            if (m_WavesRunning) return;

            m_WavesRunning = true;
            WaveIndex = -1;
            foreach (StageWaveGate gate in m_WaveGates.Values) gate.ResetGate();

            int count = TotalWaves;
            var startTimes = new List<float>(count);
            for (int i = 0; i < count; i++)
            {
                EnemyWave wave = waves[i];
                startTimes.Add(wave != null && wave.StartRadar == null && string.IsNullOrEmpty(wave.StartAfterTargetDestroyed)
                    ? Mathf.Max(0f, wave.StartTime)
                    : 0f);
            }

            m_Timeline = new WaveTimeline(startTimes);

            if (logEvents)
            {
                Debug.Log($"[EnemySpawner] Lịch {count} đợt quái - {TotalEnemyCount} con trên {spawnZones.Count} vùng spawn.", this);
            }
        }

        /// <summary>Số đợt đã bắt đầu theo giờ hoặc qua cửa, dùng cho HUD.</summary>
        public int WavesFired => Mathf.Max(m_StartedWaves.Count, m_RemoteWavesFired);

        /// <summary>
        /// Đẩy thời gian cho lịch wave. Tách khỏi Update() để StageDirector (hoặc test)
        /// điều khiển thời gian và có thể pause mà không phải sửa logic.
        /// </summary>
        public void TickWaves(float deltaTime)
        {
            if (!m_WavesRunning || m_Timeline == null) return;

            m_Timeline.Advance(deltaTime);

            m_Timeline.TakeDue(m_DueWaves);
            for (int i = 0; i < m_DueWaves.Count;)
            {
                int index = m_DueWaves[i];
                if (m_WaveGates.ContainsKey(index))
                {
                    m_DueWaves.RemoveAt(i);
                    continue;
                }

                if (IsHeld(index))
                {
                    i++;
                    continue;
                }

                m_DueWaves.RemoveAt(i);
                SpawnWave(index);
            }

            TickDrips(deltaTime);
        }

        /// <summary>
        /// Đợt đã đến giờ nhưng chưa được nổ: radar khởi động chưa xong, mục tiêu trong
        /// <see cref="EnemyWave.StartAfterTargetDestroyed"/> chưa bị phá, hoặc cửa của đợt
        /// phía trước chưa mở.
        /// </summary>
        private bool IsHeld(int index)
        {
            EnemyWave wave = index >= 0 && index < waves.Count ? waves[index] : null;
            if (wave == null) return false;

            if (wave.StartRadar != null)
            {
                if (!wave.StartRadar.HasStartedActivation) return true;

                // StartTime của đợt chờ radar là số giây trễ SAU khi trạm được kích hoạt,
                // không phải mốc tuyệt đối tính từ lúc màn bắt đầu.
                if (!m_RadarActivatedAt.TryGetValue(wave.StartRadar, out float activatedAt))
                {
                    activatedAt = m_Timeline.Elapsed;
                    m_RadarActivatedAt[wave.StartRadar] = activatedAt;
                }

                float radarReadyAt = activatedAt + Mathf.Max(0f, wave.StartTime);
                if (m_Timeline.Elapsed < radarReadyAt) return true;
            }

            // Đợt chờ mục tiêu bị phá (ví dụ boss 1 chết mới gọi boss 2).
            if (!string.IsNullOrEmpty(wave.StartAfterTargetDestroyed))
            {
                if (!m_DestroyedTargets.TryGetValue(wave.StartAfterTargetDestroyed, out float destroyedAt)) return true;

                float readyAt = destroyedAt + Mathf.Max(0f, wave.StartTime);
                if (m_Timeline.Elapsed < readyAt) return true;
            }

            // Giữ lại đợt nếu người chơi chưa đi qua cửa của đợt trước.
            foreach (int gatedIndex in m_WaveGates.Keys)
            {
                if (gatedIndex >= index || m_StartedWaves.Contains(gatedIndex)) continue;
                return true;
            }

            return false;
        }

        /// <summary>Trần số quái sống cùng lúc (0 = không giới hạn).</summary>
        public int MaxAlive => maxAlive;

        /// <summary>Dừng lịch wave (đổi màn / thua).</summary>
        public void StopWaves()
        {
            m_WavesRunning = false;
            m_Timeline = null;
            m_DueWaves.Clear();
            m_Drips.Clear();
            m_StartedWaves.Clear();
            m_EnemyWaves.Clear();
            m_LivingWaveEnemies.Clear();
            m_DestroyedTargets.Clear();
            m_RadarActivatedAt.Clear();
            m_RemoteWavesFired = 0;
            WaveIndex = -1;
        }

        /// <summary>
        /// Báo một vật thể mục tiêu vừa bị phá. Đợt quái có StartAfterTargetDestroyed trùng id
        /// sẽ được tính giờ từ thời điểm này (StartTime là số giây chờ sau đó).
        /// </summary>
        internal void NotifyTargetDestroyed(string targetId)
        {
            if (string.IsNullOrEmpty(targetId)) return;
            m_DestroyedTargets[targetId] = m_Timeline != null ? m_Timeline.Elapsed : 0f;
        }

        /// <summary>Một nhóm quái còn chờ ra của đợt đang chạy (rải theo cụm).</summary>
        private sealed class PendingGroup
        {
            public EnemyWaveSpawn Spawn;
            public SpawnZone Zone;
            public int Remaining;
        }

        /// <summary>Trạng thái rải quái của một đợt đã bắt đầu.</summary>
        private sealed class WaveDrip
        {
            public int Index;
            public int ClusterSize;
            public float Interval;
            public float Timer;
            public int Cursor;
            public readonly List<PendingGroup> Groups = new List<PendingGroup>();

            public bool Finished => Cursor >= Groups.Count;

            /// <summary>Số quái của đợt còn chờ ra (chưa spawn).</summary>
            public int PendingCount()
            {
                int total = 0;
                for (int i = Cursor; i < Groups.Count; i++)
                {
                    total += Mathf.Max(0, Groups[i].Remaining);
                }

                return total;
            }
        }

        private readonly List<WaveDrip> m_Drips = new List<WaveDrip>();

        /// <summary>
        /// Ra một cụm quái. Trả về ngay nếu chạm trần số quái sống: phần còn lại nằm trong
        /// hàng đợi và sẽ ra ở lần tick sau, không bị mất.
        /// </summary>
        private void ReleaseCluster(WaveDrip drip)
        {
            int budget = drip.ClusterSize > 0 ? drip.ClusterSize : int.MaxValue;
            int released = 0;

            while (!drip.Finished && released < budget)
            {
                if (IsFull) return;

                PendingGroup group = drip.Groups[drip.Cursor];
                Vector2 position = group.Zone != null ? group.Zone.RandomPoint() : (Vector2)transform.position;
                EnemyBrain enemy = Spawn(group.Spawn.Enemy, position, group.Spawn.SpeedMultiplier);
                if (enemy == null) return;

                m_EnemyWaves[enemy] = drip.Index;
                group.Remaining--;
                released++;
                if (group.Remaining <= 0) drip.Cursor++;
            }
        }

        private void TickDrips(float deltaTime)
        {
            for (int i = m_Drips.Count - 1; i >= 0; i--)
            {
                WaveDrip drip = m_Drips[i];

                if (!drip.Finished)
                {
                    if (drip.Interval <= 0f)
                    {
                        ReleaseCluster(drip);
                    }
                    else
                    {
                        drip.Timer += deltaTime;
                        if (drip.Timer >= drip.Interval)
                        {
                            drip.Timer -= drip.Interval;
                            ReleaseCluster(drip);
                        }
                    }
                }

                // Đối soát số còn sống thay vì tin vào bộ đếm trừ dần: quái bị huỷ vì lý do
                // khác (pool, despawn mạng) vẫn không làm đợt kẹt không bao giờ mở cửa.
                int alive = 0;
                for (int a = 0; a < m_Active.Count; a++)
                {
                    EnemyBrain living = m_Active[a];
                    if (living != null && living.IsAlive && m_EnemyWaves.TryGetValue(living, out int waveIndex) && waveIndex == drip.Index) alive++;
                }

                int total = alive + drip.PendingCount();
                m_LivingWaveEnemies[drip.Index] = total;

                if (total > 0) continue;

                m_Drips.RemoveAt(i);
                WaveCleared?.Invoke(drip.Index);
            }
        }

        private bool SpawnWave(int index)
        {
            if (waves == null || index < 0 || index >= waves.Count) return false;

            if (!m_StartedWaves.Add(index)) return false;
            WaveIndex = index;
            EnemyWave wave = waves[index];
            if (wave == null) return true;

            WaveDrip drip = new WaveDrip
            {
                Index = index,
                ClusterSize = Mathf.Max(0, wave.ClusterSize),
                Interval = Mathf.Max(0f, wave.ClusterInterval),
            };

            if (wave.Spawns != null)
            {
                for (int i = 0; i < wave.Spawns.Count; i++)
                {
                    EnemyWaveSpawn spawn = wave.Spawns[i];
                    if (spawn == null || spawn.Enemy == null) continue;

                    drip.Groups.Add(new PendingGroup
                    {
                        Spawn = spawn,
                        Zone = PickZone(spawn.ZoneId),
                        Remaining = Mathf.Max(1, spawn.Count),
                    });
                }
            }

            // Đếm trước toàn bộ quái của đợt (kể cả cụm chưa ra) để cửa phía sau chỉ mở khi
            // đã dọn sạch cả đợt, và để cụm bị trần chặn nằm lại hàng đợi thay vì biến mất.
            m_LivingWaveEnemies[index] = wave.TotalCount;

            m_Drips.Add(drip);
            ReleaseCluster(drip);

            WaveStarted?.Invoke(index, wave);
            foreach (StageWaveGate gate in m_WaveGates.Values) gate.PublishState();

            if (wave.TotalCount == 0) WaveCleared?.Invoke(index);

            if (logEvents)
            {
                Debug.Log($"[EnemySpawner] Đợt {index + 1}/{TotalWaves} '{wave.Label}' - {wave.TotalCount} quái tại {m_Timeline.Elapsed:0.0}s (cụm {Mathf.Max(1, drip.ClusterSize)} con / {drip.Interval:0.0}s)");
            }
            return true;
        }

        private SpawnZone PickZone(string zoneId)
        {
            if (spawnZones == null || spawnZones.Count == 0) return null;

            SpawnZone fallback = null;
            int matchCount = 0;
            for (int i = 0; i < spawnZones.Count; i++)
            {
                SpawnZone zone = spawnZones[i];
                if (zone == null) continue;
                if (fallback == null) fallback = zone;
                if (zone.Matches(zoneId)) matchCount++;
            }

            if (matchCount == 0) return fallback;

            int pick = UnityEngine.Random.Range(0, matchCount);
            for (int i = 0; i < spawnZones.Count; i++)
            {
                SpawnZone zone = spawnZones[i];
                if (zone == null || !zone.Matches(zoneId)) continue;
                if (pick-- == 0) return zone;
            }
            return fallback;
        }

        /// <summary>Tao truoc object de luc vao man khong bi giat (khong bat buoc).</summary>
        public void Prewarm(EnemyBrain prefab, int count)
        {
            if (prefab == null || count <= 0) return;
            Stack<EnemyBrain> pool = GetPool(prefab);
            for (int i = 0; i < count; i++)
            {
                EnemyBrain instance = Instantiate(prefab, container);
                instance.name = prefab.name + "_pooled";
                instance.gameObject.SetActive(false);
                m_SourcePrefabs[instance] = prefab;
                pool.Push(instance);
            }
        }

        /// <summary>
        /// Sinh 1 quai. Tra ve null neu khong con cho (IsFull) hoac prefab rong.
        /// </summary>
        public EnemyBrain Spawn(EnemyBrain prefab, Vector2 position, float speedMultiplier = 1f)
        {
            if (prefab == null)
            {
                Debug.LogWarning("[EnemySpawner] Prefab rong, khong spawn duoc.", this);
                return null;
            }

            if (IsFull)
            {
                if (logEvents) Debug.Log($"[EnemySpawner] Da dat gioi han {maxAlive} quai, bo qua lan spawn nay.");
                return null;
            }

            // Client trong phiên mạng không tự spawn quái; host spawn qua NGO.
            if (IronWasteland.Tanks.TankBrain.NetworkSessionActive &&
                Unity.Netcode.NetworkManager.Singleton != null &&
                !Unity.Netcode.NetworkManager.Singleton.IsServer)
            {
                return null;
            }

            // BAY QUAN TRONG: phai Clone() chi so truoc khi chinh.
            // Dung chung instance se lam HP/ATK bi nhan don qua tung lan spawn.
            EnemyStats stats = prefab.Stats != null ? prefab.Stats.Clone() : new EnemyStats();
            stats.MoveSpeed *= Mathf.Max(0.01f, speedMultiplier);
            if (coopMode || IronWasteland.Tanks.TankBrain.NetworkSessionActive || IronWasteland.UI.CoopEntry.IsCoop)
            {
                stats.MaxHealth *= 2f;
            }

            EnemyBrain enemy;
            if (IronWasteland.Tanks.TankBrain.NetworkSessionActive && IronWasteland.Net.NetSpawnService.Instance != null)
            {
                enemy = IronWasteland.Net.NetSpawnService.Instance.SpawnEnemy(prefab, position, stats);
                if (enemy == null) return null;
            }
            else
            {
                enemy = TakeFromPool(prefab);
                if (enemy == null)
                {
                    enemy = Instantiate(prefab, position, Quaternion.identity, container);
                    enemy.name = prefab.name + "_spawned";
                }

                enemy.transform.SetPositionAndRotation(position, Quaternion.identity);
                if (!enemy.gameObject.activeSelf) enemy.gameObject.SetActive(true);
                enemy.Initialize(stats);
            }

            m_SourcePrefabs[enemy] = prefab;
            TrackDeath(enemy);
            m_Active.Add(enemy);

            EnemySpawned?.Invoke(enemy);
            if (logEvents) Debug.Log($"[EnemySpawner] +{enemy.DisplayName} tai {position} (song {m_Active.Count}/{maxAlive})");
            return enemy;
        }

        /// <summary>Thu hoi thu cong (dung khi chuyen man hoac test).</summary>
        public void Despawn(EnemyBrain enemy)
        {
            if (enemy == null) return;
            ReturnToPool(enemy);
        }

        /// <summary>Thu hoi toan bo quai dang song.</summary>
        public void DespawnAll()
        {
            m_Drips.Clear();
            for (int i = m_Active.Count - 1; i >= 0; i--)
            {
                EnemyBrain enemy = m_Active[i];
                if (enemy != null) ReturnToPool(enemy);
            }
            m_Active.Clear();
        }

        private void OnDisable()
        {
            DespawnAll();
        }

        private Stack<EnemyBrain> GetPool(EnemyBrain prefab)
        {
            if (!m_Pools.TryGetValue(prefab, out Stack<EnemyBrain> pool))
            {
                pool = new Stack<EnemyBrain>();
                m_Pools[prefab] = pool;
            }
            return pool;
        }

        private EnemyBrain TakeFromPool(EnemyBrain prefab)
        {
            if (!m_Pools.TryGetValue(prefab, out Stack<EnemyBrain> pool)) return null;
            while (pool.Count > 0)
            {
                EnemyBrain candidate = pool.Pop();
                // Object da bi Destroy() o noi khac se so sanh bang null (Unity null gia).
                if (candidate != null) return candidate;
            }
            return null;
        }

        private void TrackDeath(EnemyBrain enemy)
        {
            if (m_DeathHandlers.ContainsKey(enemy)) return;

            Action handler = null;
            handler = () => HandleDeath(enemy);
            m_DeathHandlers[enemy] = handler;
            enemy.OnDeathEvent += handler;
        }

        private void UntrackDeath(EnemyBrain enemy)
        {
            if (!m_DeathHandlers.TryGetValue(enemy, out Action handler)) return;
            if (enemy != null) enemy.OnDeathEvent -= handler;
            m_DeathHandlers.Remove(enemy);
        }

        private void HandleDeath(EnemyBrain enemy)
        {
            // EnemyBrain.OnDeathEvent khong co tham so nen handler duoc tao theo tung instance.
            if (enemy == null) return;
            bool fromWave = m_EnemyWaves.Remove(enemy, out int index);
            EnemyDied?.Invoke(enemy);
            ReturnToPool(enemy);
            if (fromWave && m_LivingWaveEnemies.TryGetValue(index, out int remaining))
            {
                m_LivingWaveEnemies[index] = remaining - 1;
                if (remaining == 1) WaveCleared?.Invoke(index);
            }
        }

        private void ReturnToPool(EnemyBrain enemy)
        {
            m_EnemyWaves.Remove(enemy);
            m_Active.Remove(enemy);
            UntrackDeath(enemy);

            if (IronWasteland.Tanks.TankBrain.NetworkSessionActive)
            {
                m_SourcePrefabs.Remove(enemy);
                if (enemy != null)
                {
                    IronWasteland.Net.NetEntity.Despawn(enemy.gameObject);
                }
                return;
            }

            if (enemy == null)
            {
                m_SourcePrefabs.Remove(enemy);
                return;
            }

            if (m_SourcePrefabs.TryGetValue(enemy, out EnemyBrain prefab) && prefab != null)
            {
                enemy.transform.SetParent(container, false);
                enemy.gameObject.SetActive(false);
                GetPool(prefab).Push(enemy);
            }
            m_SourcePrefabs.Remove(enemy);

            if (logEvents) Debug.Log($"[EnemySpawner] -{enemy.name} (con {m_Active.Count})");
        }
    }
}
