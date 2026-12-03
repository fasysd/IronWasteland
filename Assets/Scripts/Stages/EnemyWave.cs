using System;
using System.Collections.Generic;
using IronWasteland.Enemies;
using UnityEngine;

namespace IronWasteland.Stages
{
    /// <summary>
    /// Một nhóm quái trong 1 đợt: prefab nào, bao nhiêu con, rơi ở vùng nào.
    ///
    /// Các field giữ đúng tên cũ của <c>StageDefinition.EnemySpawn</c> để dữ liệu YAML
    /// đã lưu trong scene/asset đọc lại được mà không phải migrate tay.
    /// </summary>
    [Serializable]
    public class EnemyWaveSpawn
    {
        [Tooltip("Prefab quái (phải có EnemyBrain).")]
        public EnemyBrain Enemy;

        [Min(1)]
        public int Count = 1;

        [Min(0.01f)]
        public float SpeedMultiplier = 1f;

        [Tooltip("Để trống = rơi ở vùng spawn đầu tiên. Khai báo ZoneId thì quái rơi trong vùng khớp.")]
        public string ZoneId = string.Empty;
    }

    /// <summary>
    /// Một đợt quái của màn. Dữ liệu này do <see cref="EnemySpawner"/> trong scene sở hữu
    /// (không còn nằm trong StageDefinition / StageDirector).
    /// </summary>
    [Serializable]
    public class EnemyWave
    {
        [Tooltip("Tên hiển thị trong log/HUD, ví dụ W1, Đợt 2...")]
        public string Label = "Wave";

        [Tooltip("Giây thứ mấy kể từ lúc màn bắt đầu thì đợt thường xuất hiện. Với đợt chờ radar hoặc chờ mục tiêu, đây là số giây chờ SAU mốc đó.")]
        [Min(0f)]
        public float StartTime;

        [Tooltip("Nếu có, đợt này chỉ nổ sau khi trạm radar được gán đã kích hoạt; StartTime là số giây chờ tính từ lúc trạm bật.")]
        public RadarStation StartRadar;

        [Tooltip("Nếu đặt tên, đợt này chỉ nổ SAU KHI vật thể mục tiêu có id đó bị phá (xem DestructibleTarget). Khi dùng field này, StartTime là số giây CHỜ sau lúc mục tiêu bị phá, không phải mốc tuyệt đối.")]
        public string StartAfterTargetDestroyed = string.Empty;

        [Tooltip("Các nhóm quái của đợt.")]
        public List<EnemyWaveSpawn> Spawns = new List<EnemyWaveSpawn>();

        [Tooltip("Số quái ra mỗi cụm. 0 = ra cả đợt cùng lúc (kiểu cũ). Dùng để sân không bị dội.")]
        [Min(0)]
        public int ClusterSize = 5;

        [Tooltip("Giây giữa hai cụm. Cụm sau chỉ ra khi đủ giãn cách và chưa chạm trần quái sống.")]
        [Min(0f)]
        public float ClusterInterval = 4f;

        /// <summary>Tổng số quái của đợt (cộng Count các nhóm).</summary>
        public int TotalCount
        {
            get
            {
                int total = 0;
                if (Spawns == null) return total;
                for (int i = 0; i < Spawns.Count; i++)
                {
                    if (Spawns[i] != null) total += Mathf.Max(1, Spawns[i].Count);
                }
                return total;
            }
        }
    }
}
