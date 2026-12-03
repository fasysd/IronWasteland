using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronWasteland.Tests
{
    /// <summary>
    /// Đối chiếu dữ liệu màn chơi trong scene với đặc tả docs/ManChoi.md.
    ///
    /// Assembly test không tham chiếu Assembly-CSharp nên mọi thứ đọc qua reflection
    /// (cùng cách StageLayoutTests / StageProgressionTests đang làm). Số liệu kỳ vọng
    /// lấy từ file đặc tả, không lấy từ scene, nên test đỏ khi ai đó sửa dữ liệu màn
    /// mà quên cập nhật đặc tả.
    /// </summary>
    public sealed class StageMissionSpecTests
    {
        private const float Tolerance = 0.01f;

        [TestCase("1_1", 14, 135f, new[] { 4, 5, 5 })]
        [TestCase("1_2", 0, 100f, new[] { 4, 4, 5, 5, 5 })]
        [TestCase("1_3", 0, 180f, new[] { 5, 4, 4, 4, 5 })]
        [TestCase("1_4", 0, 270f, new[] { 5, 1, 5, 1 })]
        [TestCase("2_1", 14, 135f, new[] { 7, 7 })]
        [TestCase("2_2", 0, 120f, new[] { 6, 5, 5 })]
        [TestCase("2_3", 0, 195f, new[] { 6, 6, 6 })]
        [TestCase("2_4", 0, 300f, new[] { 7, 1, 6, 1 })]
        [TestCase("2_5", 0, 360f, new int[0])]
        public void Stage_waves_match_the_mission_table(string stage, int killTarget, float timeLimit, int[] waveSizes)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
            try
            {
                Component director = FindInScene(scene, "IronWasteland.Stages.StageDirector");
                Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");

                Assert.That(director, Is.Not.Null, $"{stage}: thiếu StageDirector");
                Assert.That(spawner, Is.Not.Null, $"{stage}: thiếu EnemySpawner");
                Assert.That((int)Get(director, "KillTarget"), Is.EqualTo(killTarget), $"{stage}: killTarget");
                Assert.That((float)Get(director, "TimeLimitSeconds"), Is.EqualTo(timeLimit).Within(Tolerance), $"{stage}: timeLimit");

                int[] actual = Waves(spawner).Select(wave => wave == null ? 0 : (int)Get(wave, "TotalCount")).ToArray();
                Assert.That(actual, Is.EqualTo(waveSizes), $"{stage}: số quái từng đợt");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase("1_1", "Eliminate", 14, 0f, "", 0f)]
        [TestCase("1_2", "Survive", 1, 100f, "", 0f)]
        [TestCase("1_3", "Radar", 2, 0f, "", 0f)]
        [TestCase("1_3", "Escort", 1, 0f, "mones", 150f)]
        [TestCase("1_4", "DestroyTargets", 2, 0f, "boss", 0f)]
        [TestCase("2_1", "Eliminate", 14, 0f, "", 0f)]
        [TestCase("2_2", "DestroyTargets", 4, 0f, "nest", 0f)]
        [TestCase("2_2", "Survive", 1, 120f, "", 0f)]
        [TestCase("2_3", "DestroyTargets", 3, 0f, "tower", 0f)]
        [TestCase("2_3", "Escort", 1, 0f, "ram", 30f)]
        [TestCase("2_4", "DestroyTargets", 2, 0f, "boss", 0f)]
        [TestCase("2_5", "DestroyTargets", 1, 0f, "boss", 0f)]
        [TestCase("2_5", "DestroyTargets", 3, 0f, "core", 0f)]
        public void Stage_has_the_objective_required_by_the_mission_table(
            string stage, string type, int count, float duration, string targetId, float distance)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
            try
            {
                Component director = FindInScene(scene, "IronWasteland.Stages.StageDirector");
                object match = Objectives(director).FirstOrDefault(spec =>
                    spec != null &&
                    Get(spec, "Type")?.ToString() == type &&
                    (string)Get(spec, "TargetId") == targetId &&
                    (int)Get(spec, "Count") == count);

                Assert.That(match, Is.Not.Null,
                    $"{stage}: thiếu objective {type} count={count} target='{targetId}' (hiện có: {Describe(director)})");

                if (type == "Survive")
                    Assert.That((float)Get(match, "Duration"), Is.EqualTo(duration).Within(Tolerance), $"{stage}: thời gian sinh tồn");
                if (type == "Escort")
                    Assert.That((float)Get(match, "Distance"), Is.EqualTo(distance).Within(Tolerance), $"{stage}: quãng đường hộ tống");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase("1_4", 2)]
        [TestCase("2_4", 2)]
        [TestCase("2_5", 1)]
        public void Boss_stages_expose_the_expected_number_of_boss_targets(string stage, int bosses)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
            try
            {
                // Boss có thể là object đặt sẵn trong scene (2-5) hoặc do một đợt quái sinh ra (1-4, 2-4),
                // nên đếm cả hai nguồn thì mới biết ải có hạ được đúng số boss hay không.
                HashSet<string> targets = new HashSet<string>();

                foreach (MonoBehaviour target in FindAll<MonoBehaviour>(scene, "IronWasteland.Stages.DestructibleTarget"))
                    if ((string)Get(target, "TargetId") == "boss") targets.Add($"scene:{target.gameObject.name}");

                Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");
                if (spawner != null)
                {
                    foreach (object wave in Waves(spawner))
                    {
                        if (wave == null) continue;
                        foreach (object spawn in (IEnumerable)Get(wave, "Spawns"))
                        {
                            if (spawn == null) continue;
                            object enemy = Get(spawn, "Enemy");
                            if (enemy == null) continue;
                            Component target = ((Component)enemy).GetComponent("IronWasteland.Stages.DestructibleTarget") as Component;
                            if (target != null && (string)Get(target, "TargetId") == "boss")
                                targets.Add($"prefab:{((Object)enemy).name}");
                        }
                    }
                }

                Assert.That(targets.Count, Is.EqualTo(bosses),
                    $"{stage}: số boss có thể hạ (thấy: {string.Join(", ", targets)})");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Each_boss_fights_in_the_stage_the_mission_table_gives_it()
        {
            AssertWaveComposition("1_1", new Dictionary<string, int> { { "MatTrangDen", 4 } }, 0);
            AssertWaveComposition("1_1", new Dictionary<string, int> { { "MatTrangDen", 2 }, { "XaThuTinhThe", 2 }, { "KySinhThienThach", 1 } }, 1);
            AssertWaveComposition("1_1", new Dictionary<string, int> { { "XaThuTinhThe", 2 }, { "QuaiVatTinhThach", 2 }, { "KySinhThienThach", 1 } }, 2);
            AssertWaveComposition("1_2", new Dictionary<string, int> { { "MatTrangDen", 3 }, { "KySinhThienThach", 1 } }, 0);
            AssertWaveComposition("1_3", new Dictionary<string, int> { { "XaThuTinhThe", 2 }, { "MatTrangDen", 2 }, { "KySinhThienThach", 1 } }, 0);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "TinhLinhNghiaDia", 2 }, { "XaThuTinhThe", 2 }, { "KySinhThienThach", 1 } }, 0);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "BongMaTuDia", 1 } }, 1);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "QuaiVatTinhThach", 3 }, { "MatTrangDen", 2 } }, 2);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "SEAUBEARUS", 1 } }, 3);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "KIenLuaKhongLo", 4 }, { "XenNuoc", 3 } }, 0);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "TuThanNguyenTo", 1 } }, 1);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "NamDocGaiThach", 2 }, { "SaoDen", 1 }, { "TinhLinhSamSetNho", 3 } }, 2);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "The2Face", 1 } }, 3);
            AssertWaveComposition("2_3", new Dictionary<string, int> { { "MatTroiDo", 2 }, { "TinhLinhSamSetNho", 4 } }, 2);
        }

        [Test]
        public void Phuc_kich_1_3_chi_no_sau_khi_bat_radar_1_va_giu_nhip_theo_xe_ho_tong()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Stage_1_3.unity");
            try
            {
                Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");
                Assert.That(spawner, Is.Not.Null, "1-3: thiếu EnemySpawner");

                var waves = Waves(spawner).ToList();
                Assert.That(waves.Count, Is.EqualTo(5), "1-3: 5 đợt theo đặc tả");

                // Trạm 1 canh gác mở màn, không phụ thuộc radar.
                Assert.That(Get(waves[0], "StartRadar"), Is.Null, "Trạm 1 phải nổ ngay từ đầu");

                // Ba đợt phục kích và Trạm 2 chỉ có nghĩa khi xe Mones đã lăn bánh,
                // tức là sau khi bật Radar_1 — không được chạy theo đồng hồ màn.
                float[] delays = { 0f, 20f, 40f, 55f };
                for (int i = 1; i < waves.Count; i++)
                {
                    object radar = Get(waves[i], "StartRadar");
                    Assert.That(radar, Is.Not.Null,
                        $"1-3 đợt {i + 1}: phải chờ Radar_1 thay vì nổ theo đồng hồ màn");
                    Assert.That(((Component)radar).name, Is.EqualTo("Radar_1"), $"1-3 đợt {i + 1}: radar");
                    Assert.That((float)Get(waves[i], "StartTime"), Is.EqualTo(delays[i - 1]).Within(Tolerance),
                        $"1-3 đợt {i + 1}: trễ sau khi bật radar");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Escort_vehicles_can_cover_the_distance_the_mission_requires()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Stage_1_3.unity");
            try
            {
                Component mones = FindAll<MonoBehaviour>(scene, "IronWasteland.Stages.EscortVehicle")
                    .FirstOrDefault(vehicle => (string)Get(vehicle, "EscortId") == "mones");

                Assert.That(mones, Is.Not.Null, "1-3: thiếu xe Mones");
                Assert.That((float)Get(mones, "MaxHealth"), Is.EqualTo(2000f).Within(Tolerance), "1-3: HP xe Mones theo đặc tả");
                Assert.That(PathLength(mones), Is.GreaterThanOrEqualTo(150f), "1-3: lộ trình Mones phải dài ít nhất 150 m");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void CumNamMe_la_cong_trinh_1500_HP_va_sinh_them_quai_dinh_ky()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Stage_2_2.unity");
            try
            {
                List<MonoBehaviour> nests = FindAll<MonoBehaviour>(scene, "IronWasteland.Stages.DestructibleTarget")
                    .Where(target => (string)Get(target, "TargetId") == "nest")
                    .ToList();
                Assert.That(nests.Count, Is.EqualTo(4), "2-2: phải có 4 Cụm Nấm Mẹ");

                foreach (MonoBehaviour nest in nests)
                {
                    Component brain = nest.GetComponent(GameType("Enemies.EnemyBrain"));
                    Assert.That(brain, Is.Not.Null, nest.name + ": thiếu EnemyBrain");
                    object stats = Get(brain, "Stats");
                    Assert.That((float)Get(stats, "MaxHealth"), Is.EqualTo(1500f).Within(Tolerance), nest.name + ": 1.500 HP theo đặc tả");
                    Assert.That((float)Get(stats, "Defense"), Is.EqualTo(30f).Within(Tolerance), nest.name + ": 30 giáp theo đặc tả");
                    Component nestSpawner = nest.GetComponent(GameType("Stages.NestSpawner"));
                    Assert.That(nestSpawner, Is.Not.Null,
                        nest.name + ": thiếu cơ chế định kỳ sinh thêm Nấm Độc Gai Thạch");
                    Assert.That((float)Get(nestSpawner, "Interval"), Is.EqualTo(18f).Within(Tolerance),
                        nest.name + ": nhịp sinh Nấm Độc Gai Thạch phải là 18 giây");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static readonly string[] AllStages =
        {
            "1_1", "1_2", "1_3", "1_4", "2_1", "2_2", "2_3", "2_4", "2_5",
        };

        [Test]
        public void So_quai_song_cung_luc_bi_gioi_han_de_san_khong_qua_dong()
        {
            ForEachStageSpawner((stage, spawner) =>
            {
                int cap = stage.StartsWith("1_", System.StringComparison.Ordinal) ? 10 : 12;
                Assert.That((int)Get(spawner, "MaxAlive"), Is.LessThanOrEqualTo(cap),
                    $"{stage}: trần số quái sống cùng lúc phải <= {cap} để sân không bị dội");
            });
        }

        [Test]
        public void Quai_ra_tung_cum_nho_thay_vi_doi_ca_dot_mot_luc()
        {
            ForEachStageSpawner((stage, spawner) =>
            {
                foreach (object wave in Waves(spawner))
                {
                    string label = (string)Get(wave, "Label");
                    Assert.That((int)Get(wave, "ClusterSize"), Is.InRange(1, 4),
                        $"{stage}/{label}: mỗi cụm tối đa 4 con");
                    Assert.That((float)Get(wave, "ClusterInterval"), Is.GreaterThanOrEqualTo(3f),
                        $"{stage}/{label}: hai cụm cách nhau ít nhất 3 giây");
                }
            });
        }

        [Test]
        public void Moi_dot_quai_thuong_chi_co_3_den_7_con_va_han_che_KySinhThienThach()
        {
            ForEachStageSpawner((stage, spawner) =>
            {
                List<object> waves = Waves(spawner).ToList();
                bool isChapter1 = stage.StartsWith("1_", System.StringComparison.Ordinal);

                for (int i = 0; i < waves.Count; i++)
                {
                    object wave = waves[i];
                    string label = (string)Get(wave, "Label");
                    int total = (int)Get(wave, "TotalCount");

                    bool hasBoss = false;
                    int meteorCount = 0;
                    foreach (object spawn in (IEnumerable)Get(wave, "Spawns"))
                    {
                        if (spawn == null) continue;
                        Component enemy = (Component)Get(spawn, "Enemy");
                        if (enemy == null) continue;
                        if (BossNames.Any(name => enemy.name.StartsWith(name, System.StringComparison.Ordinal)))
                            hasBoss = true;
                        if (enemy.name.StartsWith("KySinhThienThach", System.StringComparison.Ordinal))
                            meteorCount += (int)Get(spawn, "Count");
                    }

                    if (!hasBoss)
                    {
                        int min = isChapter1 ? 3 : 5;
                        int max = isChapter1 ? 5 : 7;
                        Assert.That(total, Is.InRange(min, max),
                            $"{stage}/{label}: đợt quái thường phải trong khoảng {min}–{max} con");
                    }

                    int maxMeteor = stage == "1_1" && i == 0 ? 0 : 1;
                    Assert.That(meteorCount, Is.LessThanOrEqualTo(maxMeteor),
                        $"{stage}/{label}: Ký Sinh Thiên Thạch phải <= {maxMeteor} con");
                }
            });
        }

        private static void ForEachStageSpawner(System.Action<string, Component> check)
        {
            foreach (string stage in AllStages)
            {
                Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
                try
                {
                    Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");
                    Assert.That(spawner, Is.Not.Null, stage + ": thiếu EnemySpawner");
                    check(stage, spawner);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        [Test]
        public void Quai_thuong_mong_de_ha_trong_vai_phat()
        {
            // Bảng cân bằng đợt 2: hạ thêm ~50% sát thương, giảm tốc độ dưới 3,4 m/s để kite được,
            // kéo hồi máu Sao Đen về 28 và cân bằng luôn Ký Sinh nhúng trong Mặt Trời Đỏ.
            var expected = new (float Hp, float Def, float Atk, float Speed)[]
            {
                (30f, 0f, 50f, 340f),    // Ký Sinh Thiên Thạch
                (95f, 5f, 45f, 310f),    // Kiến Lửa Khổng Lồ
                (85f, 5f, 50f, 340f),    // Xén Nước
                (95f, 6f, 55f, 300f),    // Quái Vật Đầm Lầy
                (50f, 4f, 28f, 280f),    // Xạ Thủ Tinh Thể
                (55f, 3f, 9f, 280f),     // Quái Vật Thạch Anh
                (60f, 2f, 14f, 240f),    // Tinh Linh Nghĩa Địa
                (95f, 4f, 28f, 0f),      // Sao Đen
                (85f, 5f, 35f, 0f),      // Nấm Độc Gai Thạch
                (65f, 2f, 50f, 270f),    // Tinh Linh Sấm Sét Nhỏ
                (65f, 5f, 8f, 290f),     // Mặt Trăng Đen
                (160f, 8f, 80f, 80f),    // Mặt Trời Đỏ
            };

            ForEachStageSpawner((stage, spawner) =>
            {
                foreach (object wave in Waves(spawner))
                {
                    foreach (object spawn in (IEnumerable)Get(wave, "Spawns"))
                    {
                        Component enemy = (Component)Get(spawn, "Enemy");
                        if (enemy == null) continue;

                        // Boss không thuộc bảng cân bằng quái thường (giữ nguyên như bản gốc).
                        if (BossNames.Any(name => enemy.name.StartsWith(name, System.StringComparison.Ordinal)))
                            continue;

                        object stats = Get(enemy, "Stats");

                        int index = System.Array.FindIndex(PrefabNames, name => enemy.name.StartsWith(name, System.StringComparison.Ordinal));
                        Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{stage}: quái lạ '{enemy.name}'");
                        var want = expected[index];

                        Assert.That((float)Get(stats, "MaxHealth"), Is.EqualTo(want.Hp).Within(0.5f),
                            $"{stage}/{enemy.name}: HP phải là {want.Hp}");
                        Assert.That((float)Get(stats, "Defense"), Is.EqualTo(want.Def).Within(0.5f),
                            $"{stage}/{enemy.name}: giáp phải là {want.Def}");
                        Assert.That((float)Get(stats, "Attack"), Is.EqualTo(want.Atk).Within(0.5f),
                            $"{stage}/{enemy.name}: sát thương phải là {want.Atk}");
                        Assert.That((float)Get(stats, "MoveSpeed"), Is.EqualTo(want.Speed).Within(1f),
                            $"{stage}/{enemy.name}: tốc độ phải là {want.Speed}");

                        if (enemy.name.StartsWith("MatTroiDo", System.StringComparison.Ordinal))
                        {
                            Component child = enemy.GetComponentsInChildren(GameType("Enemies.EnemyBrain"), true)
                                .FirstOrDefault(b => b != enemy && b.name.StartsWith("KySinhThienThach", System.StringComparison.Ordinal));
                            Assert.That(child, Is.Not.Null, $"{stage}/MatTroiDo: thiếu template Ký Sinh nhúng");
                            object childStats = Get(child, "Stats");
                            var meteor = expected[0];
                            Assert.That((float)Get(childStats, "MaxHealth"), Is.EqualTo(meteor.Hp).Within(0.5f),
                                "MatTroiDo/KySinhThienThach_Template: HP phải khớp Ký Sinh thường");
                            Assert.That((float)Get(childStats, "Attack"), Is.EqualTo(meteor.Atk).Within(0.5f),
                                "MatTroiDo/KySinhThienThach_Template: sát thương phải khớp Ký Sinh thường");
                            Assert.That((float)Get(childStats, "MoveSpeed"), Is.EqualTo(meteor.Speed).Within(1f),
                                "MatTroiDo/KySinhThienThach_Template: tốc độ phải khớp Ký Sinh thường");
                        }
                    }
                }
            });
        }

        [Test]
        public void Mac_dinh_choi_don_quai_sinh_ra_dung_mau_thiet_ke_khong_bi_nhan_doi_coop()
        {
            System.Type coopEntry = GameType("UI.CoopEntry");
            PropertyInfo isCoopProp = coopEntry.GetProperty("IsCoop", BindingFlags.Static | BindingFlags.Public);
            Assert.That((bool)isCoopProp.GetValue(null), Is.False,
                "CoopEntry.IsCoop phải mặc định là false (MatchMode.Single) để chơi đơn không bị nhân đôi máu quái");

            GameObject host = new GameObject("TestSpawnerHost");
            try
            {
                Component spawner = host.AddComponent(GameType("Stages.EnemySpawner"));
                GameObject prefabGo = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Prefabs/Enemies/Normal/MatTrangDen.prefab");
                Assert.That(prefabGo, Is.Not.Null, "Thiếu prefab MatTrangDen");
                Component prefabBrain = prefabGo.GetComponent(GameType("Enemies.EnemyBrain"));
                float designedHp = (float)Get(Get(prefabBrain, "Stats"), "MaxHealth");

                MethodInfo spawnMethod = spawner.GetType().GetMethod("Spawn", BindingFlags.Instance | BindingFlags.Public);
                Component soloEnemy = (Component)spawnMethod.Invoke(spawner, new object[] { prefabBrain, Vector2.zero, 1f });
                Assert.That(soloEnemy, Is.Not.Null, "Spawner không sinh được quái ở chế độ đơn");
                Assert.That((float)Get(soloEnemy, "MaxHealth"), Is.EqualTo(designedHp).Within(0.1f),
                    "Chơi đơn phải sinh quái đúng máu thiết kế (không bị x2)");

                spawner.GetType().GetProperty("CoopMode", BindingFlags.Instance | BindingFlags.Public).SetValue(spawner, true);
                Component coopEnemy = (Component)spawnMethod.Invoke(spawner, new object[] { prefabBrain, Vector2.zero, 1f });
                Assert.That(coopEnemy, Is.Not.Null, "Spawner không sinh được quái ở chế độ Co-op");
                Assert.That((float)Get(coopEnemy, "MaxHealth"), Is.EqualTo(designedHp * 2f).Within(0.1f),
                    "Chế độ Co-op phải nhân đôi máu quái");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static readonly string[] BossNames =
        {
            "BongMaTuDia", "SEAUBEARUS", "TuThanNguyenTo", "The2Face", "TruongQuanNgucD1ONK",
        };

        private static readonly string[] PrefabNames =
        {
            "KySinhThienThach", "KIenLuaKhongLo", "XenNuoc", "QuaiVatDamLay", "XaThuTinhThe",
            "QuaiVatTinhThach", "TinhLinhNghiaDia", "SaoDen", "NamDocGaiThach", "TinhLinhSamSetNho",
            "MatTrangDen", "MatTroiDo",
        };

        private static System.Type GameType(string name) => System.Type.GetType($"IronWasteland.{name}, Assembly-CSharp", true);

        private static void AssertWaveComposition(string stage, Dictionary<string, int> expected, int waveIndex)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
            try
            {
                Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");
                List<object> waves = Waves(spawner).ToList();
                Assert.That(waveIndex, Is.LessThan(waves.Count), $"{stage}: không có đợt {waveIndex + 1}");

                Dictionary<string, int> actual = new Dictionary<string, int>();
                foreach (object spawn in (IEnumerable)Get(waves[waveIndex], "Spawns"))
                {
                    if (spawn == null) continue;
                    object enemy = Get(spawn, "Enemy");
                    if (enemy == null) continue;
                    string name = ((Object)enemy).name;
                    actual.TryGetValue(name, out int current);
                    actual[name] = current + (int)Get(spawn, "Count");
                }

                Assert.That(actual, Is.EquivalentTo(expected), $"{stage} đợt {waveIndex + 1}: thành phần quái");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static float PathLength(Component vehicle)
        {
            // EscortVehicle đặt xe tại vị trí hiện tại rồi đi qua các waypoint (toạ độ world).
            Vector2 previous = vehicle.transform.position;
            float total = 0f;
            foreach (Vector2 point in (IEnumerable)Get(vehicle, "Waypoints"))
            {
                total += Vector2.Distance(previous, point);
                previous = point;
            }

            return total;
        }

        private static IEnumerable<object> Waves(Component spawner)
        {
            return ((IEnumerable)Get(spawner, "Waves")).Cast<object>();
        }

        private static IEnumerable<object> Objectives(Component director)
        {
            return ((IEnumerable)Get(director, "ObjectiveSpecs")).Cast<object>();
        }

        private static string Describe(Component director)
        {
            return string.Join(", ", Objectives(director)
                .Select(spec => $"{Get(spec, "Type")}:{Get(spec, "Count")}:{Get(spec, "TargetId")}"));
        }

        private static object Get(object target, string member)
        {
            System.Type type = target.GetType();
            PropertyInfo property = type.GetProperty(member, BindingFlags.Instance | BindingFlags.Public);
            if (property != null) return property.GetValue(target);
            FieldInfo field = type.GetField(member, BindingFlags.Instance | BindingFlags.Public);
            return field != null ? field.GetValue(target) : null;
        }

        private static Component FindInScene(Scene scene, string fullTypeName)
        {
            return FindAll<MonoBehaviour>(scene, fullTypeName).FirstOrDefault();
        }

        private static List<T> FindAll<T>(Scene scene, string fullTypeName) where T : Component
        {
            return scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .Where(component => component != null && component.GetType().FullName == fullTypeName)
                .ToList();
        }
    }
}
