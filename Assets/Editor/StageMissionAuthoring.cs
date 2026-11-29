using System.Collections.Generic;
using System.Linq;
using IronWasteland.Enemies;
using IronWasteland.Stages;
using IronWasteland.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronWasteland.EditorTools
{
    /// <summary>
    /// Dựng dữ liệu 9 ải đúng theo đặc tả docs/ManChoi.md.
    ///
    /// Trước đây mỗi scene chỉ có 1 đợt quái mở màn kèm 1 boss "trưng bày" của ải khác,
    /// nên 1-1/1-4/2-1 không thể thắng. Tool này ghi lại đúng số đợt, thành phần từng đợt,
    /// điều kiện thắng, thời lượng và boss của từng ải vào scene tương ứng.
    ///
    /// Chạy: menu "Iron Wasteland/Stages/Dựng dữ liệu 9 màn theo ManChoi".
    /// </summary>
    public static class StageMissionAuthoring
    {
        private const string SceneFolder = "Assets/Scenes";
        private const string EnemyFolder = "Assets/Prefabs/Enemies";

        private static readonly string[] BossPrefabs =
        {
            "Assets/Prefabs/Enemies/BongMaTuDia/BongMaTuDia.prefab",
            "Assets/Prefabs/Enemies/SeauBearus/SEAUBEARUS.prefab",
            "Assets/Prefabs/Enemies/TuThanNguyenTo/TuThanNguyenTo.prefab",
            "Assets/Prefabs/Enemies/The2Face/The2Face.prefab",
            "Assets/Prefabs/Enemies/D1onk/TruongQuanNgucD1ONK .prefab",
        };

        /// <summary>Thêm DestructibleTarget id="boss" cho 5 prefab boss để ải boss đếm được mục tiêu.</summary>
        [MenuItem("Iron Wasteland/Stages/Gắn mục tiêu boss cho 5 prefab")]
        public static void MarkBossPrefabs()
        {
            foreach (string path in BossPrefabs)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                if (contents == null)
                {
                    Debug.LogError($"[StageMissionAuthoring] Không mở được prefab {path}");
                    continue;
                }

                DestructibleTarget target = contents.GetComponent<DestructibleTarget>();
                if (target == null) target = contents.AddComponent<DestructibleTarget>();
                SerializedObject so = new SerializedObject(target);
                so.FindProperty("targetId").stringValue = "boss";
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, path);
                PrefabUtility.UnloadPrefabContents(contents);
                Debug.Log($"[StageMissionAuthoring] Đã gắn mục tiêu boss: {path}");
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>Một dòng bảng cân bằng quái thường (đã chốt với người dùng).</summary>
        private sealed class TrashBalance
        {
            public string Prefab;
            public float Hp;
            public float Defense;
            public float Attack;

            /// <summary>Tốc độ di chuyển (thang thô, /100 ra m/s) sau khi giảm 25%.</summary>
            public float MoveSpeed;
        }

        /// <summary>
        /// Bảng cân bằng hạ độ khó: HP ×0,3, giáp về 0–10, sát thương −25%.
        /// Không đụng boss và công trình 1.500 HP.
        /// </summary>
        private static readonly TrashBalance[] TrashBalanceTable =
        {
            new TrashBalance { Prefab = "KySinhThienThach",   Hp = 30f,  Defense = 0f,  Attack = 112f, MoveSpeed = 450f },
            new TrashBalance { Prefab = "KIenLuaKhongLo",     Hp = 130f, Defense = 9f,  Attack = 97f,  MoveSpeed = 412f },
            new TrashBalance { Prefab = "XenNuoc",            Hp = 110f, Defense = 7f,  Attack = 112f, MoveSpeed = 450f },
            new TrashBalance { Prefab = "QuaiVatDamLay",      Hp = 115f, Defense = 10f, Attack = 135f, MoveSpeed = 412f },
            new TrashBalance { Prefab = "XaThuTinhThe",       Hp = 60f,  Defense = 8f,  Attack = 56f,  MoveSpeed = 375f },
            new TrashBalance { Prefab = "QuaiVatTinhThach",   Hp = 66f,  Defense = 5f,  Attack = 37f,  MoveSpeed = 375f },
            new TrashBalance { Prefab = "TinhLinhNghiaDia",   Hp = 75f,  Defense = 3f,  Attack = 26f,  MoveSpeed = 300f },
            new TrashBalance { Prefab = "SaoDen",             Hp = 135f, Defense = 6f,  Attack = 124f, MoveSpeed = 0f },
            new TrashBalance { Prefab = "NamDocGaiThach",     Hp = 115f, Defense = 8f,  Attack = 82f,  MoveSpeed = 0f },
            new TrashBalance { Prefab = "TinhLinhSamSetNho",  Hp = 78f,  Defense = 3f,  Attack = 127f, MoveSpeed = 338f },
            new TrashBalance { Prefab = "MatTrangDen",        Hp = 80f,  Defense = 10f, Attack = 11f,  MoveSpeed = 375f },
            new TrashBalance { Prefab = "MatTroiDo",          Hp = 216f, Defense = 12f, Attack = 180f, MoveSpeed = 94f },
        };

        [MenuItem("Iron Wasteland/Stages/Hạ độ khó quái thường (12 prefab)")]
        public static void RebalanceTrashEnemies()
        {
            int changed = 0;
            foreach (TrashBalance balance in TrashBalanceTable)
            {
                string path = $"{EnemyFolder}/Normal/{balance.Prefab}.prefab";
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                if (contents == null)
                {
                    Debug.LogError($"[StageMissionAuthoring] Không mở được prefab {path}");
                    continue;
                }

                try
                {
                    EnemyBrain brain = contents.GetComponent<EnemyBrain>();
                    if (brain == null)
                    {
                        Debug.LogError($"[StageMissionAuthoring] {balance.Prefab}: thiếu EnemyBrain");
                        continue;
                    }

                    SerializedObject so = new SerializedObject(brain);
                    SerializedProperty stats = so.FindProperty("stats");
                    if (stats == null)
                    {
                        Debug.LogError($"[StageMissionAuthoring] {balance.Prefab}: EnemyBrain không có field 'stats'");
                        continue;
                    }

                    stats.FindPropertyRelative("MaxHealth").floatValue = balance.Hp;
                    stats.FindPropertyRelative("Defense").floatValue = balance.Defense;
                    stats.FindPropertyRelative("Attack").floatValue = balance.Attack;

                    // Giảm 25% tốc độ để người chơi có thời gian xử lý từng cụm quái.
                    stats.FindPropertyRelative("MoveSpeed").floatValue = balance.MoveSpeed;
                    so.ApplyModifiedPropertiesWithoutUndo();

                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    changed++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[StageMissionAuthoring] Đã cân bằng lại {changed}/{TrashBalanceTable.Length} prefab quái thường.");
        }

        [MenuItem("Iron Wasteland/Stages/Dựng dữ liệu 9 màn theo ManChoi")]
        public static void AuthorAll()
        {
            MarkBossPrefabs();
            RebalanceTrashEnemies();

            int written = 0;
            foreach (StagePlan plan in Plans())
            {
                if (Author(plan)) written++;
            }

            FixFinalBoss();
            EnsureTerrainActive();
            HardenStructures();
            FixStageTexts();

            AssetDatabase.SaveAssets();
            Debug.Log($"[StageMissionAuthoring] Đã dựng dữ liệu {written} ải.");
        }

        /// <summary>
        /// 1-1, 1-2, 1-3, 1-4 và 2-1 lưu scene với root "Terrain" đang tắt: toàn bộ địa hình
        /// (collider dùng cho va chạm, dò đường và cửa chặn wave) nằm dưới root đó nên ở runtime
        /// không có vật cản nào và cửa không bao giờ kích hoạt. Bật lại root này.
        /// </summary>
        [MenuItem("Iron Wasteland/Stages/Bật lại root Terrain cho 9 scene")]
        public static void EnsureTerrainActive()
        {
            foreach (StagePlan plan in Plans())
            {
                Scene scene = EditorSceneManager.OpenScene($"{SceneFolder}/Stage_{plan.Code}.unity", OpenSceneMode.Single);
                GameObject terrain = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "Terrain");
                if (terrain == null || terrain.activeSelf) continue;

                terrain.SetActive(true);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[StageMissionAuthoring] {plan.Code}: bật lại root Terrain (đang tắt trong scene đã lưu).");
            }
        }

        /// <summary>
        /// 2-5 đang đặt một Quái Vật Thạch Anh gắn BossTag làm "Boss_D1ONK", nên hạ nó
        /// không phải là hạ Trưởng Quản Ngục. Thay bằng đúng prefab D1ONK tại chỗ.
        /// </summary>
        private static void FixFinalBoss()
        {
            Scene scene = EditorSceneManager.OpenScene($"{SceneFolder}/Stage_2_5.unity", OpenSceneMode.Single);
            GameObject old = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "Boss_D1ONK");
            if (old == null) return;

            EnemyBrain prefab = AssetDatabase.LoadAssetAtPath<EnemyBrain>(BossPrefabs[4]);
            if (prefab == null)
            {
                Debug.LogError("[StageMissionAuthoring] Không mở được prefab D1ONK");
                return;
            }

            if (old.GetComponent<EnemyBrain>() != null && old.GetComponent<EnemyBrain>().GetType() == prefab.GetType())
            {
                Debug.Log("[StageMissionAuthoring] 2-5 đã dùng đúng prefab D1ONK.");
                return;
            }

            Vector3 position = old.transform.position;
            Object.DestroyImmediate(old);

            GameObject boss = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, scene);
            boss.name = "Boss_D1ONK";
            boss.transform.position = position;
            if (boss.GetComponent<BossTag>() == null) boss.AddComponent<BossTag>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[StageMissionAuthoring] 2-5: đã thay boss giả bằng Trưởng Quản Ngục D1ONK.");
        }

        private static bool Author(StagePlan plan)
        {
            string path = $"{SceneFolder}/Stage_{plan.Code}.unity";
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[StageMissionAuthoring] Không mở được scene {path}");
                return false;
            }

            StageDirector director = FindInScene<StageDirector>(scene);
            EnemySpawner spawner = FindInScene<EnemySpawner>(scene);
            if (director == null || spawner == null)
            {
                Debug.LogError($"[StageMissionAuthoring] {plan.Code}: thiếu StageDirector hoặc EnemySpawner");
                return false;
            }

            List<SpawnZone> zones = ZoneList(scene, plan.AddNorthZones);
            WriteWaves(plan, spawner, zones);
            WriteObjectives(plan, director);
            WriteEscorts(plan, scene);
            WriteSpawnCap(plan, spawner);

            if (plan.Code == "2_4") RemoveSceneBosses(scene, "Boss_TuThanNguyenTo", "Boss_The2Face");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[StageMissionAuthoring] {plan.Code}: {plan.Waves.Length} đợt, {plan.Objectives.Length} mục tiêu.");
            return true;
        }

        private static List<SpawnZone> ZoneList(Scene scene, bool ensureNorthZones)
        {
            List<SpawnZone> zones = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<SpawnZone>(true))
                .Where(zone => zone != null)
                .ToList();

            if (!ensureNorthZones) return zones;

            // 1-4 trước đây chỉ có vùng nam, trong khi đợt sau cửa phải sinh ở vùng bắc.
            if (zones.All(zone => zone.ZoneId != "Khu2_A")) zones.Add(CreateZone(scene, "SpawnZone_Khu2_A", "Khu2_A", new Vector2(-10.5f, 38f), 3.5f));
            if (zones.All(zone => zone.ZoneId != "Khu2_B")) zones.Add(CreateZone(scene, "SpawnZone_Khu2_B", "Khu2_B", new Vector2(10.5f, 38f), 3.5f));
            return zones;
        }

        private static SpawnZone CreateZone(Scene scene, string name, string zoneId, Vector2 position, float radius)
        {
            GameObject go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = position;

            SpawnZone zone = go.AddComponent<SpawnZone>();
            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("zoneId").stringValue = zoneId;
            so.FindProperty("radius").floatValue = radius;
            so.ApplyModifiedPropertiesWithoutUndo();
            return zone;
        }

        /// <summary>
        /// Trần số quái sống cùng lúc. Hạ xuống để sân không bị dội cả đợt một lúc; quái vượt
        /// trần sẽ chờ chứ không bị bỏ (xem ClusterSize/ClusterInterval của EnemyWave).
        /// </summary>
        private static void WriteSpawnCap(StagePlan plan, EnemySpawner spawner)
        {
            if (plan.MaxAlive <= 0) return;

            SerializedObject so = new SerializedObject(spawner);
            so.FindProperty("maxAlive").intValue = plan.MaxAlive;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spawner);
        }

        private static void WriteWaves(StagePlan plan, EnemySpawner spawner, List<SpawnZone> zones)
        {
            List<EnemyWave> waves = new List<EnemyWave>(plan.Waves.Length);
            foreach (WavePlan wavePlan in plan.Waves)
            {
                EnemyWave wave = new EnemyWave
                {
                    Label = wavePlan.Label,
                    StartTime = wavePlan.StartTime,
                    StartAfterTargetDestroyed = wavePlan.AfterTarget ?? string.Empty,
                    ClusterSize = wavePlan.ClusterSize,
                    ClusterInterval = wavePlan.ClusterInterval,
                };

                if (!string.IsNullOrEmpty(wavePlan.RadarId))
                    wave.StartRadar = FindRadar(spawner, wavePlan.RadarId);

                foreach (SpawnPlan spawnPlan in wavePlan.Spawns)
                {
                    EnemyBrain prefab = LoadEnemy(spawnPlan.Enemy);
                    if (prefab == null)
                    {
                        Debug.LogError($"[StageMissionAuthoring] {plan.Code}: không thấy prefab quái '{spawnPlan.Enemy}'");
                        continue;
                    }

                    wave.Spawns.Add(new EnemyWaveSpawn
                    {
                        Enemy = prefab,
                        Count = spawnPlan.Count,
                        ZoneId = spawnPlan.Zone ?? string.Empty,
                    });
                }

                waves.Add(wave);
            }

            spawner.ConfigureDesign(waves, zones);
            EditorUtility.SetDirty(spawner);
        }

        private static RadarStation FindRadar(EnemySpawner spawner, string radarId)
        {
            Scene scene = spawner.gameObject.scene;
            return scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RadarStation>(true))
                .FirstOrDefault(radar => radar != null && radar.gameObject.name == radarId);
        }

        private static void WriteObjectives(StagePlan plan, StageDirector director)
        {
            SerializedObject so = new SerializedObject(director);
            SerializedProperty objectives = so.FindProperty("objectives");
            objectives.arraySize = plan.Objectives.Length;

            for (int i = 0; i < plan.Objectives.Length; i++)
            {
                ObjectivePlan spec = plan.Objectives[i];
                SerializedProperty element = objectives.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Type").enumValueIndex = (int)spec.Type;
                element.FindPropertyRelative("Count").intValue = spec.Count;
                element.FindPropertyRelative("Duration").floatValue = spec.Duration;
                element.FindPropertyRelative("Distance").floatValue = spec.Distance;
                element.FindPropertyRelative("TargetId").stringValue = spec.TargetId;
            }

            so.FindProperty("killTarget").intValue = plan.KillTarget;
            so.FindProperty("timeLimitSeconds").floatValue = plan.TimeLimit;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);
        }

        private static void WriteEscorts(StagePlan plan, Scene scene)
        {
            if (plan.Escorts == null) return;

            List<EscortVehicle> vehicles = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<EscortVehicle>(true))
                .Where(vehicle => vehicle != null)
                .ToList();

            foreach (EscortPlan escortPlan in plan.Escorts)
            {
                EscortVehicle vehicle = vehicles.FirstOrDefault(v => v.EscortId == escortPlan.Id);
                if (vehicle == null)
                {
                    Debug.LogError($"[StageMissionAuthoring] {plan.Code}: không thấy xe hộ tống '{escortPlan.Id}'");
                    continue;
                }

                SerializedObject so = new SerializedObject(vehicle);
                so.FindProperty("maxHealth").floatValue = escortPlan.MaxHealth;
                so.FindProperty("currentHealth").floatValue = escortPlan.MaxHealth;
                so.FindProperty("speed").floatValue = escortPlan.Speed;

                SerializedProperty waypoints = so.FindProperty("waypoints");
                waypoints.arraySize = escortPlan.Waypoints.Length;
                for (int i = 0; i < escortPlan.Waypoints.Length; i++)
                    waypoints.GetArrayElementAtIndex(i).vector2Value = escortPlan.Waypoints[i];

                if (!string.IsNullOrEmpty(escortPlan.RadarId))
                    so.FindProperty("startRadar").objectReferenceValue = FindRadarObject(scene, escortPlan.RadarId);

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(vehicle);
            }
        }

        private static RadarStation FindRadarObject(Scene scene, string radarId)
        {
            return scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RadarStation>(true))
                .FirstOrDefault(radar => radar != null && radar.gameObject.name == radarId);
        }

        private static void RemoveSceneBosses(Scene scene, params string[] names)
        {
            foreach (string name in names)
            {
                GameObject boss = scene.GetRootGameObjects().FirstOrDefault(root => root.name == name);
                if (boss != null) Object.DestroyImmediate(boss);
            }
        }

        private static EnemyBrain LoadEnemy(string name)
        {
            string[] guids = AssetDatabase.FindAssets($"{name} t:Prefab", new[] { EnemyFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != name) continue;
                EnemyBrain brain = AssetDatabase.LoadAssetAtPath<EnemyBrain>(path);
                if (brain != null) return brain;
            }
            return null;
        }

        /// <summary>
        /// Cụm Nấm Mẹ (2-2) và Trụ Điện Trường (2-3) hiện là bản sao quái thường nên chỉ có
        /// ~400 HP và đi lang thang. Đặc tả: mỗi công trình 1.500 HP, 30 giáp và đứng yên
        /// (chỉ quái canh gác mới di chuyển).
        /// </summary>
        [MenuItem("Iron Wasteland/Stages/Chỉnh HP và giáp cho Cụm Nấm Mẹ / Trụ Điện Trường")]
        public static void HardenStructures()
        {
            SetStructureStats("2_2", "CumNamMe_");
            SetStructureStats("2_3", "TruDienTruong_");
        }

        private static void SetStructureStats(string code, string namePrefix)
        {
            Scene scene = EditorSceneManager.OpenScene($"{SceneFolder}/Stage_{code}.unity", OpenSceneMode.Single);
            int changed = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.name.StartsWith(namePrefix)) continue;
                EnemyBrain brain = root.GetComponent<EnemyBrain>();
                if (brain == null) continue;

                SerializedObject so = new SerializedObject(brain);
                so.FindProperty("stats.MaxHealth").floatValue = 1500f;
                so.FindProperty("stats.Defense").floatValue = 30f;
                so.FindProperty("stats.MoveSpeed").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(brain);

                if (namePrefix == "CumNamMe_") EnsureNestSpawner(root);
                changed++;
            }

            if (changed == 0) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[StageMissionAuthoring] {code}: đặt 1.500 HP / 30 giáp / đứng yên cho {changed} công trình '{namePrefix}'.");
        }

        private static void EnsureNestSpawner(GameObject nest)
        {
            NestSpawner nestSpawner = nest.GetComponent<NestSpawner>();
            if (nestSpawner == null) nestSpawner = nest.AddComponent<NestSpawner>();

            EnemyBrain prefab = AssetDatabase.LoadAssetAtPath<EnemyBrain>("Assets/Prefabs/Enemies/Normal/NamDocGaiThach.prefab");
            if (prefab == null)
            {
                Debug.LogError("[StageMissionAuthoring] Không thấy prefab Nấm Độc Gai Thạch để Cụm Nấm Mẹ sinh thêm.");
                return;
            }

            SerializedObject so = new SerializedObject(nestSpawner);
            so.FindProperty("spawnPrefab").objectReferenceValue = prefab;
            so.FindProperty("interval").floatValue = 8f;
            so.FindProperty("countPerTick").intValue = 1;
            so.FindProperty("radius").floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(nestSpawner);
        }

        /// <summary>
        /// Đồng bộ tên ải và mô tả điều kiện thắng với docs/ManChoi.md (asset StageDefinition
        /// và bản sao trong StageSelect.unity đang lệch: 1-2 ghi "diệt 40 quái &amp; 1 Boss",
        /// 1-3 ghi "30m", 2-4 ghi "Boss Hắc Nguyệt", 2-5 ghi "Chiến Hạm Khải Huyền"...).
        /// </summary>
        [MenuItem("Iron Wasteland/Stages/Đồng bộ tên ải và điều kiện thắng")]
        public static void FixStageTexts()
        {
            foreach (StageText text in Texts())
            {
                StageDefinition definition = AssetDatabase.LoadAssetAtPath<StageDefinition>($"Assets/Data/Stages/Stage_{text.Code}.asset");
                if (definition == null)
                {
                    Debug.LogError($"[StageMissionAuthoring] Không thấy asset Stage_{text.Code}");
                    continue;
                }

                SerializedObject so = new SerializedObject(definition);
                so.FindProperty("stageName").stringValue = text.Name;
                so.FindProperty("winConditionDescription").stringValue = text.WinCondition;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(definition);
            }

            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/StageSelect.unity", OpenSceneMode.Single);
            StageSelectController controller = FindInScene<StageSelectController>(scene);
            if (controller == null)
            {
                Debug.LogError("[StageMissionAuthoring] StageSelect.unity: không thấy StageSelectController");
                return;
            }

            SerializedObject catalog = new SerializedObject(controller);
            SerializedProperty stages = catalog.FindProperty("m_Stages");
            for (int i = 0; i < stages.arraySize; i++)
            {
                SerializedProperty entry = stages.GetArrayElementAtIndex(i);
                string code = entry.FindPropertyRelative("Code").stringValue;
                StageText text = Texts().FirstOrDefault(candidate => candidate.Code == code);
                if (text == null) continue;

                entry.FindPropertyRelative("Name").stringValue = text.Name.ToUpperInvariant();
                entry.FindPropertyRelative("Objective").stringValue = text.Objective;
            }

            catalog.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[StageMissionAuthoring] Đã đồng bộ tên ải và điều kiện thắng theo ManChoi.md.");
        }

        private static StageText[] Texts() => new[]
        {
            new StageText("1_1", "Sương Mù Tím", "Tiêu diệt 40 quái", "Tiêu diệt 40 quái vật"),
            new StageText("1_2", "Hang Đá Gai", "Sinh tồn 100 giây", "Sinh tồn trong 100 giây"),
            new StageText("1_3", "Dấu Vết Tù Binh", "Kích hoạt 2 radar & hộ tống Mones 150 m",
                "Kích hoạt 2 Trạm Radar và hộ tống xe Mones đi 150 m"),
            new StageText("1_4", "Vòng Xoáy Không Gian", "Hạ Bóng Ma Tử Địa và SeauBearus",
                "Lần lượt đánh bại Bóng Ma Tử Địa và SeauBearus"),
            new StageText("2_1", "Vành Đai Bão Lửa", "Tiêu diệt 50 quái", "Tiêu diệt 50 quái vật"),
            new StageText("2_2", "Đầm Lầy Độc Khí & Bão Điện", "Phá 4 Cụm Nấm Mẹ & sinh tồn 120 giây",
                "Phá hủy 4 Cụm Nấm Mẹ và sinh tồn trong 120 giây"),
            new StageText("2_3", "Đột Kích Tiền Đồn", "Phá 3 Trụ Điện Trường, bảo vệ Xe Phá Thành",
                "Bảo vệ Xe Phá Thành để phá 3 Trụ Điện Trường"),
            new StageText("2_4", "Phi Thuyền Hai Mặt & Pháo Đài Hira", "Hạ Tử Thần Nguyên Tố và The2Face",
                "Lần lượt đánh bại Tử Thần Nguyên Tố và The2Face"),
            new StageText("2_5", "Chiến Hạm D1ONK", "Hạ Trưởng Quản Ngục D1onk",
                "Đánh bại Trưởng Quản Ngục D1onk để giải cứu liên minh tù binh và kết thúc chiến dịch"),
        };

        private sealed class StageText
        {
            public readonly string Code;
            public readonly string Name;
            public readonly string Objective;
            public readonly string WinCondition;

            public StageText(string code, string name, string objective, string winCondition)
            {
                Code = code;
                Name = name;
                Objective = objective;
                WinCondition = winCondition;
            }
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .FirstOrDefault(component => component != null);
        }

        #region Bảng dữ liệu theo docs/ManChoi.md

        private sealed class SpawnPlan
        {
            public string Enemy;
            public int Count = 1;
            public string Zone = string.Empty;
        }

        private sealed class WavePlan
        {
            public string Label = "Đợt";
            public float StartTime;
            public string RadarId = string.Empty;
            public string AfterTarget = string.Empty;
            public int ClusterSize = 5;
            public float ClusterInterval = 4f;
            public SpawnPlan[] Spawns = new SpawnPlan[0];
        }

        private sealed class ObjectivePlan
        {
            public StageObjectiveType Type;
            public int Count = 1;
            public float Duration;
            public float Distance;
            public string TargetId = string.Empty;
        }

        private sealed class EscortPlan
        {
            public string Id = string.Empty;
            public float MaxHealth = 2000f;
            public float Speed = 2f;
            public Vector2[] Waypoints = new Vector2[0];
            public string RadarId = string.Empty;
        }

        private sealed class StagePlan
        {
            public string Code = "1_1";
            public int KillTarget;
            public float TimeLimit = 120f;
            public int MaxAlive;
            public bool AddNorthZones;
            public ObjectivePlan[] Objectives = new ObjectivePlan[0];
            public WavePlan[] Waves = new WavePlan[0];
            public EscortPlan[] Escorts;
        }

        private static SpawnPlan Spawn(string enemy, int count, string zone = "") =>
            new SpawnPlan { Enemy = enemy, Count = count, Zone = zone };

        private static WavePlan Wave(string label, float startTime, params SpawnPlan[] spawns) =>
            new WavePlan { Label = label, StartTime = startTime, Spawns = spawns };

        private static WavePlan AfterBoss(string label, float delay, params SpawnPlan[] spawns) =>
            new WavePlan { Label = label, StartTime = delay, AfterTarget = "boss", Spawns = spawns };

        /// <summary>Đợt chỉ nổ sau khi trạm radar được kích hoạt, trễ <paramref name="delay"/> giây.</summary>
        private static WavePlan OnRadar(string label, float delay, string radarId, params SpawnPlan[] spawns) =>
            new WavePlan { Label = label, StartTime = delay, RadarId = radarId, Spawns = spawns };

        private static ObjectivePlan Eliminate(int count) =>
            new ObjectivePlan { Type = StageObjectiveType.Eliminate, Count = count };

        private static ObjectivePlan Survive(float duration) =>
            new ObjectivePlan { Type = StageObjectiveType.Survive, Count = 1, Duration = duration };

        private static ObjectivePlan DestroyTargets(string targetId, int count) =>
            new ObjectivePlan { Type = StageObjectiveType.DestroyTargets, Count = count, TargetId = targetId };

        private static ObjectivePlan Escort(string targetId, float distance) =>
            new ObjectivePlan { Type = StageObjectiveType.Escort, Count = 1, Distance = distance, TargetId = targetId };

        private static ObjectivePlan Radar(int count) =>
            new ObjectivePlan { Type = StageObjectiveType.Radar, Count = count };

        private static IEnumerable<StagePlan> Plans()
        {
            // 1-1 Sương Mù Tím — diệt 40, 3 đợt (15 / 15+5 / 10).
            yield return new StagePlan
            {
                Code = "1_1",
                KillTarget = 40,
                TimeLimit = 135f,
                MaxAlive = 16,
                Objectives = new[] { Eliminate(40) },
                Waves = new[]
                {
                    Wave("Đợt 1 - Ký sinh thiên thạch", 0f, Spawn("KySinhThienThach", 15, "Khu1")),
                    Wave("Đợt 2 - Ký sinh và Mặt Trăng Đen", 0f,
                        Spawn("KySinhThienThach", 15, "Khu2"), Spawn("MatTrangDen", 5, "Khu2")),
                    Wave("Đợt 3 - Ký sinh còn lại", 30f, Spawn("KySinhThienThach", 10, "Khu2")),
                },
            };

            // 1-2 Hang Đá Gai — sinh tồn 100 giây, 3 giai đoạn theo mốc 0/40/70.
            yield return new StagePlan
            {
                Code = "1_2",
                KillTarget = 0,
                TimeLimit = 100f,
                MaxAlive = 16,
                Objectives = new[] { Survive(100f) },
                Waves = new[]
                {
                    Wave("0-40s - Ký sinh tràn hai vách đá", 0f,
                        Spawn("KySinhThienThach", 10, "A"), Spawn("KySinhThienThach", 10, "B")),
                    Wave("40-70s - Xạ Thủ Tinh Thể", 40f,
                        Spawn("XaThuTinhThe", 6, "A"), Spawn("KySinhThienThach", 10, "B")),
                    Wave("70-100s - Thạch Anh và Tinh Linh", 70f,
                        Spawn("QuaiVatTinhThach", 6, "A"), Spawn("TinhLinhNghiaDia", 6, "B")),
                },
            };

            // 1-3 Dấu Vết Tù Binh — 2 radar + hộ tống 150 m, trạm 1, 3 đợt phục kích, trạm 2.
            yield return new StagePlan
            {
                Code = "1_3",
                KillTarget = 0,
                TimeLimit = 180f,
                MaxAlive = 16,
                Objectives = new[] { Radar(2), Escort("mones", 150f) },
                Waves = new[]
                {
                    Wave("Trạm 1 - canh gác", 0f,
                        Spawn("KySinhThienThach", 12, "A"), Spawn("XaThuTinhThe", 4, "B")),
                    // Ba đợt phục kích và Trạm 2 bám theo xe Mones: chỉ nổ sau khi bật Radar_1
                    // (lúc đó xe mới lăn bánh), nên không dồn cục khi người chơi dọn trạm 1 chậm.
                    OnRadar("Phục kích 1", 0f, "Radar_1",
                        Spawn("MatTrangDen", 6, "Khu2_A"), Spawn("QuaiVatTinhThach", 8, "Khu2_B")),
                    OnRadar("Phục kích 2", 20f, "Radar_1",
                        Spawn("MatTrangDen", 6, "Khu2_A"), Spawn("QuaiVatTinhThach", 8, "Khu2_B")),
                    OnRadar("Phục kích 3", 40f, "Radar_1",
                        Spawn("MatTrangDen", 6, "Khu2_A"), Spawn("QuaiVatTinhThach", 8, "Khu2_B")),
                    // Trạm 2 phải nổ sau đợt phục kích cuối (đặc tả: 3 đợt phục kích rồi mới tới trạm 2).
                    OnRadar("Trạm 2 - tổng tấn công", 55f, "Radar_1",
                        Spawn("SaoDen", 5, "Khu2_A"), Spawn("MatTrangDen", 5, "Khu2_A"),
                        Spawn("QuaiVatTinhThach", 5, "Khu2_B")),
                },
                Escorts = new[]
                {
                    new EscortPlan
                    {
                        Id = "mones",
                        MaxHealth = 2000f,
                        // Đặc tả: hộ tống 150 m trong ải ~120 giây, nên lộ trình 159 m và tốc độ 2,5 m/s.
                        Speed = 2.5f,
                        RadarId = "Radar_1",
                        Waypoints = new[]
                        {
                            new Vector2(-18f, -10f), new Vector2(18f, -10f),
                            new Vector2(18f, -5f), new Vector2(-18f, -5f),
                            new Vector2(-18f, 0f), new Vector2(18f, 0f),
                            new Vector2(18f, 5f), new Vector2(-18f, 5f),
                        },
                    },
                },
            };

            // 1-4 Vòng Xoáy Không Gian — 4 giai đoạn: mở màn, Bóng Ma Tử Địa, tiếp viện, SeauBearus.
            yield return new StagePlan
            {
                Code = "1_4",
                KillTarget = 0,
                TimeLimit = 270f,
                MaxAlive = 16,
                AddNorthZones = true,
                Objectives = new[] { DestroyTargets("boss", 2) },
                Waves = new[]
                {
                    Wave("Giai đoạn 1 - phong tỏa lối vào", 0f,
                        Spawn("KySinhThienThach", 20, "A"), Spawn("TinhLinhNghiaDia", 6, "B")),
                    Wave("Giai đoạn 2 - Bóng Ma Tử Địa", 0f, Spawn("BongMaTuDia", 1, "Khu2_A")),
                    AfterBoss("Giai đoạn 3 - vòng xoáy mở", 0f,
                        Spawn("QuaiVatTinhThach", 8, "Khu2_A"), Spawn("MatTrangDen", 6, "Khu2_B")),
                    AfterBoss("Giai đoạn 4 - SeauBearus", 25f, Spawn("SEAUBEARUS", 1, "Khu2_B")),
                },
            };

            // 2-1 Vành Đai Bão Lửa — diệt 50, 2 đợt 15+10.
            yield return new StagePlan
            {
                Code = "2_1",
                KillTarget = 50,
                TimeLimit = 135f,
                MaxAlive = 16,
                Objectives = new[] { Eliminate(50) },
                Waves = new[]
                {
                    Wave("Đợt 1 - Kiến Lửa và Xén Nước", 0f,
                        Spawn("KIenLuaKhongLo", 15, "A"), Spawn("XenNuoc", 10, "B")),
                    Wave("Đợt 2 - Kiến Lửa và Xén Nước", 0f,
                        Spawn("KIenLuaKhongLo", 15, "Khu2_A"), Spawn("XenNuoc", 10, "Khu2_B")),
                },
            };

            // 2-2 Đầm Lầy Độc Khí — phá 4 Cụm Nấm Mẹ + sinh tồn 120 giây.
            yield return new StagePlan
            {
                Code = "2_2",
                KillTarget = 0,
                TimeLimit = 120f,
                MaxAlive = 16,
                Objectives = new[] { DestroyTargets("nest", 4), Survive(120f) },
                Waves = new[]
                {
                    Wave("Canh gác cụm nấm", 0f,
                        Spawn("NamDocGaiThach", 12, "A"), Spawn("SaoDen", 4, "B")),
                    Wave("Quấy nhiễu - Tinh Linh Sấm Sét", 30f,
                        Spawn("TinhLinhSamSetNho", 12, "A")),
                    Wave("Quấy nhiễu - Quái Vật Đầm Lầy", 60f,
                        Spawn("QuaiVatDamLay", 12, "B")),
                },
            };

            // 2-3 Đột Kích Tiền Đồn — phá 3 Trụ Điện Trường, bảo vệ Xe Phá Thành.
            yield return new StagePlan
            {
                Code = "2_3",
                KillTarget = 0,
                TimeLimit = 195f,
                MaxAlive = 16,
                Objectives = new[] { DestroyTargets("tower", 3), Escort("ram", 30f) },
                Waves = new[]
                {
                    Wave("Trụ 1 - canh gác", 0f,
                        Spawn("SaoDen", 2, "A"), Spawn("KIenLuaKhongLo", 8, "A"), Spawn("XenNuoc", 5, "B")),
                    Wave("Trụ 2 - canh gác", 0f,
                        Spawn("SaoDen", 2, "Khu2_A"), Spawn("KIenLuaKhongLo", 8, "Khu2_A"),
                        Spawn("XenNuoc", 5, "Khu2_B")),
                    Wave("Trụ 3 - cổng thành", 60f,
                        Spawn("MatTroiDo", 4, "Khu2_B"), Spawn("TinhLinhSamSetNho", 10, "Khu2_B")),
                },
            };

            // 2-4 Phi Thuyền Hai Mặt — 4 giai đoạn: gác cổng, Tử Thần Nguyên Tố, báo động, The2Face.
            yield return new StagePlan
            {
                Code = "2_4",
                KillTarget = 0,
                TimeLimit = 300f,
                MaxAlive = 16,
                Objectives = new[] { DestroyTargets("boss", 2) },
                Waves = new[]
                {
                    Wave("Giai đoạn 1 - gác cổng", 0f,
                        Spawn("KIenLuaKhongLo", 15, "A"), Spawn("XenNuoc", 10, "B")),
                    Wave("Giai đoạn 2 - Tử Thần Nguyên Tố", 0f, Spawn("TuThanNguyenTo", 1, "Khu2_A")),
                    AfterBoss("Giai đoạn 3 - báo động", 0f,
                        Spawn("NamDocGaiThach", 8, "Khu2_A"), Spawn("SaoDen", 4, "Khu2_B"),
                        Spawn("TinhLinhSamSetNho", 8, "Khu2_A")),
                    AfterBoss("Giai đoạn 4 - The2Face", 25f, Spawn("The2Face", 1, "Khu2_B")),
                },
            };

            // 2-5 Chiến Hạm D1ONK — boss có sẵn trong scene, không có đợt quái mở màn.
            // Giữ thêm mục tiêu phá 3 mạch năng lượng theo yêu cầu người dùng.
            yield return new StagePlan
            {
                Code = "2_5",
                KillTarget = 0,
                TimeLimit = 360f,
                MaxAlive = 16,
                Objectives = new[] { DestroyTargets("boss", 1), DestroyTargets("core", 3) },
                Waves = new WavePlan[0],
            };
        }

        #endregion
    }
}
