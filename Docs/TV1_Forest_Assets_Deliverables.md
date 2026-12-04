# BOUNCE BASH — BÀN GIAO PHẦN VIỆC TV1 (PHẦN 3 & PHẦN 8)
**Phạm vi:** Map Rừng (`Forest0`, `Forest1`) + Asset Supplementation (`AS-01..AS-04`) + Bot & Anti-Elevator Respawn QA  
**Đối chiếu đặc tả:** GDD v1.0.1 (`Hình 1.4-02`, `Hình 1.5-03`, `Phụ lục B`) & Phân công ASS2 v1.3.

---

## 1. Thiết kế Map Rừng (`M-F0` & `M-F1`)

### 1.1. `M-F0` — `Jungle_Tier0` (`Rừng0 · Lối rễ (Nhập môn)`, Sector 1 — Tổ hợp A)
- Trại xuất phát rộng `340 px` (`E`) giới thiệu di chuyển `A/D`, tích lực tuần hoàn `Min–Max–Min`, bệ đáp rộng (`126–156 px`), cú wall-bounce tùy chọn bên tường phải `W` và tuyến leo dễ quan sát.
- **Tọa độ chính (`baseY = 0`):**
  - `E` (`320, -32, 340×24`) → `S1` (`164, -120, 144×16`) → `S2` (`350, -208, 144×16`) → `F` (`516, -292, 126×16`, bệ đỡ rơi cạnh `W` tại `586, -456`) → `R` (`350, -380, 156×16`, bệ nghỉ rộng) → `S3` (`168, -468, 140×16`) → `S4` (`352, -556, 136×16`, Recovery anchor) → `S5` (`184, -634, 128×16`) → `X` (`320, -700, 150×16`).
  - Nhánh phụ lấy Buff lệch tuyến: `B_ITEM` (`508, -468, 100×16`) đặt ứng viên `KineticNullifier`.
- **Bot NavGraph:** 9 node (`ENTRY → S1 → S2 → F → R → S3 → S4 → S5 → EXIT`), đã vượt hoàn chỉnh trong Godot 4.7.2 (`T7.1 PASS`).

### 1.2. `M-F1` — `Jungle_Tier1` (`Rừng1 · Vòm tán (Thử thách)`, Sector 2 — Tổ hợp B)
- Khoảng đáp hẹp hơn (`92–116 px`), tuyến leo chính nhanh hơn kèm 2 nhánh rẽ lấy item (`B1_ITEM` Recovery bên phải, `B2_BUFF` KineticNullifier rìa trái xa) và bệ phục kích `P_AMBUSH` (`516, -496`, ứng viên `DirectionLock`) sát tường nảy `W`.
- Tuân thủ GDD v1.0.1 §1.4.2: đá rêu chỉ là hình thức, **không dùng bề mặt trơn `L`** trong Rừng.
- **Bot NavGraph:** 9 node (`ENTRY → S1 → S2 → F → R → S3 → S4 → S5 → EXIT`), đã vượt hoàn chỉnh trong Godot 4.7.2 (`T7.2 PASS`).

---

## 2. Kiểm kê & Bổ sung Tài nguyên (`AS-01`, `AS-02`, `AS-03`, `AS-04`)

### 2.1. Kết quả kiểm kê (`AS-01`) & Xử lý thiếu hụt (`AS-02`, `AS-03`)
| Nhóm tài nguyên | Trạng thái trước | Hành động bổ sung / chuẩn hóa |
|---|---|---|
| **Tileset Núi đá & Bề mặt `L`/`T`** | Chỉ có 6 ô đơn giản (`96×16`), đá núi phẳng thiếu khối & thiếu ô riêng cho bệ trơn `L` và bệ sập `T`. | Nâng cấp [sector_tileset.png](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Sprites/Tilesets/sector_tileset.png) lên **8 ô `128×16` chuẩn DB32** cùng viền tối `#141013` (Cột 0–1 Rừng, 2–3 Núi đá vát khối mới, 4–5 Đền cổ, 6 Bề mặt trơn `L`, 7 Bệ sập nứt `T`). |
| **Icon Buff / Debuff / Recovery** | **Lỗi nghiêm trọng:** 4 PNG cũ rỗng 0 pixel hiển thị; thiếu hẳn `icon_recovery.png`. | Dựng mới 4 icon `32×32` nét có viền tối (`icon_kinetic_nullifier.png`, `icon_direction_lock_left.png`, `icon_direction_lock_right.png`, `icon_recovery.png`). |
| **Nhân vật Male & Female 32×32** | Có đủ `idle`, `move`, `charge` 3 hướng (East/West/South); `female_charge_*` đã kiểm tra đúng tỉ lệ chân neo `32×32` khớp collider `14×24`. | Giữ nguyên tệp nguồn `32×32` native (nearest-neighbor). |
| **Phối màu nhận diện P1–P4** | Mới chỉ đổi màu thẻ tag trên đầu, trang phục nhân vật giống hệt nhau. | Bổ sung shader [player_accent.gdshader](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Assets/Shaders/player_accent.gdshader) tự nhuộm khăn/chi tiết điểm nhấn theo bảng màu `P1 Đỏ / P2 Xanh dương / P3 Xanh lá / P4 Vàng` mà không sửa PNG gốc. |
| **Props môi trường nền** | Chỉ vẽ 4 thanh dọc giống nhau ở cả 3 theme. | Tách nền đặc trưng từng theme trong [SectorModule.cs](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Scripts/Level/SectorModule.cs): thân cây & dây leo (Rừng), dãy núi đá nhọn & vân vách (Núi đá), cột đền & bệ thờ (Đền cổ) — nằm tuyệt đối sau lớp địa hình, không che chân nhân vật. |

### 2.2. Asset Register — Hình ảnh (`AS-04`)
| File | Nguồn | Giấy phép | Có dùng AI? | Trạng thái | Nơi dùng |
|---|---|---|---|---|---|
| `Assets/Sprites/Characters/male_*.png` | Nhóm tự dựng qua PixelLab.ai (tham khảo tỉ lệ Greg, không dùng sprite gốc) | Dự án nhóm / AI-assisted | Có (PixelLab.ai) | Đã duyệt | `PlayerController` |
| `Assets/Sprites/Characters/female_*.png` | Nhóm tự dựng qua PixelLab.ai | Dự án nhóm / AI-assisted | Có (PixelLab.ai) | Đã kiểm chứng baseline | `PlayerController` |
| `Assets/Sprites/Tilesets/sector_tileset.png` | Tự vẽ pixel-art DB32 (128×16, 8 tiles) tham khảo định hướng OPP | CC0 / Tự tạo cho dự án | Không | Đã duyệt | `SectorModule` (cả 3 theme) |
| `Assets/Sprites/Icons/icon_*.png` | Tự vẽ pixel-art DB32 (32×32, 4 icons) | CC0 / Tự tạo cho dự án | Không | Đã duyệt | `ItemSystem` & `GameHud` |
| `Assets/Sprites/Props/elixir.png` | Pixel-art gốc dự án (32×32) | CC0 / Tự tạo cho dự án | Không | Đã duyệt | `GoalZone` |
| `Assets/Shaders/player_accent.gdshader` | Tự viết Godot CanvasItem shader | MIT / Tự tạo cho dự án | Không | Đã duyệt | `PlayerController` (P1–P4) |

---

## 3. Kiểm chứng Bot & Respawn Chống "Thang Máy" (Phần 8 TV1)
- `T7.1 [PASS]`: Bot leo trọn vẹn `Forest0` (`Entry → Exit`) bằng input hợp lệ.
- `T7.2 [PASS]`: Bot leo trọn vẹn `Forest1` (`Entry → Exit`) bằng input hợp lệ.
- `T7.3 [PASS]`: Kiểm chứng `LivesRespawnSystem` chống lợi dụng tụt hậu ("thang máy"): người tụt hậu rơi khỏi đáy camera luôn hồi sinh ở bệ hợp lệ **thấp hơn hoặc ngang Leader**, không bao giờ được đẩy vượt lên trên Leader (`LeaderY = -380`, `TrailingRespawnY = -292`).
