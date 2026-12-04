# BOUNCE BASH — BÀN GIAO PHẦN VIỆC TV3 (PHẦN 5 & PHẦN 8)
**Owner:** TV3 (Nguyễn Bảo Thiên — 2313215)  
**Phạm vi:** Map Đền (`Đền0` — Sector 3) + GoalZone/Roof Cap + UI/UX Fine-Tuning + PvE vs Bot (Menu/HUD/Temple NavGraph)  
**Đối chiếu đặc tả:** GDD v1.0.1 (`Bounce_Bash_GDD_v1.0.1.pdf`, `Change_Notes_v1.0.1.md`) & Phân công ASS2 v1.3.

---

## 1. Thiết kế Map Đền (`Đền0` — Sector 3) · `M-T`

### 1.1. Nguyên tắc & Kiến trúc đối xứng hai cánh (bám Hình 1.4-04 GDD v1.0.1)
- **Kích thước chuẩn module:** `640 × 720 px`, nối khớp trực tiếp với `Exit` Sector 2 (`X = 320, Y_prev = -700` → `Entry E` tại `X = 320, Y_local = -32`, chênh cao `ΔY = 52 px`).
- **Tầng dưới (Lower Temple):** Cửa vào `E`, bệ đỡ rơi `F_BOT`, hai cánh đối xứng `S1_L/S1_R → S2_L/S2_R` tách bởi cột nảy trung tâm `W_MID`, kèm nhánh phụ lệch tuyến `I_L` (Direction Lock) sát tường trái.
- **Sảnh trung tâm (`R`):** Bệ nghỉ & phân luồng rộng (`132 px`), đặt ứng viên `Kinetic Nullifier`.
- **Đấu trường đỉnh Đền (Upper Arena — 100% nằm gọn trong khung `Roof Cap` `Y_local ∈ [-720, -360]`):**
  - Hai bệ đỡ rơi **`F_L` & `F_R`** ở `Y_local = -412` (cao hơn mép đáy camera `52 px > RespawnSafeMarginBottom = 48 px`), hứng người chơi bị húc khỏi `GoalZone` / `S4` / `S3` và mở đường quay lại `F → S3 → S4 → G`.
  - Hai vách nảy biên **`W_L` & `W_R`** hỗ trợ cú bật tường lên `S4`/`G`.
  - Đà trần trung tâm **`C`** chặn nhảy thẳng từ sảnh `R` lên `G`, ép người chơi vòng hai cánh.
  - **Bệ sập `T` (`CollapsingPlatform`)** đặt tại rìa trái ngoài (`x = 78, y = -492`) làm đường tắt rủi ro — **không bao giờ khóa đồng thời cả hai đường vào `GoalZone`**, không trừ HP trực tiếp, không đăng ký làm bệ respawn (`Ready → Triggered 1.5s → Collapsed 4.0s → Restoring 0.5s [hoãn nếu chồng collider] → Ready`).
  - **Bề mặt trơn nhẹ `L` (`LowFrictionL`)** trên `S4_L` & `S4_R` (viền sáng cyan-vàng dễ nhận diện) tăng yêu cầu kiểm soát đà trước khi nhảy vào `GoalZone`.
  - **Đài bảo vật `G` (`GoalZone`)** rộng `156 px` tại `Y_local = -594`, mở cả hai mép trái/phải để đối kháng húc văng, đặt hoàn toàn bên dưới thanh Top HUD `42 px` (`Y_local = -720..-678`) và xà đỉnh `ROOF_CAP` (`-676..-662`).

### 1.2. Bảng tọa độ Entry / Exit / Platforms / Traps / Anchors (`Sector 3: baseY = -1440`)

| Ký hiệu | Loại | Tâm X (px) | Đỉnh Y_local (px) | Rộng × Cao (px) | Tính chất / Ghi chú |
|---|---|---:|---:|---:|---|
| `E` | Entry | 320 | -32 | 160 × 16 | Cửa nối chuẩn từ Exit Sector 2 (`ΔY = 52 px`), Respawn hợp lệ |
| `F_BOT` | Recovery `F` | 320 | -84 | 84 × 14 | Bệ đỡ hụt tầng dưới (thu gọn để không cản cú nhảy từ mép `E`) |
| `S1_L` / `S1_R` | Climb `S` | 132 / 508 | -122 | 104 × 16 | Bậc leo cánh dưới đối xứng |
| `I_L` | Off-route Item | 56 | -206 | 48 × 14 | Nhánh phụ lấy `DirectionLock` (`x=56, y=-228`), tách khỏi cung nhảy `S1→S2` |
| `W_MID` | Bounce Wall `W` | 320 | -290 | 26 × 138 | Cột nảy chia đôi hai cánh tầng dưới |
| `S2_L` / `S2_R` | Climb `S` | 212 / 428 | -214 | 88 × 16 | Không chồng ngang với `R` (zero head-bonk) |
| `R` | Sanctuary `R` | 320 | -314 | 132 × 16 | Sảnh nghỉ & phân luồng + ứng viên `KineticNullifier` (`320, -338`) |
| `F_L` / `F_R` | Recovery `F` | 122 / 518 | -412 | 120 × 16 | Hứng rơi từ `G`/`S4`/`S3`, nằm trong `Roof Cap` safe margin (`52 px`) + ứng viên `Recovery` (`558, -434`) |
| `W_L` / `W_R` | Bounce Wall `W` | 52 / 588 | -608 | 20 × 148 | Vách nảy biên tầng đỉnh |
| `S3_L` / `S3_R` | Climb `S` | 232 / 408 | -474 | 84 × 16 | Bậc hồi phục chính từ `F_L`/`F_R` quay lại đỉnh |
| `T` | Trap (Bệ sập) | 78 | -492 | 44 × 14 | Đường tắt rìa trái; chu kỳ `1.5s / 4.0s / 0.5s`; không đăng ký respawn |
| `C` | Ceiling Block `C` | 320 | -524 | 96 × 20 | Chặn nhảy thẳng giữa, ép vòng hai cánh |
| `S4_L` / `S4_R` | Climb `S` + `L` | 140 / 500 | -534 | 92 × 16 | Bề mặt ma sát thấp `LowFrictionL`, đủ quãng trượt an toàn |
| `G` | GoalZone Pedestal | 320 | -594 | 156 × 18 | Mở 2 mép; vùng giữ `150 × 56 px`, Lọ thuốc Elixir ở tâm |
| `ROOF_CAP` | Roof Cap Limit | 320 | -676 (Cap `-720`) | 576 × 14 | Khóa camera ở `TopEdgeY = -2160`, giữ trọn `G`, `S4`, `S3`, `F_L/F_R` |

### 1.3. Directed Bot Navigation Graph (`Đền0` — ASS2 §8 TV3)
- **Nodes (14):** `S2_ENTRY`, `S2_F_BOT`, `S2_S1_L`, `S2_S1_R`, `S2_S2_L`, `S2_S2_R`, `S2_R`, `S2_F_L`, `S2_F_R`, `S2_S3_L`, `S2_S3_R`, `S2_S4_L`, `S2_S4_R`, `S2_GOAL`.
- **Tuyến leo chính (2 cánh đối xứng):** `ENTRY → S1 → S2 → R → F → S3 → S4 → GOAL`.
- **Tuyến quay lại sau tranh chấp (`RecoveryReturn`):** `F_L → S3_L → S4_L → GOAL` và `F_R → S3_R → S4_R → GOAL` (bot chạy `BotController` FSM + A*, chỉ xuất input hợp lệ vào `PlayerController`, không teleport).

---

## 2. Báo cáo Kiểm thử GoalZone, Roof Cap & Vật lý Đền (`M-T-QA`)

Scene kiểm thử tự động: `Scenes/TempleQaTest.tscn` (`Scripts/QA/TempleQaSuite.cs`), chạy trên **Godot 4.7.2 Mono** thật (`--headless`).

### Kết quả kiểm chứng: **29 / 29 PASS (0 FAIL)**
| Nhóm test | Hạng mục kiểm chứng | Kết quả |
|---|---|---|
| **T1 (Roof Cap & HUD)** | Solo auto-scroll dừng tại Roof Cap (`Top=-2160, Bottom=-1800`); hộp GoalZone (`Top=-2090`) nằm dưới Top HUD `42px` (`-2118`); `F_L/F_R` (`-1852`) nằm trong safe margin (`≤ -1848`); toàn bộ `G, S4, S3, F` nằm gọn trong khung cuối. | **4/4 PASS** |
| **T2 (GoalZone 2–4 vị trí)** | Solo chạm Elixir thắng ngay (D-05); Default bắt đầu `10.0s` (D-01); 1 người giữ đếm lùi `10s→7s`; 2 người & 4 người vào kích hoạt `CONTESTED` tạm dừng bảo toàn đúng `7.0s`; đối thủ rời vùng tiếp tục đếm `7s→5s`; húc người giữ ra khỏi vùng đặt lại `10.0s`; giữ đủ `10.0s` thắng. | **8/8 PASS** |
| **T3 (Bệ sập `T`)** | Đứng lên chuyển `Triggered`; rời bệ vẫn đếm chung `1.5s → Collapsed`; sau `4.0s → Restoring`; có collider chồng lên → hoãn bật collider; khi hết chồng → `Ready`. | **6/6 PASS** |
| **T4 (Charge & Lock D-08/09)** | Tích lực tuần hoàn `Min→Max→Min` (`0.6s/0.6s`, không plateau); nhả Jump khi không giữ A/D → hủy nhảy (không nhảy thẳng); nhả Jump về hướng bị Direction Lock → hủy nhảy (không tự đảo hướng). | **4/4 PASS** |
| **T5 (Bot & Đường leo Đền)** | Bot di chuyển thuần vật lý (`maxStep = 7.88 px/tick`, không teleport); Bot tự leo tuyến hồi phục cánh Trái `F_L→S3_L→S4_L→G` và kích hoạt `CONTESTED`; tự leo cánh Phải `F_R→S3_R→S4_R→G`; tự leo trọn vẹn toàn Đền `E→G`. | **4/4 PASS** |
| **T6 (Respawn & Camera)** | Rơi mép dưới trừ 1 lượt & hồi sinh ngay `0s` (D-07); bật `Ghost 1.0s`, mất `KineticNullifier`, giữ nguyên `DirectionLock`; Camera giữ High-water Mark không hạ xuống. | **3/3 PASS** |

### Các lỗi thiết kế map thực tế đã phát hiện & xử lý trong QA
1. **Cấn mép `S3 → S4`:** Trước khi chỉnh, `S3_L` và `S4_L` chồng ngang khiến người nhảy chạm cạnh phải `S4_L` và bị dội ngược. Đã tách tọa độ ngang (`S3_L [190..274]`, `S4_L [94..186]`) và mở rộng quãng trượt `LowFrictionL` trên `S4`.
2. **Đụng đầu vào `T` và `I_L`:** Vị trí cũ của `T` và `I_L` nằm trong hình nón nhảy từ `F_L → S3_L` và `S1_L → S2_L`. Đã dịch `T` sát cánh ngoài trái (`x=78, y=-492`) và `I_L` sát tường trái (`x=56, y=-206`).
3. **Đụng đầu vào `F_BOT` từ `E`:** Đã thu gọn `F_BOT` (`w=84`) để tạo khoảng cất cánh thoáng hai bên `E`.

---

## 3. UI/UX Audit & Fine-Tuning (`UI-01`, `UI-02`, `UI-03`, `UI-04`)

### 3.1. Bảng so sánh Trước / Sau kiểm kê UI
| Hạng mục | Trước tinh chỉnh (v0.9.2 baseline) | Sau tinh chỉnh TV3 (v1.0.1) |
|---|---|---|
| **Icon vật phẩm / HUD** | **LỖI NGHIÊM TRỌNG:** Cả 4 file PNG trong `Assets/Sprites/Icons/` đều rỗng (0 pixel hiển thị) → vật phẩm & icon trạng thái tàng hình! | Đã dựng mới 4 icon pixel-art 32×32 chuẩn DB32 có viền tối: `icon_kinetic_nullifier.png`, `icon_direction_lock_left.png`, `icon_direction_lock_right.png`, `icon_recovery.png`. |
| **Luồng Menu chính** | Chưa có submenu `PvE vs Bot`; còn gắn `Quick Match` (đã đẩy ra Future Decision ở v1.0.1); nền đơn sắc phẳng. | Khớp Wireframe GDD Fig 1.6-02..09: nền Đền cổ đêm trăng + rừng thông + nút viền vàng/cyan; `Một người → Solo / PvE vs Bot / Local 2P QA / QA Đền0`; bỏ Quick Match khỏi baseline. |
| **Phòng chờ LAN (Lobby)** | Chưa có nút Bot Fill; không phân biệt Human vs AI Bot. | Bổ sung `+ THÊM BOT` / `- XÓA BOT` cho Host (tối đa 4 slot), nhãn rõ `[HUMAN]` vs `[AI/BOT]`, đồng bộ `isBot` qua RPC LAN. |
| **Màn hình Cài đặt** | Dùng nút bật/tắt đơn giản; thiếu thanh trượt Nhạc nền & Độ sáng. | Khớp Fig 1.6-06: thanh trượt `HSlider` thật cho Nhạc nền, Hiệu ứng SFX, Độ sáng (áp dụng trực tiếp lên màn hình), bật/tắt quỹ đạo nhảy, chọn Nam/Nữ, chú thích điều khiển mới (A/D + Space + Hủy). |
| **HUD trong trận** | GoalZone vẫn `5.0s`; thanh charge không báo pha tăng/giảm tuần hoàn; còn icon khóa nhảy thẳng; thiếu thời gian còn lại trên icon Buff/Debuff; thiếu Spectator & Toast. | Top strip gọn `36 px` (`y=4..40`), tuyệt đối không che chân nhân vật/mép bệ/GoalZone; hiển thị 3 tim (không thanh HP), thẻ `P1..P4` / `P2·AI`, đồng hồ `10.0s`, thanh charge tuần hoàn (`▲`/`▼` + `◄`/`►`, không nhảy thẳng), icon + số giây đếm ngược Buff/Debuff, banner `TRANH CHẤP` nổi bật, thanh `SPECTATOR` khi bị loại, toast micro-feedback tự mờ & fade chuyển cảnh. |

### 3.2. Checklist Readability (`UI-02`)
- [x] Độ phân giải native `640×360` scale nguyên (`1280×720`): mọi chữ, tim, đồng hồ, tag đọc rõ không vỡ mờ.
- [x] Tương phản màu `P1 Đỏ (#e63946)`, `P2 Xanh dương (#3a86ff)`, `P3 Xanh lá (#2a9d8f)`, `P4 Vàng (#ffbe0b)` trên nền tối có viền & thanh màu trái đọc tốt trên cả 3 theme: Rừng (`#112318`), Núi đá (`#161925`), Đền cổ (`#1e131a`).
- [x] Top HUD giới hạn tuyệt đối trong `40 px` đỉnh màn hình; không che chân nhân vật, không che mép bệ, không che nhãn/lọ thuốc GoalZone ở Roof Cap.
- [x] Biểu thị rõ `HUMAN` vs `AI/BOT`, trạng thái `GHOST`, `LOẠI (SPECTATOR)`, `CONTESTED`, `BỊ KHÓA / GIỮ A/D`.

---

## 4. Phối hợp nhóm (`UI-04`) & Hướng dẫn quay Clip Playtest

- **Phối hợp TV1:** Đã sửa 4 icon 32×32 trong `Assets/Sprites/Icons/` và cập nhật `LivesRespawnSystem` theo `Main/Aux1/Aux2` + `Respawn Delay = 0s` + `Ghost 1.0s`; TV1 có thể thay/nghiệm thu bộ icon mới hoặc kiểm chứng anti-elevator với `Recovery Buff`.
- **Phối hợp TV2:** Các event âm–hình (charge pitch đổi theo pha tăng/giảm, jump release thật, bounce cooldown, fall/respawn, collapsing trap warn/collapse/restore, GoalZone hold/contested/victory) đã gắn gọn qua `GameSession.PlaySfx(...)` để TV2 thay file âm thanh cuối & cân bus `Music/SFX/Voice`.
- **Cách mở nhanh để quay Clip Playtest / Screenshot (trong Godot 4.7 Mono):**
  1. Mở dự án trong `Godot_mono.app` → chạy `Scenes/Main.tscn` (`F5`).
  2. Chụp bộ màn hình UI mới: `01 / Menu Chính` → `01B / Một Người` → `03 / Phòng LAN (có Bot Fill)` → `05 / Cài Đặt`.
  3. Chọn **`MỘT NGƯỜI → QA ĐỀN0 & GOALZONE (3 NHÂN VẬT)`** (hoặc nhấn phím **`F9`** khi đang chơi ở bất kỳ mode nào) để nhảy thẳng lên sảnh Đền0 quay clip kiểm thử `GoalZone 10s`, `CONTESTED`, `Bệ sập T`, bề mặt trơn `L`, đường quay lại từ `F_L/F_R` và `Roof Cap`!
  4. Chạy lại bộ test tự động bất kỳ lúc nào:
     ```bash
     /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path . res://Scenes/TempleQaTest.tscn
     ```
