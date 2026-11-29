using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace IronWasteland.Tests
{
    /// <summary>
    /// Mọi quái thường đều được tái dùng từ pool của EnemySpawner. Nếu cờ "đang thi triển kỹ
    /// năng" còn sót từ lần sống trước, con mới sẽ đứng yên vĩnh viễn (OnBrainTick return sớm
    /// mỗi frame) và giữ slot của đợt — đợt quái không bao giờ sạch.
    /// </summary>
    public sealed class EnemyPoolResetTests
    {
        private const string PrefabFolder = "Assets/Prefabs/Enemies/Normal";

        private Scene m_Scene;

        [SetUp]
        public void SetUp()
        {
            m_Scene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Scene.IsValid()) EditorSceneManager.ClosePreviewScene(m_Scene);
        }

        [TestCase("KIenLuaKhongLo", "isCastingSkill")]
        [TestCase("MatTrangDen", "isCastingSkill")]
        [TestCase("MatTroiDo", "isCasting")]
        [TestCase("NamDocGaiThach", "isCasting")]
        [TestCase("SaoDen", "isCasting")]
        [TestCase("TinhLinhSamSetNho", "isCasting")]
        public void Quai_tai_sinh_tu_pool_khong_con_co_dang_cast(string prefabName, string castFlag)
        {
            string path = $"{PrefabFolder}/{prefabName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, "Thiếu prefab " + path);

            GameObject instance = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(instance, m_Scene);

            try
            {
                Component enemy = instance.GetComponents<MonoBehaviour>()
                    .FirstOrDefault(component => component != null
                        && component.GetType().FullName == $"IronWasteland.Enemies.Normal.NormalEnemy_{prefabName}");
                Assert.That(enemy, Is.Not.Null, $"{prefabName}: thiếu brain NormalEnemy_{prefabName}");

                // Giả lập vòng đời trước: bị trả về pool giữa lúc đang cast.
                Set(enemy, castFlag, true);
                Set(enemy, "currentCooldownTimer", 5f);

                enemy.GetType().GetMethod("Initialize").Invoke(enemy, new object[] { null });

                Assert.That(Get<bool>(enemy, castFlag), Is.False,
                    $"{prefabName}: cờ đang cast phải được xoá khi tái sinh");
                Assert.That(Get<float>(enemy, "currentCooldownTimer"), Is.Zero.Within(0.001f),
                    $"{prefabName}: cooldown phải đếm lại từ đầu");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static object Get(object target, string member)
        {
            Type type = target.GetType();
            var property = type.GetProperty(member,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (property != null) return property.GetValue(target);

            var field = type.GetField(member,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Không thấy member '{member}' trên {type.Name}");
            return field.GetValue(target);
        }

        private static T Get<T>(object target, string member) => (T)Get(target, member);

        private static void Set(object target, string member, object value)
        {
            var serialized = new SerializedObject((Object)target);
            SerializedProperty property = serialized.FindProperty(member);
            Assert.That(property, Is.Not.Null, $"Không thấy field serialized '{member}'");

            switch (value)
            {
                case bool flag:
                    property.boolValue = flag;
                    break;
                case float number:
                    property.floatValue = number;
                    break;
                default:
                    Assert.Fail("Kiểu giá trị chưa hỗ trợ: " + value.GetType().Name);
                    break;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
