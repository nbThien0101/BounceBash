# BOUNCE BASH — BÀN GIAO PHẦN VIỆC TV1 (PHẦN 3 & PHẦN 8)
**Phạm vi:** Map Rừng (`Forest0`, `Forest1`) + Asset Supplementation (`AS-01..AS-04`) + Bot & Anti-Elevator Respawn QA  
**Đối chiếu đặc tả:** GDD v1.0.1 (`Hình 1.4-02`, `Hình 1.5-03`, `Phụ lục B`) & Phân công ASS2 v1.3.

---

## 1. Thiết kế Map Rừng (`M-F0` & `M-F1`)

### 1.1. `M-F0` — `Jungle_Tier0` (`Rừng0 · Lối rễ (Nhập môn)`, Sector 1 — Tổ hợp A)
- Trại xuất phát rộng `360 px` (`E`, đặt Lều thám hiểm OPP & đèn lồng trại), giới thiệu di chuyển `A/D`, tích lực tuần hoàn `Min–Max–Min`, bệ đáp rộng (`120–156 px`) lợp gỗ-cỏ rêu 3-slice OPP, cầu dây treo OPP ở bệ nghỉ `R`, cú wall-bounce tùy chọn bên tường phải `W` và bước áp đỉnh lệch tâm `S5` (`176, -648`) bật thẳng lên Cổng Đá Sector 2 (`320, -738`) mà **không bị chồng đôi bệ Exit/Entry**.
- **Tọa độ chính (`baseY = 0`):**
  - `E` (`320, -24, 360×24`) → `S1` (`164, -114, 144×16`) → `S2` (`350, -204, 144×16`) → `F` (`516, -290, 126×16`, bệ đỡ rơi cạnh `W` tại `586, -456`) → `R` (`350, -378, 156×16`, bệ nghỉ cầu dây OPP) → `S3` (`168, -468, 140×16`) → `S4` (`352, -556, 136×16`, Recovery anchor) → `S5 / EXIT` (`176, -648, 120×16`).
  - Nhánh phụ lấy Buff lệch tuyến: `B_ITEM` (`508, -468, 100×16`) đặt ứng viên `KineticNullifier`.
- **Bot NavGraph:** 8 node (`ENTRY → S1 → S2 → F → R → S3 → S4 → EXIT`) nối trực tiếp lên `S1_ENTRY` (`320, -738`), đã vượt hoàn chỉnh (`T7.1 PASS`, `T9.1 PASS`).

### 1.2. `M-F1` — `Jungle_Tier1` (`Rừng1 · Vòm tán (Thử thách)`, Sector 2 — Tổ hợp B)
- Khởi đầu bằng **Cổng Đá Thống Nhất `E`** (`320, -18, 184×18`) trang trí vòm đá OPP & đèn đuốc đôi, khoảng đáp hẹp hơn (`96–116 px`), tuyến leo chính nhanh hơn kèm 2 nhánh rẽ lấy item (`B1_ITEM` Recovery bên phải, `B2_BUFF` KineticNullifier rìa trái xa), bệ phục kích `P_AMBUSH` (`516, -496`, ứng viên `DirectionLock`) sát tường nảy `W`, và kết thúc ở bước áp đỉnh lệch tâm `S5 / EXIT` (`472, -648`) bật thẳng lên **Cổng Đền Cổ** (`320, -1458`).
- Tuân thủ GDD v1.0.1 §1.4.2: đá rêu chỉ là hình thức, **không dùng bề mặt trơn `L`** trong Rừng.
- **Bot NavGraph:** 8 node (`ENTRY → S1 → S2 → F → R → S3 → S4 → EXIT`) nối liền mạch từ `Mountain0` sang `Temple`, đã vượt hoàn chỉnh (`T7.2 PASS`, `T9.2 PASS`).

---

## 2. Kiểm kê & Bổ sung Tài nguyên (`AS-01`, `AS-02`, `AS-03`, `AS-04`)

### 2.1. Kết quả kiểm kê (`AS-01`) & Nâng cấp Đồng bộ Ngôn ngữ Hình ảnh OPP (`AS-02`, `AS-03`)
| Nhóm tài nguyên | Trạng thái trước | Hành động bổ sung / chuẩn hóa |
|---|---|---|
| **Tileset Bệ Đứng & Vách Nảy 3 Map** | Dùng khối gạch 16×16 lặp lại đơn điệu, 3 map nhìn giống nhau. | Tích hợp trực tiếp bộ tài nguyên chính thức **Open Pixel Project (OPP — CC0 Public Domain, đúng nguồn GDD §1.6.1)** gồm 9 tileset & 3 prop sheets vào `Assets/Sprites/Tilesets/OPP/` và `Assets/Sprites/Props/OPP/`. Đóng gói thành atlas 3-slice sắc nét [opp_platform_kits.png](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Sprites/Tilesets/opp_platform_kits.png) (5 bộ riêng biệt: **Rừng rêu-đất**, **Đá núi trần không cỏ**, **Phiến Đền chạm vàng**, **Đá băng trơn `L`**, **Bệ sập đất nung nứt `T`**) và [opp_wall_kits.png](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Sprites/Tilesets/opp_wall_kits.png) (3 cột vách nảy riêng từng map). |
| **Background Dọc 3 Map & Seam chuyển cảnh** | Nền tô màu đơn sắc với vài thanh kẻ dọc; mép nối giữa 2 map bị cắt ngang thô, chồng bệ `Exit(-700)` lên `Entry(-32)` và đè chữ watermark. | Tạo 3 background pixel-art dọc `320×360` (scale nguyên 2× nearest-neighbor lên `640×720`) phân biệt rõ khí quyển: [bg_jungle.png](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Sprites/Backgrounds/bg_jungle.png) (rừng ngọc lục bảo, tia nắng, thác nước), [bg_mountain.png](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Sprites/Backgrounds/bg_mountain.png) (hẻm núi đá chạng vạng, tuyết, tinh thể xanh), [bg_temple.png](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Sprites/Backgrounds/bg_temple.png) (nội thất Đền cấm đỏ tía–vàng cổ vươn tới giếng trời trăng sao). Kết hợp **12 dải chuyển sắc khí quyển** ở mép nối, **Cổng Đá/Cổng Đền OPP**, đá khóa vách biên và bảng hiệu cổng sạch gọn trong [SectorModule.cs](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Scripts/Level/SectorModule.cs). |
| **Icon Buff / Debuff / Recovery** | **Lỗi nghiêm trọng:** 4 PNG cũ rỗng 0 pixel hiển thị; thiếu hẳn `icon_recovery.png`. | Dựng mới 4 icon `32×32` nét có viền tối (`icon_kinetic_nullifier.png`, `icon_direction_lock_left.png`, `icon_direction_lock_right.png`, `icon_recovery.png`). |
| **Nhân vật Male & Female 32×32** | Có đủ `idle`, `move`, `charge` 3 hướng (East/West/South); `female_charge_*` đã kiểm tra đúng tỉ lệ chân neo `32×32` khớp collider `14×24`. | Giữ nguyên tệp nguồn `32×32` native (nearest-neighbor). |
| **Phối màu nhận diện P1–P4** | Mới chỉ đổi màu thẻ tag trên đầu, trang phục nhân vật giống hệt nhau. | Bổ sung shader [player_accent.gdshader](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Shaders/player_accent.gdshader) tự nhuộm khăn/chi tiết điểm nhấn theo bảng màu `P1 Đỏ / P2 Xanh dương / P3 Xanh lá / P4 Vàng` mà không sửa PNG gốc. |
| **Props môi trường nền** | Chỉ vẽ 4 thanh dọc giống nhau ở cả 3 theme. | Dùng trực tiếp props CC0 của OPP trong [SectorModule.cs](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Scripts/Level/SectorModule.cs): Lều thám hiểm + Đèn lồng (Trại xuất phát), Cầu dây + Dương xỉ (Rừng), Cụm tinh thể pha lê xanh + Vòm đá (Núi đá), Cổng Đền cổ + Dây leo cột + Đèn lồng vàng (Đền cổ) — vẽ tuyệt đối sau lớp địa hình & nhân vật. |

### 2.2. Asset Register — Hình ảnh (`AS-04`, tuân thủ Phụ lục B GDD v1.0.1)
| File | Nguồn | Giấy phép | Có dùng AI? | Trạng thái | Nơi dùng |
|---|---|---|---|---|---|
| `Assets/Sprites/Characters/male_*.png` | Nhóm tự dựng qua PixelLab.ai (tham khảo tỉ lệ Greg, không dùng sprite gốc) | Dự án nhóm / AI-assisted | Có (PixelLab.ai) | Đã duyệt | `PlayerController` |
| `Assets/Sprites/Characters/female_*.png` | Nhóm tự dựng qua PixelLab.ai | Dự án nhóm / AI-assisted | Có (PixelLab.ai) | Đã kiểm chứng baseline | `PlayerController` |
| `Assets/Sprites/Tilesets/OPP/*.png` (9 tệp) | **Open Pixel Project** (`openpixelproject.com`, GDD §1.6.1) | **CC0 Public Domain** | Không | Đã duyệt & import | `SectorModule`, tạo atlas |
| `Assets/Sprites/Props/OPP/*.png` (3 tệp) | **Open Pixel Project** (`openpixelproject.com`, GDD §1.6.1) | **CC0 Public Domain** | Không | Đã duyệt & import | `SectorModule` (Lều, Đèn, Cầu, Pha lê, Cây) |
| `Assets/Sprites/Tilesets/opp_platform_kits.png` | Trích xuất & ghép 3-slice 5 hàng từ bộ OPP CC0 | **CC0 Public Domain** | Không | Đã duyệt & import | `SectorModule` & `CollapsingPlatform` |
| `Assets/Sprites/Tilesets/opp_wall_kits.png` | Trích xuất & ghép 3 cột vách nảy từ bộ OPP CC0 | **CC0 Public Domain** | Không | Đã duyệt & import | `SectorModule` (Vách nảy `W`, `C`, `ROOF_CAP`) |
| `Assets/Sprites/Backgrounds/bg_jungle.png` | Tạo minh họa pixel-art bằng AI + hậu kỳ nearest-neighbor `320×360` cân tương phản DB32 | Dự án nhóm / AI-assisted | **Có (AI-generated + xử lý hậu kỳ)** | Đã duyệt & import | `SectorModule` (Rừng0 / Rừng1) |
| `Assets/Sprites/Backgrounds/bg_mountain.png` | Tạo minh họa pixel-art bằng AI + hậu kỳ nearest-neighbor `320×360` cân tương phản DB32 | Dự án nhóm / AI-assisted | **Có (AI-generated + xử lý hậu kỳ)** | Đã duyệt & import | `SectorModule` (Núi0 / Núi1) |
| `Assets/Sprites/Backgrounds/bg_temple.png` | Tạo minh họa pixel-art bằng AI + cắt viền đáy + hậu kỳ nearest-neighbor `320×360` | Dự án nhóm / AI-assisted | **Có (AI-generated + xử lý hậu kỳ)** | Đã duyệt & import | `SectorModule` (Đền0) |
| `Assets/Sprites/Icons/icon_*.png` | Tự vẽ pixel-art DB32 (32×32, 4 icons) | CC0 / Tự tạo cho dự án | Không | Đã duyệt | `ItemSystem` & `GameHud` |
| `Assets/Sprites/Props/elixir.png` | Pixel-art gốc dự án (32×32) | CC0 / Tự tạo cho dự án | Không | Đã duyệt | `GoalZone` |
| `Assets/Shaders/player_accent.gdshader` | Tự viết Godot CanvasItem shader | MIT / Tự tạo cho dự án | Không | Đã duyệt | `PlayerController` (P1–P4) |

---

## 3. Kiểm chứng Bot, Seam Liền Mạch & Respawn Chống "Thang Máy" (Phần 8 TV1)
- `T7.1 [PASS]`: Bot leo trọn vẹn `Forest0` (`Entry → Exit`) bằng input hợp lệ.
- `T7.2 [PASS]`: Bot leo trọn vẹn `Forest1` (`Entry → Exit`) bằng input hợp lệ.
- `T7.3 [PASS]`: Kiểm chứng `LivesRespawnSystem` chống lợi dụng tụt hậu ("thang máy"): người tụt hậu rơi khỏi đáy camera luôn hồi sinh ở bệ hợp lệ **thấp hơn hoặc ngang Leader**, không bao giờ được đẩy vượt lên trên Leader (`LeaderY = -380`, `TrailingRespawnY = -290`).
- `T9.1 & T9.2 [PASS]`: Bot leo thông suốt **cả 2 tổ hợp tháp 3 Sector hoàn chỉnh** (`Forest0 → Seam1 → Mountain1 → Seam2 → Temple GoalZone` và `Mountain0 → Seam1 → Forest1 → Seam2 → Temple GoalZone`) không kẹt seam, không cấn góc.
