# BOUNCE BASH — BÀN GIAO PHẦN VIỆC TV2 (PHẦN 4 & PHẦN 8)
**Phạm vi:** Map Núi Đá (`Mountain0`, `Mountain1`) + Hệ thống Âm thanh/Nhạc nền/SFX/Voice (`SFX-01..SFX-04`) + Bot QA Núi Đá  
**Đối chiếu đặc tả:** GDD v1.0.1 (`Hình 1.4-03`, `Mục 1.6.4–1.6.5`) & Phân công ASS2 v1.3.

---

## 1. Thiết kế Map Núi Đá (`M-M0` & `M-M1`)

### 1.1. `M-M0` — `Rock_Tier0` (`Núi0 · Hành lang đá (Nhập môn)`, Sector 1 — Tổ hợp B)
- Trại xuất phát đá trần `E` (`320, -24, 360×24`), bệ đá xám trần OPP (Row 1, không cỏ rêu) phân tán có nhịp dễ đọc, bệ nghỉ `R` (`148, -294`), bệ đỡ rơi `F` (`322, -380`), tường nảy bên phải `W` (`586, -616`), giới thiệu **bệ trơn băng đá `L` đầu tiên** (`314, -554, LowFrictionL`, kèm cụm tinh thể pha lê xanh OPP 2 bên) đặt ngay phía trên `F`, và bước áp đỉnh lệch tâm `S4 / EXIT` (`168, -648`) bật thẳng lên Cổng Đá Sector 2 (`320, -738`).
- **Bot NavGraph:** 8 node (`ENTRY → S1 → S2 → R → F → S3 → L → EXIT`) nối liền mạch lên `Forest1`, bot tự ổn định đà trượt trên bề mặt `L` trước khi tích lực nhảy tiếp (`T8.1 PASS`, `T9.2 PASS`).

### 1.2. `M-M1` — `Rock_Tier1` (`Núi1 · Khe hẹp & Bệ trơn (Thử thách)`, Sector 2 — Tổ hợp A)
- Khởi đầu trên **Cổng Đá Thống Nhất `E`** (`320, -18, 184×18`) đặt trước vòm đá OPP, bệ đá hẹp và bất quy tắc (`96–104 px`), bổ sung **đà trần nảy `C`** (`104, -412, 88×20`) ép cú nhảy chếch góc khỏi `R`, **vách nảy phải `W`** (`584, -624, 20×152`), **bệ trơn băng đá `L`** (`314, -554, LowFrictionL`) có **bệ đỡ `F`** (`326, -380`) phía dưới, bước áp đỉnh `S4 / EXIT` (`168, -648`) bật thẳng lên **Cổng Đền Cổ** (`320, -1458`), cùng các bệ phụ thoát body-block (`ESC_L`, `ESC_R`, `I_TOP_L`) và các anchor item phân tán ngẫu nhiên (`DirectionLock`, `Recovery`, `KineticNullifier`).
- **Bot NavGraph:** 8 node (`ENTRY → S1 → S2 → R → F → S3 → L → EXIT`), nối liền mạch giữa `Forest0` và `Temple`, đã vượt trọn vẹn (`T8.2 PASS`, `T9.1 PASS`).

---

## 2. Hệ thống Âm thanh, Nhạc nền & SFX (`SFX-01`, `SFX-02`, `SFX-03`)

Kiến trúc tách biệt hoàn toàn logic gameplay tại [AudioManager.cs](file:///Users/nguyenbaothien/Documents/bachkhoa/261/ltgame/Bounce%20Bash/Scripts/Audio/AudioManager.cs):
- **3 Audio Bus riêng biệt** định tuyến về `Master`: **`Music`**, **`SFX`**, **`Voice`** — điều chỉnh trực tiếp theo thanh trượt Nhạc nền & Hiệu ứng trong `05 / CÀI ĐẶT` (`T8.3 PASS`).
- **Chống phát lặp (anti-spam) cho PvP 2–4 người, Bot & LAN:** mọi event đều có `cooldownMs` riêng, giới hạn đa âm `Voice` tối đa 3 kênh đồng thời, lọc ngưỡng tốc độ va chạm (`impactSpeed >= 60..120 px/s`, `impulse >= 95`), và hạ nhẹ âm lượng charge/jump của AI Bot để không lấn tiếng người chơi (`T8.5 PASS`).
- **Nhạc nền động theo Sector (`SFX-03`):** tự chuyển vòng lặp mượt qua 4 trạng thái `Sector 1 (Forest 114 BPM) → Sector 2 (Mountain 128 BPM) → Sector 3 (Temple 142 BPM) → Temple Peak (GoalZone Climax 156 BPM khi có người giữ hoặc tranh chấp Đích)` (`T8.4 PASS`).

### 2.1. Bảng Audio Event Map (`SFX-01`)
| Sự kiện gameplay | File WAV | Bus | Cooldown / Ngưỡng | Ghi chú |
|---|---|---|---|---|
| Tích lực tuần hoàn (Min–Max–Min) | `sfx_charge.wav` | `SFX` | `180 ms` | Cao độ tăng ở pha tăng, hạ ở pha giảm |
| Nhả nhảy thật (Jump Release) | `sfx_jump.wav` + `voice_{male/female}_jump.wav` | `SFX` + `Voice` | `70 / 140 ms` | Chỉ phát khi nhảy thật (hủy nhảy không phát) |
| Tiếp đất (Land) | `sfx_land.wav` | `SFX` | `110 ms`, `v >= 120 px/s` | Âm lượng theo lực đáp |
| Bật tường / trần (Wall Bounce) | `sfx_bounce.wav` | `SFX` | `95 ms`, `v >= 60 px/s` | Chống spam khi kẹt góc |
| Va chạm người–người | `sfx_collision.wav` + `voice_{male/female}_oof.wav` | `SFX` + `Voice` | `120 / 200 ms`, `J >= 95 / 135` | Tách 2 lớp va chạm & giọng |
| Rơi khỏi khung / mất lượt | `sfx_fall.wav` + `voice_{male/female}_oof.wav` | `SFX` + `Voice` | `180 / 220 ms` | Phát 1 lần mỗi lượt mất |
| Hồi sinh (Respawn + Ghost) | `sfx_respawn.wav` | `SFX` | `150 ms` | Tín hiệu hồi sinh `0s` |
| Vật phẩm (Nullifier / Lock / Recovery) | `sfx_item.wav` / `sfx_lock.wav` / `sfx_recovery.wav` | `SFX` | `120 ms` | Đầy HP không phát cue Recovery |
| Bệ sập Đền (Warn / Break / Restore) | `sfx_trap_warn/break/restore.wav` | `SFX` | `200 ms` | Đồng bộ đúng 3 trạng thái `T` |
| GoalZone (Tick / Contested / Reset / Win) | `sfx_goal_tick/contested/reset/victory.wav` | `SFX` | `280–900 ms` | Không phát lặp mỗi tick |
| Nhạc nền Sector 1 → 2 → 3 → Peak | `bgm_sector1..3.wav`, `bgm_temple_peak.wav` | `Music` | Loop liền mạch | Tự tăng nhịp theo tiến độ & tranh đích |

---

## 3. Kiểm tra Giấy phép & Audio Asset Register (`SFX-04`)
- **Kiểm tra nguồn tham khảo trong GDD:**
  - *Outta This World Audio — Full Grunts [8]*: nguồn **trả phí**, nhóm chưa mua bản quyền → **KHÔNG sử dụng tệp gốc** trong build.
  - *Kenney Impact Sounds [9]*: nguồn tham khảo miễn phí (CC0); giữ làm chuẩn tham chiếu chất âm va chạm.
  - *Marma Epic Adventure Orchestral [11]*: chưa xác minh quyền phân phối & đoạn loop/peak → **thay bằng 4 track BGM tự tổng hợp CC0** đảm bảo loop mượt và sạch bản quyền 100%.
- **Toàn bộ 25 tệp WAV trong `Assets/Audio/`:** tự tổng hợp nguyên bản (CC0 / tài sản nội bộ dự án nhóm 28), không chứa âm thanh bản quyền bên thứ ba, sẵn sàng chạy offline trên Windows/macOS.
