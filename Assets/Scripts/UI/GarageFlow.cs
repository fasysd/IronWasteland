using UnityEngine;

namespace IronWasteland.UI
{
    /// <summary>
    /// Ghi nhớ Garage đang được mở chồng lên lobby co-op để các màn hình con
    /// quay lại đúng chỗ thay vì tải lại scene và làm mất phiên mạng.
    /// </summary>
    public static class GarageFlow
    {
        /// <summary>True khi Garage được mở additive từ phòng co-op.</summary>
        public static bool OpenedFromLobby { get; set; }

        /// <summary>Scene đích khi rời Garage (ví dụ "StageSelect" khi mở từ màn chọn ải).</summary>
        public static string ReturnSceneName { get; set; }

        /// <summary>Lấy scene quay lại đã lưu (nếu có) và xoá sau khi dùng; nếu trống thì dùng fallback.</summary>
        public static string ConsumeReturnScene(string fallbackScene)
        {
            string target = string.IsNullOrEmpty(ReturnSceneName) ? fallbackScene : ReturnSceneName;
            ReturnSceneName = null;
            return target;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDefaults()
        {
            OpenedFromLobby = false;
            ReturnSceneName = null;
        }
    }
}
