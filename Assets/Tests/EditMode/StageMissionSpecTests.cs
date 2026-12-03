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

        [TestCase("1_1", 40, 135f, new[] { 15, 20, 10 })]
        [TestCase("1_2", 0, 100f, new[] { 20, 16, 12 })]
        [TestCase("1_3", 0, 180f, new[] { 16, 14, 14, 14, 15 })]
        [TestCase("1_4", 0, 270f, new[] { 26, 1, 14, 1 })]
        [TestCase("2_1", 50, 135f, new[] { 25, 25 })]
        [TestCase("2_2", 0, 120f, new[] { 16, 12, 12 })]
        [TestCase("2_3", 0, 195f, new[] { 15, 15, 14 })]
        [TestCase("2_4", 0, 300f, new[] { 25, 1, 20, 1 })]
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

        [TestCase("1_1", "Eliminate", 40, 0f, "", 0f)]
        [TestCase("1_2", "Survive", 1, 100f, "", 0f)]
        [TestCase("1_3", "Radar", 2, 0f, "", 0f)]
        [TestCase("1_3", "Escort", 1, 0f, "mones", 150f)]
        [TestCase("1_4", "DestroyTargets", 2, 0f, "boss", 0f)]
        [TestCase("2_1", "Eliminate", 50, 0f, "", 0f)]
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
            AssertWaveComposition("1_1", new Dictionary<string, int> { { "KySinhThienThach", 15 }, { "MatTrangDen", 5 } }, 1);
            AssertWaveComposition("1_2", new Dictionary<string, int> { { "KySinhThienThach", 20 } }, 0);
            AssertWaveComposition("1_3", new Dictionary<string, int> { { "KySinhThienThach", 12 }, { "XaThuTinhThe", 4 } }, 0);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "KySinhThienThach", 20 }, { "TinhLinhNghiaDia", 6 } }, 0);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "BongMaTuDia", 1 } }, 1);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "QuaiVatTinhThach", 8 }, { "MatTrangDen", 6 } }, 2);
            AssertWaveComposition("1_4", new Dictionary<string, int> { { "SEAUBEARUS", 1 } }, 3);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "KIenLuaKhongLo", 15 }, { "XenNuoc", 10 } }, 0);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "TuThanNguyenTo", 1 } }, 1);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "NamDocGaiThach", 8 }, { "SaoDen", 4 }, { "TinhLinhSamSetNho", 8 } }, 2);
            AssertWaveComposition("2_4", new Dictionary<string, int> { { "The2Face", 1 } }, 3);
            AssertWaveComposition("2_3", new Dictionary<string, int> { { "MatTroiDo", 4 }, { "TinhLinhSamSetNho", 10 } }, 2);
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
                    Assert.That(nest.GetComponent(GameType("Stages.NestSpawner")), Is.Not.Null,
                        nest.name + ": thiếu cơ chế định kỳ sinh thêm Nấm Độc Gai Thạch");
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
            foreach (string stage in AllStages)
            {
                Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
                try
                {
                    Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");
                    Assert.That(spawner, Is.Not.Null, stage + ": thiếu EnemySpawner");

                    Assert.That((int)Get(spawner, "MaxAlive"), Is.LessThanOrEqualTo(16),
                        stage + ": trần số quái sống cùng lúc phải <= 16 để sân không bị dội");
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        [Test]
        public void Quai_ra_tung_cum_nho_thay_vi_doi_ca_dot_mot_luc()
        {
            foreach (string stage in AllStages)
            {
                Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
                try
                {
                    Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");
                    Assert.That(spawner, Is.Not.Null, stage + ": thiếu EnemySpawner");

                    foreach (object wave in Waves(spawner))
                    {
                        string label = (string)Get(wave, "Label");
                        Assert.That((int)Get(wave, "ClusterSize"), Is.InRange(1, 6),
                            $"{stage}/{label}: mỗi cụm tối đa 6 con");
                        Assert.That((float)Get(wave, "ClusterInterval"), Is.GreaterThanOrEqualTo(3f),
                            $"{stage}/{label}: hai cụm cách nhau ít nhất 3 giây");
                    }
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
            // Bảng cân bằng chốt với người dùng: HP ×0,3, giáp về 0–10, sát thương −25%.
            var expected = new (float Hp, float Def, float Atk)[]
            {
                (30f, 0f, 112f),    // Ký Sinh Thiên Thạch
                (130f, 9f, 97f),    // Kiến Lửa Khổng Lồ
                (110f, 7f, 112f),   // Xén Nước
                (115f, 10f, 135f),  // Quái Vật Đầm Lầy
                (60f, 8f, 56f),     // Xạ Thủ Tinh Thể
                (66f, 5f, 37f),     // Quái Vật Tinh Thạch
                (75f, 3f, 26f),     // Tinh Linh Nghĩa Địa
                (135f, 6f, 124f),   // Sao Đen
                (115f, 8f, 82f),    // Nấm Độc Gai Thạch
                (78f, 3f, 127f),    // Tinh Linh Sấm Sét Nhỏ
                (80f, 10f, 11f),    // Mặt Trăng Đen
                (216f, 12f, 180f),  // Mặt Trời Đỏ
            };

            foreach (string stage in AllStages)
            {
                Scene scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Stage_{stage}.unity");
                try
                {
                    Component spawner = FindInScene(scene, "IronWasteland.Stages.EnemySpawner");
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

                            // Yêu cầu của người dùng: quái chậm lại 25% so với tốc độ gốc.
                            float slowSpeed = Mathf.Round(BaseMoveSpeeds[index] * 0.75f);
                            Assert.That((float)Get(stats, "MoveSpeed"), Is.EqualTo(slowSpeed).Within(1f),
                                $"{stage}/{enemy.name}: tốc độ phải giảm 25% còn {slowSpeed}");
                        }
                    }
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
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

        /// <summary>Tốc độ gốc (thang thô, /100 ra m/s) trước khi giảm 25% — đúng thứ tự PrefabNames.</summary>
        private static readonly float[] BaseMoveSpeeds =
        {
            600f, 550f, 600f, 550f, 500f,
            500f, 400f, 0f, 0f, 450f,
            500f, 125f,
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
