# Bounce Bash — Greybox & QA/QC 4 Chunk Rừng / Núi

Tài liệu nghiệm thu kỹ thuật cho 4 chunk Challenge (40 × 20 tile) theo bản vẽ `Bounce_Bash_Draft_Rung_Nui_QAQC.pdf`, đã kiểm tra hình học, physics 60 Hz (`Climber` / `JumpController` / `Terrain` / `tuning_default.tres`), tích hợp vào Challenge 1 của [ModuleCatalog.cs](../../../src/Core/ModuleCatalog.cs), và mở được trực tiếp ở chế độ standalone greybox (ẩn toàn bộ nhãn bệ và mũi tên gợi ý).

## 1. Cách mở trực tiếp từng Greybox Chunk (40 × 20 tile)

Working directory / project: `E:\Study\game\BounceBash-integration`  
Godot binary: `E:\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe`

| Lượt | Module / Chunk | Chạy solo (ẩn nhãn, không bot) | Chạy có bot & sinh vật phẩm / tranh chỗ (Versus) |
|---|---|---|---|
| A | `Forest0` · Ngã rẽ dưới tán cây | `"E:\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path "E:\Study\game\BounceBash-integration" -- --mode=greybox --chunk=Forest0` | thêm `--bots=1` |
| A | `Mountain1` · Khe đá và gờ hãm | `"E:\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path "E:\Study\game\BounceBash-integration" -- --mode=greybox --chunk=Mountain1` | thêm `--bots=1` |
| B | `Mountain0` · Vách dội cạnh yên đá | `"E:\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path "E:\Study\game\BounceBash-integration" -- --mode=greybox --chunk=Mountain0` | thêm `--bots=1` |
| B | `Forest1` · Hai tầng chạc cây | `"E:\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path "E:\Study\game\BounceBash-integration" -- --mode=greybox --chunk=Forest1` | thêm `--bots=3` (4 nhân vật tranh chỗ) |

Chạy tổ hợp A & B hoàn chỉnh qua màn chơi bình thường: khởi chạy shortcut `Bounce Bash` hoặc bỏ `--mode=greybox` và chọn `Một người → PvE vs Bot / Solo` hoặc `Nhiều người → Phòng LAN → Map A/B`.

## 2. Kết quả đo trên controller thật 60 Hz & Bot (`DraftChunkQaQcTests`)

### Lượt A — Forest0 (`Challenge 1`, tile `y = 40..60`)
- **Các chặng đơn (7/7 đạt):** `E→S` (123 mẫu), `S→R` (116 mẫu), `R→X` (161 mẫu), `E→B` (207 mẫu), `B→I` (66 mẫu), `I→R` (84 mẫu), `F→E` (74 mẫu).
- **Chuỗi liên tục:**
  - Tuyến chính 3 cú (`E→S→R→X`): `x=311 L 33t → x=171 R 33t → x=343 L 31t`.
  - Nhánh vật phẩm 4 cú (`E→B→I→R→X`): `x=263 R 28t → x=403 R 29t → x=523 L 32t → x=343 L 31t`.
- **Bot:** 1 bot Solo về X trong 369 tick (6.2s); 2 bot Versus kết thúc thắng trong 467 tick (7.8s); tổ hợp A 3840 px chạy thông suốt qua cả 2 seam.

### Lượt A — Mountain1 (`Challenge 1`, tile `y = 40..60`)
- **Các chặng đơn (8/8 đạt):** `E→A` (62 mẫu), `A→B` (57 mẫu), `B→R` (98 mẫu), `R→X` (277 mẫu), `E→K` (86 mẫu), `K→L` (15 mẫu), `L→X` (92 mẫu), `F→K` (92 mẫu).
- **Phép thử gờ 5L+2H vs 7L (1s thả phím sau tiếp đất từ K):**
  - Gờ 7 tile trơn toàn phần (`7L`): rời mép **41 / 43** lần đáp.
  - Gờ `5L + 2H` (5 trơn + 2 đá thường cùng cao độ `y = 7`): rời mép **0 / 43** lần đáp (giữ trọn 43/43).
- **Chuỗi `K→L→X`:** Khớp đúng tái lập PDF (`K x=400, 30t R → L → giữ L 1t → 33t L → X`) lẫn chuỗi liên tục tự động dừng trên `H` rồi đi bộ sang trái qua `L` để lên `X` (`K(271,R,33t) → L/H(395,R,31t) → L(487,L,32t) → X`).
- **Khối chắn `C` (`B→K`):** Có `C` chỉ còn **17** mẫu chạm mép; bỏ `C` tăng lên **282** mẫu.
- **Bot:** 1 bot Solo về X trong 303 tick (5.1s); tổ hợp A 3840 px qua cả `Mountain1` đạt 100%.

### Lượt B — Mountain0 (`Challenge 1`, tile `y = 40..60`)
- **Các chặng đơn (6/6 đạt):** `E→B` (40 mẫu, có bật vách phải), `B→R` (48 mẫu), `R→X` (146 mẫu), `E→A` (85 mẫu), `A→W(trái)→R` (29 mẫu bật vách trái xác nhận `WallBounced`), `F→A` (62 mẫu).
- **Chuỗi liên tục:** `E→B→R→X` và `E→A→W→R→X` đều thông suốt.
- **Bot:** 1 bot Solo về X trong 305 tick (5.1s); tổ hợp B 3840 px đạt 100%.

### Lượt B — Forest1 (`Challenge 1`, tile `y = 40..60`)
- **Các chặng đơn (9/9 đạt, gồm cả `B→J`):** `E→A` (149 mẫu), `A→B` (145 mẫu), `B→D` (54 mẫu), `D→X` (93 mẫu), `B→J` (15 mẫu), `E→K` (56 mẫu), `K→J` (48 mẫu), `J→X` (87 mẫu), `F→E` (35 mẫu).
- **Chuỗi liên tục:** Vòng rộng 4 cú (`E→A→B→D→X`) và đường tắt 3 cú (`E→K→J→X`) đều thông suốt.
- **Bot:** 1 bot Solo về X trong 275 tick (4.6s); 4 bot Versus tranh chỗ kết thúc trong 480 tick (8.0s); tổ hợp B 3840 px đạt 100%.

## 3. Kịch bản playtest khả năng đọc đường (**Chờ playtest nhóm**)

- **Rừng 0 (tắt chỉ dẫn):** Cho 5 người mới đứng tại `E` khi `I` trống rồi khi `I` có vật phẩm; ghi lựa chọn đầu tiên (mục tiêu ≥ 4/5 chỉ đúng đường nhanh `S` và nhánh vật phẩm `B→I`) và dự đoán điểm nhập lại `R`.
- **Núi 0 (tắt chỉ dẫn):** Cho người mới tự chọn đường lên `R` từ `E`, sau đó yêu cầu đổi sang cách còn lại (`A→W→R` vs `B→R`); mục tiêu ≥ 4/5 lên được `R` trong ≤ 3 lần thử.
- **Rừng 1 (2 rồi 4 người):** Một người giữ `J`, người còn lại xuất phát tại `E` — kiểm tra người đến sau có đọc ra lối vòng `A→B→D→X` mà không cần tranh `J`.
- **Núi 1 (tắt chỉ dẫn):** Cho người mới thử `K→L` và ghi lại có chủ động đọc ra gờ hãm `H` ở lượt sau hay không, cùng số lần hụt vào `F`.

## Guideline duyệt hình ảnh ở 640 × 360

| Vị trí | Cách thể hiện | Tiêu chí duyệt |
|---|---|---|
| Núi 0, cú A → vách trái → R | Vẽ dải đá sáng và các vết xước trên mặt vách sau lớp đá đặc. Giới hạn dải sáng trong đoạn giữa A và R. | Từ A nhìn thấy mặt phản xạ. Khi tắt đường dự đoán, người chơi có thể chỉ ra nơi định va trước khi nhả nút. |
| Rừng 1, cành J | Dùng chạc gỗ hai nhánh có đường viền tương phản ở đầu ngoài của J. Chừa mặt đáp để nhìn rõ chân nhân vật. | Từ E phân biệt được J với cành rộng D. Khi có người giữ J, người tới sau vẫn nhìn thấy đường vòng qua D. |
| HUD của bốn greybox | Hiện tên chunk đang chạy. Tính độ cao từ chân tại điểm xuất phát, mỗi tile tương ứng một mét trên HUD. | Khởi động từng chunk thấy đúng tên và 0 m. Leo lên một bệ làm số mét tăng theo độ chênh thực tế. |

**Cách kiểm tra.** Chụp cả bốn chunk ở 640 × 360 với HUD và nền thật. Đối chiếu dấu hiệu tại kích thước gốc rồi chạy lại bộ test đường nhảy, mối nối và tháp đầy đủ. Dùng buổi playtest nhóm ở mục trên để xác nhận người chơi tự đọc được đường khi không có người hướng dẫn.
