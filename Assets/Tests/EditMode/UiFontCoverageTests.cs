using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronWasteland.Tests
{
    /// <summary>
    /// Font UI phải hiển thị được đúng chữ tiếng Việt. Bộ test này bắt hai kiểu lỗi
    /// từng làm hỏng chữ trong game: thiếu glyph (ra ô vuông) và glyph trỏ sai atlas
    /// (ra chữ khác hẳn, ví dụ "THÔNG" hiện thành "TRẠNG").
    /// </summary>
    public sealed class UiFontCoverageTests
    {
        private static string[] UiScenes()
        {
            return UnityEditor.EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .Where(System.IO.File.Exists)
                .ToArray();
        }

        [Test]
        public void Moi_chu_hien_thi_trong_ui_deu_co_glyph()
        {
            var missing = new SortedDictionary<string, SortedSet<char>>(StringComparer.Ordinal);

            foreach (string path in UiScenes())
            {
                if (!System.IO.File.Exists(path)) continue;

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    foreach (TMP_Text text in scene.GetRootGameObjects()
                                 .SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)))
                    {
                        Assert.That(text.font, Is.Not.Null, $"{path}/{text.name}: chưa gán font");

                        if (!missing.TryGetValue(text.font.name, out SortedSet<char> set))
                        {
                            set = new SortedSet<char>();
                            missing[text.font.name] = set;
                        }

                        foreach (char c in text.text)
                        {
                            if (char.IsControl(c)) continue;
                            if (!text.font.HasCharacter(c, true)) set.Add(c);
                        }
                    }
                }
                finally
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            var report = missing
                .Where(pair => pair.Value.Count > 0)
                .Select(pair => $"{pair.Key}: [{new string(pair.Value.ToArray())}]")
                .ToArray();

            Assert.That(report, Is.Empty, "Font thiếu glyph:\n" + string.Join("\n", report));
        }

        [Test]
        public void Glyph_cua_font_khong_tro_sai_atlas()
        {
            var problems = new List<string>();

            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font == null) continue;

                int atlasCount = font.atlasTextures == null ? 0 : font.atlasTextures.Length;
                if (atlasCount == 0)
                {
                    problems.Add($"{font.name}: không có atlas texture");
                    continue;
                }

                foreach (UnityEngine.TextCore.Glyph glyph in font.glyphTable)
                {
                    if (glyph.atlasIndex < 0 || glyph.atlasIndex >= atlasCount)
                    {
                        problems.Add($"{font.name}: glyph '{glyph.index}' trỏ atlas {glyph.atlasIndex}/{atlasCount}");
                        continue;
                    }

                    Texture2D atlas = font.atlasTextures[glyph.atlasIndex];
                    if (atlas == null)
                    {
                        problems.Add($"{font.name}: glyph '{glyph.index}' trỏ atlas rỗng #{glyph.atlasIndex}");
                        continue;
                    }

                    if (glyph.glyphRect.x < 0 || glyph.glyphRect.y < 0 ||
                        glyph.glyphRect.x + glyph.glyphRect.width > atlas.width ||
                        glyph.glyphRect.y + glyph.glyphRect.height > atlas.height)
                    {
                        problems.Add($"{font.name}: glyph '{glyph.index}' ra ngoài atlas {atlas.width}x{atlas.height}");
                    }
                }
            }

            Assert.That(problems, Is.Empty, "Glyph trỏ sai atlas:\n" + string.Join("\n", problems.Take(20)));
        }
    }
}
