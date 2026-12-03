using NUnit.Framework;
using IronWasteland.UiModels;

namespace IronWasteland.Tests
{
    public sealed class TankListModelTests
    {
        [Test]
        public void Xe_da_mo_hien_thi_ten_vai_tro_va_cap()
        {
            // Xe mở sẵn (không có mã ải), cấp 1, vai trò chính + phụ.
            TankRowSource[] roster =
            {
                new TankRowSource("wall-titan", "WALL TITAN", "TANKER", "HỖ TRỢ", ""),
            };

            TankRow[] rows = TankListModel.Build(roster, _ => 1, _ => false);

            Assert.That(rows.Length, Is.EqualTo(1));
            Assert.That(rows[0].DisplayName, Is.EqualTo("WALL TITAN"));
            Assert.That(rows[0].RoleText, Is.EqualTo("TANKER / HỖ TRỢ"));
            Assert.That(rows[0].LevelText, Is.EqualTo("CẤP 01 / 90"));
            Assert.That(rows[0].IsLocked, Is.False);
            Assert.That(rows[0].UnlockText, Is.Empty);
        }

        [Test]
        public void Xe_chua_mo_bi_khoa_va_hien_thi_ai_can_mo()
        {
            // Green Fox chỉ mở khi ải 2-5 mở; người chơi chưa mở ải đó.
            TankRowSource[] roster =
            {
                new TankRowSource("green-fox", "GREEN FOX", "DPS", "DPS", "2-5"),
            };

            TankRow[] rows = TankListModel.Build(roster, _ => 1, _ => false);

            Assert.That(rows[0].IsLocked, Is.True);
            Assert.That(rows[0].UnlockText, Is.EqualTo("ẢI 2-5"));
        }

        [Test]
        public void Thanh_tien_trinh_bang_ti_le_cap_tren_cap_toi_da()
        {
            // Cấp 45 trên thang 90 → thanh đầy một nửa.
            TankRowSource[] roster =
            {
                new TankRowSource("iron-viper", "IRON VIPER", "TANKER", "", ""),
            };

            TankRow[] rows = TankListModel.Build(roster, _ => 45, _ => true);

            Assert.That(rows[0].BarFraction, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void Mo_khoa_xe_theo_ai_len_cap_1_va_nang_cap_duoc()
        {
            System.Type saveType = System.Type.GetType("IronWasteland.Save.SaveSystem, Assembly-CSharp", true);
            object save = saveType.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).GetValue(null);
            var pathField = saveType.GetField("m_GameDataPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var dataProp = saveType.GetProperty("Data", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            string originalPath = (string)pathField.GetValue(save);
            object originalData = dataProp.GetValue(save);
            string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "iw_tank_unlock_" + System.Guid.NewGuid().ToString("N") + ".json");

            try
            {
                pathField.SetValue(save, tempPath);
                saveType.GetMethod("ResetAll").Invoke(save, null);

                var getLevel = saveType.GetMethod("GetTankLevel");
                var markCleared = saveType.GetMethod("MarkCleared");
                var upgradeTank = saveType.GetMethod("UpgradeTank");

                Assert.That((int)getLevel.Invoke(save, new object[] { 2 }), Is.EqualTo(0), "BlackShadow chưa mở phải ở cấp 0");

                // Vượt ải 1-2 mở khoá BlackShadow (index 2) và thưởng 50 ngọc.
                markCleared.Invoke(save, new object[] { "1-2", 50, 60f, "1-3" });
                Assert.That((int)getLevel.Invoke(save, new object[] { 2 }), Is.EqualTo(1),
                    "Sau khi mở khoá BlackShadow phải ở cấp 1 chứ không bị kẹt cấp 0");

                bool upgraded = (bool)upgradeTank.Invoke(save, new object[] { 2 });
                Assert.That(upgraded, Is.True, "Xe vừa mở khoá phải nâng cấp được ngay khi đủ ngọc");
                Assert.That((int)getLevel.Invoke(save, new object[] { 2 }), Is.EqualTo(2), "Cấp phải tăng lên 2 sau khi nâng cấp");

                // Kiểm tra save cũ đã vượt 1-3 nhưng Leviathan (index 3) bị lưu cấp 0 vẫn tự nâng về cấp 1.
                markCleared.Invoke(save, new object[] { "1-3", 0, 60f, "1-4" });
                saveType.GetMethod("SetTankLevel").Invoke(save, new object[] { 3, 0 });
                Assert.That((int)getLevel.Invoke(save, new object[] { 3 }), Is.EqualTo(1),
                    "Save cũ có xe đã mở nhưng level 0 phải tự phục hồi về cấp 1");
            }
            finally
            {
                pathField.SetValue(save, originalPath);
                dataProp.SetValue(save, originalData);
                if (System.IO.File.Exists(tempPath)) System.IO.File.Delete(tempPath);
            }
        }

        [Test]
        public void Chi_so_cap_90_cua_RedNova_va_BlackShadow_khop_GDD()
        {
            var redNova = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.ScriptableObject>(
                "Assets/Prefabs/Tanks/RedNova/RedNova.asset");
            var blackShadow = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.ScriptableObject>(
                "Assets/Prefabs/Tanks/BlackShadow/BlackShadow.asset");

            Assert.That(redNova, Is.Not.Null, "Thiếu asset RedNova");
            Assert.That(blackShadow, Is.Not.Null, "Thiếu asset BlackShadow");

            var getStats = redNova.GetType().GetMethod("GetStatsForLevel",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            object redL90 = getStats.Invoke(redNova, new object[] { 90 });
            object blackL90 = getStats.Invoke(blackShadow, new object[] { 90 });

            System.Type statsType = redL90.GetType();
            Assert.That((float)statsType.GetField("Attack").GetValue(redL90), Is.EqualTo(95f).Within(0.1f),
                "RedNova cấp 90 phải có Attack = 95 (không dính giá trị debug 999)");
            Assert.That((float)statsType.GetField("MaxHealth").GetValue(redL90), Is.EqualTo(3200f).Within(0.1f),
                "RedNova cấp 90 phải có MaxHealth = 3200 (không dính giá trị debug 9999999)");
            Assert.That((float)statsType.GetField("MoveSpeed").GetValue(blackL90), Is.EqualTo(550f).Within(0.1f),
                "BlackShadow cấp 90 phải có MoveSpeed = 550 theo GDD");
        }
    }
}
