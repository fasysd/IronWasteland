using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronWasteland.EditorTools
{
    /// <summary>
    /// Vá glyph tiếng Việt cho các font TMP của UI.
    ///
    /// Font menu/garage là font Dynamic nhưng atlas của asset chỉ chứa sẵn một phần ký tự.
    /// Khi asset bị ghi đè/khôi phục từ git, bảng ký tự và ảnh atlas lệch nhau nên chữ hiện
    /// sai hẳn (ví dụ "THÔNG" thành "TRẠNG"). Tool này thêm đủ ký tự mà UI thật sự dùng
    /// vào từng asset rồi lưu lại, để font không còn phụ thuộc vào việc TMP tự thêm lúc chạy.
    /// </summary>
    public static class UiFontRepair
    {
        private const string MenuRoot = "Iron Wasteland/UI";

        [MenuItem(MenuRoot + "/Vá glyph tiếng Việt cho font UI")]
        public static void RepairAll()
        {
            Dictionary<TMP_FontAsset, SortedSet<char>> needs = CollectUsedCharacters();

            foreach (KeyValuePair<TMP_FontAsset, SortedSet<char>> pair in needs)
            {
                TMP_FontAsset font = pair.Key;
                string chars = new string(pair.Value.ToArray());
                if (chars.Length == 0) continue;

                string path = AssetDatabase.GetAssetPath(font);
                if (!path.StartsWith("Assets/Art/", StringComparison.Ordinal))
                {
                    // Font của gói TextMesh Pro / ví dụ không phải font game.
                    continue;
                }

                if (font.sourceFontFile == null)
                {
                    Debug.LogWarning($"[UiFontRepair] {font.name} không có source font nên không thêm glyph được ({path})");
                    continue;
                }

                font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                font.isMultiAtlasTexturesEnabled = true;

                if (!font.TryAddCharacters(chars, out string missing) || !string.IsNullOrEmpty(missing))
                {
                    // Thử lại từng ký tự: một ký tự lỗi không được kéo cả lô hỏng theo.
                    var stillMissing = new StringBuilder();
                    foreach (char c in string.IsNullOrEmpty(missing) ? chars : missing)
                    {
                        if (!font.TryAddCharacters(c.ToString(), out string one) || !string.IsNullOrEmpty(one))
                            stillMissing.Append(c);
                    }

                    if (stillMissing.Length > 0)
                    {
                        // Font gốc không có ký tự đó (ví dụ Share Tech Mono không có tiếng Việt):
                        // mượn font dự phòng đã phủ đủ, để chữ vẫn hiển thị đúng.
                        TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                            "Assets/Art/Fonts/Generated/BarlowCondensed700MainMenu SDF.asset");
                        if (fallback != null && fallback != font && !font.fallbackFontAssetTable.Contains(fallback))
                        {
                            // Font dự phòng phải có sẵn chính những ký tự đang thiếu.
                            fallback.TryAddCharacters(stillMissing.ToString(), out string fallbackMissing);
                            if (!string.IsNullOrEmpty(fallbackMissing))
                                Debug.LogError($"[UiFontRepair] fallback {fallback.name} cũng thiếu: [{fallbackMissing}]");

                            EditorUtility.SetDirty(fallback);
                            AssetDatabase.SaveAssetIfDirty(fallback);
                            font.fallbackFontAssetTable.Add(fallback);
                            Debug.LogWarning($"[UiFontRepair] {font.name}: thiếu [{stillMissing}] → thêm fallback {fallback.name}");
                        }
                        else if (fallback != null && font.fallbackFontAssetTable.Contains(fallback))
                        {
                            // Fallback đã có từ lần chạy trước: chỉ cần bổ sung ký tự còn thiếu cho nó.
                            fallback.TryAddCharacters(stillMissing.ToString(), out string fallbackMissing);
                            if (!string.IsNullOrEmpty(fallbackMissing))
                                Debug.LogError($"[UiFontRepair] fallback {fallback.name} cũng thiếu: [{fallbackMissing}]");

                            EditorUtility.SetDirty(fallback);
                            AssetDatabase.SaveAssetIfDirty(fallback);
                            Debug.Log($"[UiFontRepair] {font.name}: bổ sung [{stillMissing}] vào fallback {fallback.name}");
                        }
                        else
                        {
                            Debug.LogError($"[UiFontRepair] {font.name} vẫn thiếu: [{stillMissing}]");
                        }
                    }
                }

                EditorUtility.SetDirty(font);
                AssetDatabase.SaveAssetIfDirty(font);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                Debug.Log($"[UiFontRepair] {font.name}: đã nạp {chars.Length} ký tự dùng trong UI.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[UiFontRepair] Xong.");
        }

        /// <summary>Gom ký tự mà mọi TMP text trong các scene của project thật sự hiển thị.</summary>
        private static Dictionary<TMP_FontAsset, SortedSet<char>> CollectUsedCharacters()
        {
            var needs = new Dictionary<TMP_FontAsset, SortedSet<char>>();

            foreach (string path in AllScenePaths())
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    foreach (TMP_Text text in scene.GetRootGameObjects()
                                 .SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)))
                    {
                        TMP_FontAsset font = text.font;
                        if (font == null) continue;

                        if (!needs.TryGetValue(font, out SortedSet<char> set))
                        {
                            set = new SortedSet<char>();
                            needs[font] = set;
                        }

                        foreach (char c in text.text)
                        {
                            if (char.IsControl(c)) continue;
                            set.Add(c);
                        }
                    }
                }
                finally
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            return needs;
        }

        private static IEnumerable<string> AllScenePaths()
        {
            // Chỉ scene nằm trong Build Settings: đó mới là UI thật của game, không gồm scene ví dụ.
            return EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .Where(path => File.Exists(path))
                .Distinct()
                .OrderBy(path => path, StringComparer.Ordinal);
        }
    }
}
