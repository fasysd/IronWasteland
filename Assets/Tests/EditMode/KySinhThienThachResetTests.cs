using System;
using System.Collections;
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
    /// Ký Sinh Thiên Thạch được tái dùng từ pool của EnemySpawner. Nếu trạng thái tự nổ của
    /// lần sống trước không được xoá, con quái mới sẽ đứng yên bất tử giữa sân (cờ
    /// isCastingSkill/isInvulnerable còn nguyên) và đợt quái không bao giờ sạch.
    /// </summary>
    public sealed class KySinhThienThachResetTests
    {
        private const string PrefabPath = "Assets/Prefabs/Enemies/Normal/KySinhThienThach.prefab";
        private const string TypeName = "IronWasteland.Enemies.Normal.NormalEnemy_KySinhThienThach";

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

        [Test]
        public void Quai_tai_sinh_tu_pool_khong_con_co_dang_tu_no_cua_lan_song_truoc()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "Thiếu prefab Ký Sinh Thiên Thạch");

            GameObject instance = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(instance, m_Scene);

            try
            {
                Component enemy = instance.GetComponents<MonoBehaviour>()
                    .FirstOrDefault(component => component != null && component.GetType().FullName == TypeName);
                Assert.That(enemy, Is.Not.Null, "Prefab Ký Sinh thiếu brain " + TypeName);

                // Giả lập vòng đời trước: đã nổ, đang bất tử, model bị ẩn đi.
                Set(enemy, "isCastingSkill", true);
                Set(enemy, "isInvulnerable", true);
                Set(enemy, "hasDetonated", true);
                Set(enemy, "currentLifespanTimer", 4f);

                Transform model = instance.transform.Find("EnemyModel");
                Assert.That(model, Is.Not.Null, "Prefab thiếu node EnemyModel");
                model.gameObject.SetActive(false);

                var bodyCollider = model.GetComponent<BoxCollider2D>();
                Assert.That(bodyCollider, Is.Not.Null, "Prefab thiếu BodyCollider trên EnemyModel");
                bodyCollider.enabled = false;

                Component agent = instance.GetComponents<MonoBehaviour>()
                    .FirstOrDefault(component => component != null
                        && component.GetType().FullName == "IronWasteland.Enemies.Navigation.EnemyMovementAgent");
                Assert.That(agent, Is.Not.Null, "Prefab thiếu EnemyMovementAgent");
                ((Behaviour)agent).enabled = false;

                // Tái sinh từ pool.
                enemy.GetType().GetMethod("Initialize").Invoke(enemy, new object[] { null });

                Assert.That(Get<bool>(enemy, "isCastingSkill"), Is.False, "isCastingSkill phải được xoá khi tái sinh");
                Assert.That(Get<bool>(enemy, "isInvulnerable"), Is.False, "isInvulnerable phải được xoá khi tái sinh");
                Assert.That(Get<bool>(enemy, "hasDetonated"), Is.False, "hasDetonated phải được xoá khi tái sinh");
                Assert.That(Get<float>(enemy, "currentLifespanTimer"), Is.Zero.Within(0.001f),
                    "đồng hồ tuổi thọ phải đếm lại từ đầu");
                Assert.That(model.gameObject.activeSelf, Is.True, "model phải hiện lại khi tái sinh");
                Assert.That(bodyCollider.enabled, Is.True,
                    "collider thân phải bật lại, nếu không quái tái sinh không thể bị bắn trúng");
                Assert.That(((Behaviour)agent).enabled, Is.True, "movement agent phải chạy lại, nếu không quái đứng yên");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static object Get(object target, string member)        {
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
