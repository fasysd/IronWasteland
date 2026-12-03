# Chỉ số 12 quái thường — IronWasteland

Cập nhật: 29/11/2026
Nguồn: đọc trực tiếp từ `Assets/Prefabs/Enemies/Normal/*.prefab` (khối `stats` của `EnemyBrain`), không phải số ước lượng.

## Cách đọc bảng

| Khái niệm | Quy ước |
|---|---|
| Máu / Giáp / Sát thương | Số thô trong `EnemyStats` của prefab |
| Tốc độ | Số thô **÷ 100** = mét/giây (ví dụ 450 → 4,5 m/s) |
| Co-op | Máu quái **×2** khi bật co-op (`EnemySpawner.SetCoopMode`) |
| Giáp | Giảm sát thương theo **hàm log**, không phải trừ thẳng vào sát thương nhận vào |
| Sát thương quái | Dùng **nguyên số thô** (không chia 100 như tốc độ) |

## Bảng chỉ số hiện tại

| # | Quái | Máu | Giáp | Sát thương | Tốc độ (thô → m/s) | Hành vi chính | Ải có mặt |
|---|---|---|---|---|---|---|---|
| 1 | Ký Sinh Thiên Thạch | 30 | 0 | 50 | 340 → 3,40 | Lao vào Tank rồi **tự nổ**; sát thương diện rộng + làm chậm Tank | 1-1, 1-2, 1-3, 1-4 |
| 2 | Kiến Lửa Khổng Lồ | 95 | 5 | 45 | 310 → 3,10 | Cận chiến, kỹ năng đánh theo hồi chiêu ~2 giây | 2-1, 2-3, 2-4 |
| 3 | Xén Nước | 85 | 5 | 50 | 340 → 3,40 | Khóa hướng rồi **lao thẳng** tốc độ cao; trúng Tank thì đẩy văng rồi lùi giữ khoảng cách | 2-1, 2-3, 2-4 |
| 4 | Quái Vật Đầm Lầy | 95 | 6 | 55 | 300 → 3,00 | Lao vào mục tiêu, va chạm tạo **vùng đầm lầy** làm chậm | 2-2 |
| 5 | Xạ Thủ Tinh Thể | 50 | 4 | 28 | 280 → 2,80 | Bắn xa, đạn **xuyên qua** nhiều Tank trên một đường bay | 1-1, 1-2, 1-3, 1-4 |
| 6 | Quái Vật Thạch Anh | 55 | 3 | 9 | 280 → 2,80 | Bắn xa 3–5 viên xòe 30°; trúng nhiều viên thì sát thương tăng tiến 100→200% | 1-1, 1-2, 1-3, 1-4 |
| 7 | Tinh Linh Nghĩa Địa | 60 | 2 | 14 | 240 → 2,40 | Tuần tra theo waypoint, **rải vùng sát thương** liên tục trên đường đi | 1-2, 1-4 |
| 8 | Sao Đen | 95 | 4 | 28 | 0 → đứng yên | **Hồi máu** cho quái xung quanh bằng 100% sát thương của nó (+28 HP/3s) | 1-3, 2-2, 2-3, 2-4 |
| 9 | Nấm Độc Gai Thạch | 85 | 5 | 35 | 0 → đứng yên | Đứng yên, **tàng hình** (alpha 0,1); hiện hình và thả **vùng độc** tick liên tục | 2-2, 2-4 |
| 10 | Tinh Linh Sấm Sét Nhỏ | 65 | 2 | 50 | 270 → 2,70 | Đánh xa 5 m bằng sét, **dây chuyền** tối đa 2 mục tiêu | 2-2, 2-3, 2-4 |
| 11 | Mặt Trăng Đen | 65 | 5 | 8 | 290 → 2,90 | Lao vào tầm gần, phát xạ quanh thân | 1-1, 1-2, 1-3, 1-4 |
| 12 | Mặt Trời Đỏ | 160 | 8 | 80 | 80 → 0,80 | Đứng yên; đánh dấu vị trí Tank rồi gọi **vùng nổ** đếm ngược 2 giây; **đẻ Ký Sinh** định kỳ (30 HP / 50 ATK) | 2-3 |

Riêng 2-5 không có quái thường trong đợt — `D1onkBrain` tự sinh Tinh Linh Sấm Sét trong pha Bùng Nổ năng lượng.

## Đối chiếu trước / sau khi hạ độ khó

Bản gốc lấy từ commit `ab2a17d`. Máu giảm còn ~30%, giáp về 0–10, sát thương −25%, tốc độ −25%.

| Quái | Máu | Giáp | Sát thương | Tốc độ |
|---|---|---|---|---|
| Ký Sinh Thiên Thạch | 100 → **30** | 0 → **0** | 150 → **112** | 600 → **450** |
| Kiến Lửa Khổng Lồ | 420 → **130** | 30 → **9** | 130 → **97** | 550 → **412** |
| Xén Nước | 360 → **110** | 24 → **7** | 150 → **112** | 600 → **450** |
| Quái Vật Đầm Lầy | 380 → **115** | 35 → **10** | 180 → **135** | 550 → **412** |
| Xạ Thủ Tinh Thể | 200 → **60** | 25 → **8** | 75 → **56** | 500 → **375** |
| Quái Vật Thạch Anh | 220 → **66** | 15 → **5** | 50 → **37** | 500 → **375** |
| Tinh Linh Nghĩa Địa | 250 → **75** | 10 → **3** | 35 → **26** | 400 → **300** |
| Sao Đen | 450 → **135** | 18 → **6** | 166 → **124** | 0 → **0** |
| Nấm Độc Gai Thạch | 380 → **115** | 25 → **8** | 110 → **82** | 0 → **0** |
| Tinh Linh Sấm Sét Nhỏ | 260 → **78** | 10 → **3** | 170 → **127** | 450 → **338** |
| Mặt Trăng Đen | 260 → **80** | 50 → **10** | 15 → **11** | 500 → **375** |
| Mặt Trời Đỏ | 720 → **216** | 40 → **12** | 240 → **180** | 125 → **94** |

## Mục tiêu cân bằng đang áp

- Xe mặc định để đo là **Wall Titan L5**: ~21,5 sát thương mỗi đòn, bắn 0,6 giây/phát → mỗi quái thường chết trong **2–4 phát**.
- Mỗi đợt quái ra theo **cụm 5 con, cách 4 giây**, trần **16 con sống cùng lúc**.
- Thời lượng ải đã nới ×1,5 ở các ải đánh theo thời gian (1-1 135 s, 1-3 180 s, 1-4 270 s, 2-1 135 s, 2-3 195 s, 2-4 300 s, 2-5 360 s). Ải 1-2 và 2-2 giữ nguyên vì "sinh tồn N giây" chính là mục tiêu.

## Ghi chú kỹ thuật cần biết khi sửa số

1. **Bảng số nằm ở 2 nơi** và phải khớp nhau:
   - Prefab: `Assets/Prefabs/Enemies/Normal/*.prefab` (khối `stats`)
   - Công cụ sinh dữ liệu: `Assets/Editor/StageMissionAuthoring.cs` → `TrashBalanceTable` + menu **Iron Wasteland/Stages/Hạ độ khó quái thường (12 prefab)**
   Chạy lại menu sẽ ghi đè prefab bằng đúng bảng trong code — sửa prefab bằng tay mà không sửa bảng thì lần sau chạy menu sẽ mất.
2. **Có test canh số**: `Assets/Tests/EditMode/StageMissionSpecTests.cs` khẳng định máu/giáp/sát thương/tốc độ của 12 quái trong cả 9 ải. Sửa số mà không cập nhật test thì test đỏ.
3. **Ký Sinh do Mặt Trời Đỏ đẻ ra dùng bảng riêng**: prefab `MatTroiDo` có sẵn một Ký Sinh nhúng bên trong với **100 máu / 0 giáp / 150 sát thương**, không theo bảng cân bằng ở trên. Nếu muốn con này cũng "mỏng" thì phải sửa riêng khối đó trong prefab `MatTroiDo`.
4. **Quái tái dùng từ pool**: mọi trạng thái của lần sống trước (cờ đang thi triển kỹ năng, model bị ẩn, collider bị tắt) được xoá ở hook `EnemyBrain.OnRespawnReset()`. Thêm quái mới có trạng thái riêng thì phải override hook này, nếu không quái sẽ "đứng yên bất tử" sau khi tái sinh — đúng lỗi từng gặp ở Ký Sinh Thiên Thạch.
5. **Boss không nằm trong tài liệu này.** Năm boss giữ nguyên máu gốc: Bóng Ma Tử Địa 2.000, SeauBearus 1.800, Tử Thần Nguyên Tố 5.000, The2Face 8.000, D1ONK 10.000. Chỉ thêm component `DestructibleTarget` (id `boss`) để làm điều kiện thắng.

## Đường dẫn liên quan

- Prefab quái: `Assets/Prefabs/Enemies/Normal/`
- Script brain: `Assets/Scripts/Enemies/Normal/NormalEnemy_*.cs`
- Bảng cân bằng + công cụ: `Assets/Editor/StageMissionAuthoring.cs`
- Test canh số: `Assets/Tests/EditMode/StageMissionSpecTests.cs`
- Đặc tả ải: `docs/ManChoi.md`
