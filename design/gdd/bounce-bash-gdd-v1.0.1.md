# BOUNCE BASH — The Adventure to the Forbidden Temple

**Game Design Document v1.0.1** — bản cập nhật từ v1.0.0 (Submission Freeze) theo phản hồi thiết kế ngày 01/12/2026

- **Môn học:** Bài tập lớn Lập trình game (CO3045)
- **Trường:** Đại học Bách Khoa TP.HCM, Khoa Khoa học và Kỹ thuật Máy tính
- **Nhóm:** 28
- **Sinh viên thực hiện:**
  - Tôn Văn Gia Bảo — 2310259
  - Vũ Đức Thắng — 2313200
  - Nguyễn Bảo Thiên — 2313215
- **Thời gian:** TP. Hồ Chí Minh, tháng 12/2026

> **Quy ước trạng thái trong bản v1.0.1**
>
> - **[v1.0.1 — CHỐT]**: nội dung đã được nhóm duyệt ngày 01/12/2026, thay thế v1.0.0.
> - **[CHỜ XEM XÉT]**: điểm đã nêu trong bản rà soát, nhóm chưa trả lời.
>
> Danh sách thay đổi đầy đủ ở cuối tài liệu (Change Log) và trong `design/gdd/bounce-bash-v1.0.1-changes.md`.

---

## Mục lục

1. [Ý tưởng và tầm nhìn](#11-ý-tưởng-và-tầm-nhìn)
2. [Gameplay và luật điều khiển](#12-gameplay-và-luật-điều-khiển)
3. [Vật lý, cân bằng và các hệ thống](#13-vật-lý-cân-bằng-và-các-hệ-thống)
4. [Thiết kế màn chơi và nội dung](#14-thiết-kế-màn-chơi-và-nội-dung)
5. [Thế giới, nhân vật và cốt truyện](#15-thế-giới-nhân-vật-và-cốt-truyện)
6. [Định hướng hình ảnh, UI/UX và âm thanh](#16-định-hướng-hình-ảnh-uiux-và-âm-thanh)
7. [Thiết kế kỹ thuật và các mốc](#17-thiết-kế-kỹ-thuật-và-các-mốc)
8. [Kiểm thử, rủi ro và quyết định mở](#18-kiểm-thử-rủi-ro-và-quyết-định-mở)
- [Nguồn và tài liệu tham khảo](#nguồn-và-tài-liệu-tham-khảo)
- [Phụ lục A — Tư liệu mỹ thuật](#phụ-lục-a--tư-liệu-mỹ-thuật)
- [Phụ lục B — Nguồn asset và ghi công](#phụ-lục-b--nguồn-asset-và-ghi-công)
- [Change Log](#change-log)

> **Lưu ý:** Các hình minh họa trong PDF gốc không được chuyển sang file này. Chỗ có hình được đánh dấu `[Hình x.x-xx]` kèm mô tả ngắn.

---

## 1.1. Ý tưởng và tầm nhìn

**High concept:** Game platformer 2D pixel art đối kháng leo tháp, nơi 2–4 nhà thám hiểm căn lực nhảy tuần hoàn, dùng va chạm để tranh đường lên và chiếm lọ thuốc ở Đền. Chơi Solo, luyện với AI hoặc thi đấu LAN. Không có nút tấn công.

**Nguồn cảm hứng:** Bounce Bash lấy cảm hứng từ yếu tố ragebait và gameplay của Jump King: cơ chế tích lực nhảy đơn giản nhưng khó làm chủ, quỹ đạo khó điều chỉnh giữa không trung và những cú rơi làm mất nhiều tiến độ. Chính vòng lặp thử–sai này tạo nên trải nghiệm thử thách và hài hước.

**Từ chơi đơn tới đối kháng:** Jump King thiết kế chủ yếu cho một người chơi. Nhóm đặt câu hỏi: nếu nhiều người cùng vượt thử thách và có thể trực tiếp cản trở nhau thì điều gì sẽ xảy ra? Từ đó, Bounce Bash phát triển theo hướng platformer PvP đối kháng, dùng va chạm truyền động lượng để biến cuộc leo tháp thành sự cạnh tranh giữa các nhà thám hiểm.

**Ý tưởng cốt lõi:** Các nhà thám hiểm tranh lọ thuốc trường sinh trên đền cổ, có thể truyền động lượng khi va chạm để làm lệch quỹ đạo của nhau. Camera chung và ba lượt mạng biến rủi ro bị tụt hậu thành áp lực thi đấu. Ở GoalZone, người chơi phải giữ vùng đích đến khi đồng hồ cá nhân về 0 để thắng trong các trận đấu đối kháng PvP/PvE.

**Điểm nổi bật của thiết kế:**

- Lực nhảy tuần hoàn Min–Max–Min, đòi hỏi canh thời điểm thả.
- Va chạm nảy/trượt với địa hình, tạo rủi ro mất tiến độ.
- Multiplayer momentum, không có nút đánh.
- Module Rừng/Núi/Đền và camera chung gây áp lực.
- Tranh GoalZone theo kiểu King of the Hill.

**Thể loại và người chơi:** 2D pixel art platformer arcade/competitive. Đối tượng là người thích thử thách căn lực, tốc độ và chơi LAN nhóm nhỏ, hoặc luyện đấu với đối thủ máy trong PvE.

**Nền tảng và định danh:** Windows PC, Godot 4.7 Mono/C# (.NET 8) theo baseline dự án. Tên game: *Bounce Bash — The Adventure to the Forbidden Temple*. Mục tiêu trung bình khoảng 10 phút/trận Default. Cấu hình tối thiểu xác nhận bằng build và đo FPS.

**Giới hạn tham khảo:** Bounce Bash mở rộng trải nghiệm ragebait multiplayer thông qua tiếp xúc nảy/trượt với địa hình và xung lực va chạm giữa người chơi. Không mặc định sao chép physics, art, bản đồ hay thông số Jump King. Trải nghiệm ragebait và độ công bằng phải được kiểm chứng bằng playtest.

Ở multiplayer, đối thủ trở thành nguồn xung lực mới có thể phá một cú nhảy đã căn đúng. Mục tiêu là thất bại bực mình nhưng hài hước, vẫn công bằng và có thể cải thiện nhờ luyện tập. Điều này chưa được khẳng định là đã đạt khi chưa có playtest.

**Design pillars:**

1. Căn lực chính xác, học từ thất bại.
2. Đối kháng bằng động lượng, không có nút đánh.
3. Đánh đổi tuyến leo và vị trí, tạo cơ hội lội ngược dòng.
4. Thử thách rõ ràng, phản hồi âm thanh và hình ảnh dễ nhận biết.

**Non-goals (không có trong MVP):** air control, double jump, nhảy thẳng, hệ sát thương, class, matchmaking Internet, split-screen, minimap hoặc procedural chunk generation.

---

## 1.2. Gameplay và luật điều khiển

**Core loop:** Chọn chế độ → ghép map → đọc tuyến leo → căn vị trí/hướng/lực → nhảy, bounce và va chạm → tiếp đất hoặc mất HP → hồi sinh, leo tiếp hoặc tranh đích → kết quả và chơi lại.

> `[Hình 1.2-00]` Core Loop: kiểm tra điều kiện kết thúc mỗi tick. Nhân vật bị loại chỉ quan sát nếu trận còn tiếp tục.

### 1.2.1. Điều khiển và tích lực

Điều khiển nhảy dùng nút Jump cùng lựa chọn hướng trái hoặc phải. Không có nhảy thẳng. Chỉ nhả Jump sau khi đã chọn một hướng hợp lệ mới làm nhân vật rời bệ.

- **Di chuyển:** A/D để đi trái/phải khi đứng trên bệ.
- **Tích lực:** Space (hoặc W trong cấu hình thay thế) để vào trạng thái Charging. Dừng đi bộ chủ động; quán tính vật lý còn lại vẫn giảm theo ma sát, có thể trượt.
- **[v1.0.1 — CHỐT] Hướng của cú nhảy:** chỉ đọc từ phím A/D **đang được giữ đúng tại thời điểm thả Jump**: giữ A → nhảy trái, giữ D → nhảy phải. Không lưu hướng trong suốt Charging. Đã nhả A/D trước khi thả Jump thì hướng đó không còn tác dụng. Nhấn/nhả A/D trong Charging không đặt lại lực.
- **Giữ đồng thời A và D khi thả Jump:** áp dụng *Last Input Wins* — phím được nhấn sau cùng và vẫn đang giữ quyết định hướng.
- **Thực hiện:** Nhả Jump khi còn grounded và đang giữ một hướng hợp lệ. Dùng lực tức thời và cộng vận tốc ngang quán tính còn lại, giới hạn tốc độ và không đảo hướng đã chọn.
- **Hủy nhảy** (nhân vật không rời bệ) xảy ra khi:
  - thả Jump mà không giữ A/D;
  - thả Jump khi hướng đang giữ bị Direction Lock khóa (xem 1.2.3);
  - **[v1.0.1 — CHỐT] nhấn S** (hoặc **↓** trong cấu hình thay thế) trong lúc Charging — nút hủy chủ động.
- **Sau mọi lần hủy:** lực tích về 0, kết thúc Charging. Phải **nhả rồi nhấn lại Jump** mới tích lực lại — cùng quy tắc với sau khi hồi sinh. Thao tác hủy phải được ghi trong màn hướng dẫn và phần Cài đặt điều khiển.

*Last Input Wins* áp dụng cho cả Walking và lúc thả Jump: phím nhấn gần nhất và còn đang giữ được ưu tiên. Khi nhả phím ưu tiên mà phím kia vẫn giữ, hệ thống chuyển sang phím còn lại. Trường hợp nhấn đồng thời trong cùng tick không phân biệt được thứ tự, cần test input order. Không dùng facing cũ hoặc nhảy thẳng.

Lực nhảy biến thiên theo chu kỳ Min → Max → Min → Max khi giữ nút. Không có plateau và không tự động nhảy. Nhả ở pha tăng hoặc giảm thì dùng giá trị tức thời. Nếu trượt khỏi bệ thì chuyển sang Airborne, không cho nhảy giữa không trung.

Khi đã rời bệ: không có air control, double jump hay tự chỉnh quỹ đạo. Trọng lực và collision vẫn đổi vận tốc.

Sau khi hồi sinh, đặt lại lực tích và vận tốc về 0. Người chơi bắt buộc nhả rồi nhấn lại Jump để tích lực.

### 1.2.2. Collision đối kháng và lượt sống

Collision đối kháng là tương tác vật lý tự động giữa nhân vật. Không có nút tấn công, vũ khí, hệ sát thương trực tiếp hoặc thanh HP.

- Húc từ dưới, đạp từ trên và truyền động lượng giữa hai người đều là collision tự động.
- Người phía trên có thể nhảy xuống cản đối thủ nhưng phải đánh đổi độ cao.
- Người đứng yên vẫn chịu xung lực từ người khác. Kết quả húc từ trên/dưới phụ thuộc hướng và vận tốc, không ưu tiên cố định bên nào.

Mỗi nhân vật, gồm cả bot, khởi đầu với 3 HP. HP là số lượt mạng còn lại, tối đa 3, hiển thị bằng số lượt hoặc biểu tượng chứ không dùng thanh HP. Đi bộ, nhảy và va chạm không tiêu hao HP.

- **Mất lượt:** Khi collider vượt mép dưới camera (ngưỡng xác định khi triển khai), mất một lượt ngay, không chờ thêm 2 giây.
- **Còn HP sau khi mất 1 HP:** Respawn tại vị trí hợp lệ (mục 1.3.3).
- **HP về 0:** Nhân vật bị loại do kiệt sức. Không còn tham gia physics, item hay GoalZone, nhưng có thể xem trận.

**Kết quả khi bị loại theo chế độ:**

- **Solo:** HP về 0 thì thua.
- **PvP/PvE:** Nếu chỉ còn một nhân vật chưa bị loại thì nhân vật đó thắng. Bot không được miễn trừ luật mất lượt.
- **Cùng bị loại:** Nếu tất cả nhân vật cùng mất HP cuối trong cùng một physics tick (không ai sống sót), trận đấu được xử hòa (draw).

**Recovery Buff** chỉ hồi tức thời 1 HP cho nhân vật đang thiếu HP. Item này không hồi sinh nhân vật bị loại, không tích trữ và không vượt giới hạn HP (overheal). Nhân vật đầy HP không thể nhận hoặc tiêu thụ vật phẩm, nhằm tránh việc Leader tước cơ hội hồi phục của đối thủ.

### 1.2.3. Hiệu ứng lợi, hiệu ứng bất lợi và bẫy

- **Kinetic Nullifier (hiệu ứng lợi):** Chặn xung lực do đối thủ gây ra, kể cả anti-stalemate. Không chặn trọng lực, vận tốc bản thân, va chạm địa hình hay bệ sập. Mất hiệu ứng khi respawn. Thời lượng 8 s, bắt đầu tính từ lúc nhặt (Collected → Effect Active).
  - **[v1.0.1 — CHỐT] Giới hạn:** Trong khung camera có **nhiều nhất 1 Nullifier**, tính **cả vật phẩm đang nằm trên map lẫn hiệu ứng đang hoạt động trên nhân vật**. Vì mọi nhân vật còn thi đấu đều nằm trong khung camera, tại mỗi thời điểm không thể có hai nhân vật cùng mang Nullifier.
  - **[v1.0.1 — CHỐT] Spawn theo khung camera:** xem mục *Spawn vật phẩm theo khung camera* bên dưới.
  - **[CHỜ XEM XÉT]** Cảnh báo sắp hết hiệu lực (đề xuất: 2 s cuối icon nhấp nháy kèm SFX).
- **Direction Lock (hiệu ứng bất lợi):**
  - Lock Left cấm nhảy trái; Lock Right cấm nhảy phải.
  - **[v1.0.1 — CHỐT] Chọn mục tiêu và hướng khóa:** Khi được nhặt, Direction Lock nhắm **một đối thủ ngẫu nhiên** còn thi đấu (không tính người nhặt). Hướng bị khóa được chọn **ngẫu nhiên giữa trái và phải**. Host gieo ngẫu nhiên và gửi kết quả cho client; client không tự gieo. Trong PvE chỉ có một đối thủ nên mục tiêu luôn là đối thủ đó. Kinetic Nullifier không chặn Direction Lock, vì Lock không phải xung lực.
  - Đi bộ, va chạm, trượt và bật vách không bị hạn chế.
  - **[v1.0.1 — CHỐT]** Lock chỉ được kiểm tra **tại thời điểm thả Jump**: thả Jump khi đang giữ hướng bị khóa thì hủy nhảy; lực tích về 0 và phải nhả rồi nhấn lại Jump. Nhận Lock giữa lúc Charging không ngắt Charging; chu kỳ tích lực vẫn tiếp tục.
  - Debuff không cộng dồn và giữ thời gian còn lại khi hồi sinh.
- **Bẫy Đền (bệ sập):** Trigger khi nhân vật đứng hoặc tiếp đất. Đếm ngược chung dù người kích hoạt đã rời bệ. Trình tự trạng thái: Ready → Triggered (rung/nứt/SFX) → Collapsed (tắt collider đỡ) → Restoring (cảnh báo, hoãn nếu collider đang chồng) → Ready. Bẫy không trừ HP trực tiếp và không khóa đồng thời cả hai đường vào GoalZone. Spike Trap được hoãn.
- **Recovery Buff:** Giới hạn toàn map là $R_{max} = \max(0, N_{alive} - 1)$, trong đó $N_{alive}$ gồm mọi nhân vật còn sống, kể cả bot. Khi có người bị loại, giới hạn giảm nhưng không xóa Recovery đã xuất hiện. Hệ thống ngừng sinh vật phẩm mới đến khi số hiện hữu dưới giới hạn. Nhân vật đầy HP không nhặt và không kích hoạt cooldown. Solo không có item đối kháng và Recovery bằng 0 theo công thức.
  - Quan hệ giữa Recovery và việc tụt hậu: xem *Chống "thang máy"* ở 1.3.3.

**Item lifecycle:** Available → Spawned → Collected → Effect Active (nếu có thời lượng) → Effect Ended → Cooldown → Available.

- Recovery áp dụng ngay rồi vào cooldown.
- Direction Lock tối đa 1, tính cả item và hiệu ứng đang hoạt động. Nullifier theo giới hạn khung camera ở trên.
- Cooldown từng loại được cấu hình qua TuningConfig. Vị trí spawn theo anchor hợp lệ của theme.

**[v1.0.1 — CHỐT] Spawn vật phẩm theo khung camera (áp dụng cho Nullifier):**

1. Khi vào trận, bản đồ và danh sách **anchor ứng viên** được chọn sẵn. Phần map chưa vào khung camera chưa nhất thiết được render.
2. Khi camera đi vào khu vực chứa anchor, host mới quyết định vật phẩm có xuất hiện tại anchor đó hay không.
3. Host chỉ spawn Nullifier mới nếu trong khung camera hiện tại **chưa có** Nullifier nào (cả vật phẩm lẫn hiệu ứng đang hoạt động).
4. Nullifier đã spawn mà chưa ai nhặt và đã ra khỏi khung camera thì không còn tính vào giới hạn. Khu vực mới vẫn có thể spawn Nullifier khác nếu thỏa điều kiện 3.
5. **[CHỜ XEM XÉT]** Có cho phép anchor Nullifier nằm trong khung Roof Cap hay không.

Mỗi loại hiệu ứng có mã và biểu tượng riêng, liên kết đúng với hiệu ứng đó, dùng nhất quán trên vật phẩm, bản đồ và giao diện. Khi bổ sung loại mới, phải thêm biểu tượng mới và không dùng biểu tượng chung cho mọi loại. Với Direction Lock, dấu hướng bị khóa chỉ có hai biến thể trái/phải.

> `[Hình 1.2-01]` Biểu tượng gắn với từng hiệu ứng. Loại mới cần biểu tượng riêng.

- **Kinetic Nullifier:** Biểu tượng khiên chặn xung lực đối thủ, có biểu tượng riêng.
- **Direction Lock:** Biểu tượng mũi tên bị khóa, chỉ có trái hoặc phải theo hướng bị khóa.
- **Recovery Buff:** Biểu tượng hồi phục riêng, cần thiết kế và kiểm tra trên HUD.

### 1.2.4. Camera và áp lực theo chế độ

Quy tắc camera thay đổi theo chế độ để tạo áp lực phù hợp:

- **Solo (một người):** Một camera/khung hình kích thước cố định cuộn lên liên tục, không dừng chờ. Tốc độ cần thử để người chơi vẫn có thời gian quan sát và sạc lực. Rơi qua mép dưới là mất lượt. **[v1.0.1 — CHỐT]** Camera Solo **dừng cuộn ở Roof Cap**, giống PvE/PvP.
- **PvE (người đấu bot):** Người và bot cùng tham gia đường leo với một camera chung trên máy cục bộ, theo nhân vật còn thi đấu có độ cao lớn nhất. Camera chỉ lên hoặc giữ nguyên như chế độ đối kháng.
- **PvP LAN:** 2–4 nhân vật gồm người thật và bot fill. Camera chung theo nhân vật còn sống cao nhất, chỉ lên hoặc đứng yên (*High-water Mark*). Khi Leader dừng hoặc thất bại, người phía sau có cơ hội vượt lên thành Leader mới. Không auto-scroll tối thiểu trong PvE/PvP.

**Giới hạn chung:** Không có bệ nâng đưa người tụt hậu lên, không local split-screen và không minimap.

**Roof Cap tại Đền0 (mọi chế độ):** Camera dừng cuộn lên khi chạm giới hạn đỉnh và không cuộn xuống. Khung cuối phải chứa GoalZone, bệ đỡ F và tuyến quay lại GoalZone. Rơi khỏi mép dưới vẫn mất lượt theo quy tắc hiện tại.

Respawn xem mục 1.3.3. Camera giữ nguyên khi Leader rơi hoặc bị loại, chuyển sang theo dõi nhân vật cao nhất còn sống, không hạ xuống. Tốc độ, safe margin và Roof Cap được tune qua prototype.

**[03/12/2026 — CHỐT theo yêu cầu nhóm, đã hiện thực]** Mọi chế độ (kể cả Solo) dùng chung một camera: **focus vào người dẫn trước và chỉ nâng, không bao giờ hạ khung.**
- **Leader** = nhân vật còn thi đấu có **Last Grounded Height** cao nhất (chỗ đứng ổn định, không phải vị trí đang bay). Lý do: một cú nhảy hụt của Leader không được nâng khung vĩnh viễn và đẩy người phía sau ra khỏi màn hình.
- Công thức mỗi tick: `target = LeaderGround − H·anchor`; `follow = Top + (target − Top)·(1 − e^(−k·dt))`; Solo thêm `scroll = Top − s·dt`; `Top' = max(RoofTop, min(Top, follow, scroll))`.
- Tham số (assets/data/tuning_default.tres): `CameraLeaderAnchor` = 0.6 (khoảng trên đầu 216 px > đỉnh nhảy tối đa 148 px, nên cả cú nhảy của Leader nằm trong khung), `CameraSmoothing` k = 8/s, `SoloScrollSpeed` s = 16 px/s (chỉ Solo, là tốc độ nâng tối thiểu).

### 1.2.5. Điều kiện thắng/thua theo chế độ

Điều kiện thắng/thua được phân biệt theo chế độ. Solo không sử dụng đồng hồ tranh vùng đích.

- **Solo:** Không có bot, camera tự cuộn và dừng ở Roof Cap. Chạm lọ thuốc thắng, HP = 0 thua. Không dùng đồng hồ giữ GoalZone. Không spawn item đối kháng, Recovery = 0 theo Dynamic Item Limit.
- **PvE:** Một người đối đầu một bot trên cùng map, tranh GoalZone theo Default và last-player-standing. Không cần LAN.
- **PvP Default:** Khi đúng một nhân vật đang thi đấu ở GoalZone, đồng hồ cá nhân đếm xuống. Từ hai nhân vật trở lên thì đồng hồ pause và giữ tiến độ. Rời vùng thì reset đồng hồ cá nhân. Về 0 thì thắng, hoặc là người sống sót cuối cùng. Nếu tất cả bị loại cùng physics tick thì hòa. Mục tiêu thời lượng trung bình 10 phút không phải hard timer.
  - **[v1.0.1 — CHỐT] Thời gian giữ GoalZone: 10 s** (v1.0.0: 5 s). Luật tạm dừng khi bị tranh chấp giữ nguyên. Lý do: theo thiết kế camera chung, các nhân vật còn thi đấu có tiến độ gần tương đương khi tới Đền, nên 10 s đủ để đối thủ vào tranh chấp.
- **Quick Match:** Future Decision, không thuộc MVP. Không cam kết thời gian giới hạn hay tiebreak ở v1.0.1.

**PvP Lobby Bot Fill:** Host tùy chọn thêm hoặc xóa bot trước khi bắt đầu trận, tối đa 4 vị trí (tính cả host). Bot có 3 HP, dùng chung luật vật phẩm, camera, vật lý và thắng/thua. Host mô phỏng bot. Không thay người mất kết nối bằng bot giữa trận trong baseline.

### 1.2.6. AI — PvE và Bot Fill

**Định nghĩa PvE vs Bot:** Một người chơi thi đấu với một nhà thám hiểm do AI điều khiển trên cùng map và GoalZone. Đây là chế độ cục bộ bên cạnh Solo và PvP LAN, không cần tạo phòng LAN hay client giả.

AI là yêu cầu bắt buộc của ASS1/ASS2: ít nhất một bot tự quyết định và tạo input hợp lệ. Chưa tuyên bố đã nghiệm thu.

- Bot dùng cùng collider, mass, gravity, charge Min–Max–Min, lực nhảy, restitution, 3 HP, Main/Aux1/Aux2, item và điều kiện thắng. Không nhảy thẳng.
- Bot không được teleport, bỏ qua collision, điều khiển trên không hoặc nhận thông tin đặc quyền để tạo đường đi bất khả thi với người. Mức phản ứng và sai số quyết định cần tune theo playtest.
- **BotPlanner** dùng FSM + A* trên Navigation Graph có hướng theo chunk. Bot chọn anchor đích, lập đường đi, chọn hướng và thời điểm nhả Jump khả thi, quan sát kết quả tiếp đất và lập lại tuyến nếu bị đẩy, rơi hoặc gặp bệ sập.
- Khi gặp người chơi hoặc GoalZone, bot có thể ưu tiên cản trở hoặc giữ vùng đích, nhưng chỉ bằng chuyển động và va chạm vật lý.
- Một mức AI mặc định. Sai số và thời gian quyết định sẽ tune sau playtest. FSM đề xuất: Observe → Plan → Position → Charge → Airborne → Evaluate → Replan. Bot không dùng thông tin đặc quyền, teleport hay thay đổi transform để leo.
- Bot sinh input qua cùng PlayerController với người chơi, nên mọi luật điều khiển ở 1.2.1 (đọc hướng lúc thả Jump, nút hủy) và luật respawn ở 1.3.3 (kể cả trần hồi sinh LGH) áp dụng cho bot.

**Navigation graph:** Mỗi chunk có graph riêng, ghép qua Entry/Exit. Mỗi node là điểm đáp hợp lệ. Mỗi edge là hành động khả thi (walk/jump/bounce), với cost/risk phản ánh thời gian và trạng thái địa hình. Không tạo map riêng cho AI.

**Quy ước UX:** Trong menu "Một người" có thể chọn "Solo" hoặc "PvE vs Bot". HUD phân biệt người và bot, hiển thị lives và trạng thái GoalZone. Bot phải được ghi rõ là AI opponent, không phải người chơi LAN.

Bot được nhặt item theo luật chung. Chiến thuật ưu tiên item/GoalZone và xử lý stuck bằng replanning cơ bản. Tần suất, cost, sai số và độ khó nâng cao là tuning hoặc Future Decisions.

---

## 1.3. Vật lý, cân bằng và các hệ thống

### 1.3.1. Physics collision và bounce

Mọi nhân vật dùng cùng mass, collider, restitution và lực nhảy. Charging không tăng khả năng chống đẩy. Va chạm xét vận tốc tương đối và pháp tuyến. Thành phần tiếp tuyến chịu ma sát.

**Công thức xung lực:** Quy ước pháp tuyến $n$ hướng từ vật 2 tới vật 1. Vận tốc tương đối $v_{rel} = v_1 - v_2$. Chỉ xử lý khi $v_{rel} \cdot n < 0$:

$$
J = -(1 + e)(v_{rel} \cdot n) \cdot \frac{1}{\frac{1}{m_1} + \frac{1}{m_2}}
$$

Cập nhật vận tốc:

$$
v_1' = v_1 + \frac{J n}{m_1}, \qquad v_2' = v_2 - \frac{J n}{m_2}
$$

Trong đó $e$ là hệ số đàn hồi (restitution). Nullifier là ngoại lệ có chủ đích đối với phản ứng từ đối thủ. Không giải xung hai lần.

**Tuning và trách nhiệm solver:** Giá trị $e$, friction, mass, đáp bệ và độ nảy tường/người cần tune. Không giải xung hai lần giữa bộ giải vật lý Godot và mã xử lý va chạm tùy chỉnh.

> **[CHỜ XEM XÉT] Đề xuất ADR vật lý:** ghi thành Architecture Decision Record việc dùng `CharacterBody2D` kèm `CollisionResolver` tự viết (không dùng `RigidBody2D`), để bảo đảm chỉ có một nơi giải xung lực.

**Va chạm người–người:** Người đang bay hoặc đi bộ có thể húc người đứng yên và truyền đà. Trọng lực vẫn hoạt động sau va chạm. Hai nhân vật lao ngược hướng nhận phản lực dựa trên vận tốc tương đối và pháp tuyến, không bị cố định đứng yên khi xung lực va chạm cân bằng. Húc từ dưới hoặc đạp từ trên không được ưu tiên cố định cho người ở vị trí cao/thấp.

**Phát hiện anti-stalemate:** Khi hai collider tiếp xúc liên tục, cả hai chủ động giữ input đi về phía nhau nhưng không có dịch chuyển đáng kể, hệ thống tính thời gian giằng co.

**Phản ứng anti-stalemate:** Khi vượt ngưỡng, phát một xung lực tách theo pháp tuyến cho cả hai. Input đi bộ tạm thời không ghi đè knockback. Bộ đếm được reset khi hai nhân vật tách ra hoặc đổi hướng chủ động. Không phát phản lực lặp mỗi physics tick.

**Giới hạn chống kẹt:** Không teleport qua tường hoặc bệ. Nếu địa hình không cho phép tách, coi đó là trường hợp phải sửa thiết kế map. Kinetic Nullifier tiếp tục chặn thành phần xung lực do đối thủ gây ra, kể cả xung lực gỡ kẹt có nguồn gốc người–người. Nullifier không chặn trọng lực hoặc collision với địa hình.

**Tuning chưa chốt:** Player restitution $e$ tham khảo 0,7–0,9. Ngưỡng kẹt khoảng 0,5 giây. Ảnh hưởng knockback khoảng 0,15–0,25 giây. Đây chỉ là điểm khởi đầu cho playtest, không phải thông số đã nghiệm thu.

**Bề mặt L (Núi/Đền):** Ma sát quán tính thấp hơn bệ thường nhưng vẫn dương. Chỉ duy trì vận tốc ngang do xung lực hoặc tiếp đất có vận tốc ngang, không tự tạo vận tốc. Đi bộ và nhả A/D bình thường. Cho phép Charging khi trượt. Trượt khỏi bệ thì chuyển sang Airborne. F đặt dưới điểm hụt. L có dấu hiệu nhận diện riêng.

**Mô hình tuning đề xuất:**

Vận tốc trượt tiến về 0:

$$
v_x \leftarrow \text{sign}(v_x)\cdot\max(0, |v_x| - a_f \cdot \Delta t), \quad 0 < a_L < a_{normal}
$$

Khi nhả Jump:

$$
v_x = \text{sign}(d) \times \text{clamp}\left(v_h + \text{sign}(d) \times v_{x,inertia},\ v_{min,dir},\ v_{cap}\right)
$$

Trong đó $v_{min,dir} > 0$ giữ hướng đã chọn. $v_{cap}$ chưa được tuning. Vận tốc dọc ban đầu là $-V(t)$. Trọng lực cập nhật $v_y \leftarrow v_y + g \cdot \Delta t$, có giới hạn tốc độ rơi. Đây là quy ước triển khai đề xuất, chưa phải code đã kiểm chứng.

**Trường hợp cần test riêng:** Va chạm chéo, nhiều contact, hai người cùng bay, va trần và hiệu ứng bất lợi.

**Gameplay State:** GroundedIdle, GroundedMove, Charging, Airborne, Landing quyết định khi nào cho phép điều khiển, tích lực, xác nhận chạm bệ và chuyển trạng thái. Các pose/sprite tương ứng được mô tả ở mục 1.6.2. Airborne hiện tạm dùng pose Idle.

**Facing Direction:** Đây là thuộc tính hiển thị, không phải điều khiển hướng khi bay. Khi trên bệ, hướng nhìn theo di chuyển hoặc hướng sạc. Khi đang bay, chỉ cập nhật theo dấu vận tốc ngang thực tế sau va chạm nếu $|v_x| > \varepsilon$. Nếu gần 0, giữ hướng trước để tránh lật rung.

### 1.3.2. Bảng thông số vật lý và cân bằng

TuningConfig (`.tres`) tập trung toàn bộ thông số. Giá trị v0.1 là preset prototype ghi nhận khi đọc repo, không phải kết quả cân bằng. Giá trị mới đã duyệt ghi là *Preset* hoặc *Approved*. Mục *TBD* cần đo hoặc định nghĩa khi triển khai. Đơn vị native: px, s.

| Tham số | Giá trị | Nguồn / trạng thái |
|---|---|---|
| Walk speed | 95 px/s | v0.1 |
| Gravity | 925,71 px/s² | v0.1 |
| Max fall speed | 600 px/s | v0.1 |
| Charge up / down | 0,6 s / 0,6 s | v0.1; pha giảm preset đối xứng đề xuất |
| Jump vertical min/max | 145 / 524,57 px/s | v0.1 |
| Horizontal jump speed | 210 px/s | v0.1 |
| Horizontal cap / min giữ hướng | TBD | Tuning |
| Mass | 1 (quy ước) | v0.1 |
| Restitution wall / ceiling / player | 0,72 / 0,45 / 0,88 | v0.1 |
| Ground friction / L friction | 0,85 / TBD | v0.1 / tuning; cần xác định mapping |
| Landing recovery | 0,05 s | v0.1 |
| Facing epsilon / min wall bounce | 8 / 65 px/s | v0.1 |
| Anti-stalemate delay / protection | 0,5 s / 0,15–0,25 s | Preset |
| Separation impulse / progress threshold | TBD | Tuning |
| Solo scroll / PvP smoothing | 16 px/s / 8 | v0.1 |
| Solo camera dừng ở Roof Cap | Có | **Approved v1.0.1** |
| Respawn margin | 48 px | v0.1 |
| Respawn delay | **0 s** | **Approved v1.0.1** (v0.1: 6 s), mọi chế độ |
| LGH stable time (thời gian đứng vững để ghi Last Grounded Height) | 0,05 s | **Approved v1.0.1**; dùng chung giá trị Landing recovery |
| Initial / Max HP | 3 / 3 | Approved |
| Ghost duration | 1 s | Preset |
| Goal hold | **10 s** | **Approved v1.0.1** (v1.0.0: 5 s) |
| Target Default duration | 10 phút trung bình | Approved target |
| Nullifier / Direction Lock duration | 8 s / 10 s | v0.1; Nullifier giữ nguyên theo v1.0.1 |
| Nullifier cảnh báo hết hiệu lực | TBD | **[CHỜ XEM XÉT]** đề xuất 2 s cuối |
| Recovery cap | $\max(0, N_{alive} - 1)$ toàn map | Approved |
| Nullifier cap | 1 trong khung camera, tính cả item và hiệu ứng đang hoạt động | **Approved v1.0.1** |
| Direction Lock cap | 1 | Approved |
| Direction Lock mục tiêu / hướng | Ngẫu nhiên / ngẫu nhiên trái–phải, host gieo | **Approved v1.0.1** |
| Item cooldown từng loại | TBD | Tuning |
| Collapse / inactive / restore warn | 1,5 / 4 / 0,5 s | Preset |
| Sector / chunk / count | 640 × 1280 / 640 × 320 / 4 | Approved preset |
| LAN default port | 7777 | v0.1 |

**Công thức charge:** Với pha tăng $T_{up}$ và pha giảm $T_{down}$, đặt $\tau = t \mod (T_{up} + T_{down})$:

$$
q = \begin{cases} \dfrac{\tau}{T_{up}}, & \tau \le T_{up} \\[2mm] 1 - \dfrac{\tau - T_{up}}{T_{down}}, & \tau > T_{up} \end{cases}
$$

$$
V(t) = V_{min} + (V_{max} - V_{min})\cdot q
$$

Tham khảo mod Jump King [4] để hiểu cảm giác chơi, không sao chép thông số engine.

> `[Hình 1.3-01]` Lực nhảy tuần hoàn. Nhả nút ở bất kỳ pha nào, không có khoảng giữ nguyên lực.

### 1.3.3. HP, Main/Aux1/Aux2 và hồi sinh

Hệ thống có ba vị trí hồi sinh động riêng biệt là Main, Aux1 và Aux2, **tính riêng cho từng nhân vật**. Đây không phải checkpoint lưu tiến độ. Thứ tự ưu tiên: Main → Aux1 → Aux2 → Candidate Pool → PendingRespawn.

**Điểm hợp lệ:** Nằm trong camera, cách đáy đủ margin, đủ chỗ cho collider, bệ ổn định và có tuyến leo tiếp. Trong PvE/PvP không cao hơn Leader còn sống. F chỉ là ứng viên nếu đạt đủ điều kiện. Không dùng bệ sập làm respawn.

**[v1.0.1 — CHỐT] Respawn delay = 0 s (mọi chế độ):**

- Nhân vật **hồi sinh ngay** khi xử lý mất lượt, nếu còn HP và có điểm hợp lệ.
- Điểm respawn được chọn **tại thời điểm thực sự spawn trở lại**, theo trạng thái camera và bản đồ lúc đó.
- Nếu chưa có điểm hợp lệ: chuyển sang PendingRespawn, không mất thêm HP, không hạ camera và không tạo bệ ảo. Trong lúc chờ, hệ thống tiếp tục tính lại Main, Aux1, Aux2 và spawn ngay khi có điểm hợp lệ. Log lỗi map nếu chờ quá thời gian giới hạn (TBD).
- Ghost Mode 1 s áp dụng ngay sau khi hồi sinh.

Khi hồi sinh, đặt lại vận tốc và lực tích. Yêu cầu nhả rồi nhấn lại Jump. Nullifier mất hiệu ứng, còn Direction Lock giữ thời gian còn lại.

#### [v1.0.1 — CHỐT] Chống "thang máy": trần hồi sinh theo Last Grounded Height

**Vấn đề.** Vì camera là đáy chung, rơi khỏi mép dưới camera có thể đưa nhân vật về một bệ **cao hơn** chỗ họ vừa đứng. Người chơi có thể lợi dụng: cố ý nhảy khỏi đáy camera để bỏ qua một đoạn khó, chỉ mất 1 HP và (khi delay = 0 s) không mất thời gian. Recovery Buff còn có thể hoàn lại HP đó.

**Nguyên tắc phân biệt.** Có hai cách rơi khỏi đáy camera, và luật xử lý khác nhau:

| Trường hợp | Ví dụ | Xử lý |
|---|---|---|
| **Tự rơi** — bệ cuối cùng nhân vật đứng vững vẫn còn trong khung camera | Nhảy hụt, cố ý nhảy xuống, bị đối thủ húc rơi | Không được hồi sinh cao hơn bệ đó. Mất 1 HP, **không được lợi độ cao** |
| **Bị bỏ lại** — bệ cuối cùng đã nằm dưới khung camera | Leader leo nhanh, camera kéo lên vượt qua nhân vật | Hồi sinh ở điểm hợp lệ **thấp nhất** trong khung. Mất 1 HP là cái giá của việc tụt hậu — đây là luật chủ đích |

**Last Grounded Height (LGH).** Mỗi nhân vật lưu độ cao của **bệ cuối cùng mà nhân vật đứng vững** (grounded liên tục ít nhất 0,05 s). LGH được cập nhật mỗi lần đứng vững, kể cả trên bệ sập, F hoặc bề mặt L. Lúc bắt đầu trận, LGH là độ cao trại xuất phát. Ghost Mode không ảnh hưởng LGH.

**Thuật toán chọn điểm respawn** (chạy tại thời điểm spawn; độ cao $h$ tính hướng lên):

1. $C$ = tập điểm hợp lệ trong khung camera (theo các điều kiện *Điểm hợp lệ* ở trên).
2. $C_{cap} = \{\, p \in C \mid h(p) \le h_{LGH} \,\}$.
3. Nếu $C_{cap}$ khác rỗng (**tự rơi**): Main = điểm **cao nhất** trong $C_{cap}$, Aux1 và Aux2 là hai điểm cao tiếp theo trong $C_{cap}$. Nhân vật trở lại gần chỗ cũ, không lời, không lỗ thêm ngoài 1 HP.
4. Nếu $C_{cap}$ rỗng (**bị bỏ lại**): Main = điểm **thấp nhất** trong $C$ (gần đáy camera nhất), Aux1 và Aux2 là hai điểm thấp tiếp theo.
5. Nếu $C$ rỗng: PendingRespawn.

Spawn tại Main. Nếu Main bị chiếm hoặc vừa mất hiệu lực, dùng Aux1, rồi Aux2, rồi phần còn lại của candidate pool theo cùng thứ tự.

**Recovery Buff.** Không cần thêm luật riêng. Với trần LGH, không còn cách tự rơi để lời độ cao, nên Recovery chỉ hoàn lại HP cho người đã thực sự bị bỏ lại hoặc rơi — đúng mục đích hồi phục và Pillar 3 (lội ngược dòng). Chi phí của Recovery là thời gian đi nhặt (nhánh phụ ở Rừng, anchor ngẫu nhiên ở Núi) và cooldown. Playtest đo lại theo test T-EL-03.

**Edge cases:**

- **Bệ LGH là bệ sập đã sập, hoặc đang bị chiếm:** bệ đó không hợp lệ; chọn điểm cao nhất còn lại trong $C_{cap}$.
- **Bị đối thủ húc rơi khi đang đứng trong khung:** vẫn là *tự rơi* — hồi sinh không cao hơn LGH. Người bị húc chỉ mất 1 HP, không mất thêm tiến độ.
- **Leader rơi:** cùng luật. Camera không hạ xuống; điểm respawn vẫn phải nằm trong khung.
- **PvE/PvP:** điều kiện "không cao hơn Leader còn sống" vẫn áp dụng trước bước 2.
- **Solo:** cùng luật. Camera tự cuộn nên LGH thường rơi khỏi khung nếu người chơi đứng yên lâu — khi đó áp dụng bước 4.
- **Bot:** cùng luật, không ngoại lệ.

**Ghost Mode (preset 1 s):** Vô hiệu hóa va chạm giữa nhân vật theo hai chiều, nhân vật bán trong suốt. Tương tác với địa hình, bẫy, vật phẩm, đi bộ, tích lực và đáy camera vẫn bình thường. Nếu hết Ghost khi collider đang chồng lên nhau, trì hoãn khôi phục va chạm của cặp đó đến khi tách nhau. Recovery không tạo hiệu ứng tồn tại.

---

## 1.4. Thiết kế màn chơi và nội dung

### 1.4.1. Cấu trúc modular ba sector

Một ván đấu gồm đúng **BA SECTOR** dọc, mỗi sector dùng một module được chọn từ pool. Trại xuất phát nằm trong sector đầu, còn vùng tranh lọ thuốc nằm trong sector Đền cuối. Không tách S0/G0 thành sector mới.

Mỗi module có theme, tier, Entry/Exit, tuyến vượt, F, respawn candidates, graph bot và item/trap anchors. Module được ghép từ chunk Entry + Challenge + Exit. Các chunk thiết kế thủ công, không dùng procedural generation trong MVP.

**Hai tổ hợp module đang được đặc tả:**

- **Tổ hợp A:** Sector 1 = Rừng0; Sector 2 = Núi1; Sector 3 = Đền0.
- **Tổ hợp B:** Sector 1 = Núi0; Sector 2 = Rừng1; Sector 3 = Đền0.

**Pool tối thiểu:** Rừng0, Rừng1, Núi0, Núi1 và Đền0. Index 0/1 của Núi/Rừng ứng với sector 1/2. Đền0 chỉ xuất hiện ở sector 3 và có độ khó cao nhất. Đây là đặc tả pool, không phải khẳng định đã dựng hoặc nghiệm thu đủ năm module.

> `[Hình 1.4-01]` Hai tổ hợp hợp lệ và cấu trúc sector theo preset 4 chunk. Sơ đồ nguyên lý.

### 1.4.2. Mô tả từng bậc và module

**Rừng0:** Rễ, gốc cây, đá rêu, bệ nghỉ rộng và tuyến leo dễ đọc. Giới thiệu chọn hướng, tích lực, tiếp đất và vách nảy có lối thay thế. Trại xuất phát nằm trong sector đầu.

**Rừng1:** Tăng chiều sâu lựa chọn route. Route chính nhanh hơn, nhánh item tùy chọn chậm hơn để đổi lấy Buff bản thân hoặc Debuff đối thủ. Đá rêu chỉ là hình thức, không trơn. Rừng0 giới thiệu lựa chọn đơn giản hơn.

> `[Hình 1.4-02]` Bản phác Rừng từ RC. Minh họa hình học, không phải layout freeze. Quy tắc route nhanh/nhánh item trong văn bản v1.0.1 được ưu tiên.

**Núi0:** Nhiều bệ đá nhỏ phân tán ngang và dọc nhưng có nhịp dễ đọc, điểm nghỉ tương đối thường xuyên. Giới thiệu vách nảy và bệ trơn L ở đoạn có F. Có trại xuất phát nếu là sector đầu.

**Núi1:** Bệ đá dày và phân bố bất quy tắc, tăng yêu cầu nhận diện route, căn lực, C/W và L. F đỡ vùng hụt có đường quay lại và lối thoát body block. Buff/Debuff spawn ngẫu nhiên hơn trong tập anchor hợp lệ (không buộc vào nhánh item như Rừng). Host chọn và đồng bộ.

> `[Hình 1.4-03]` Bản phác Núi0/Núi1 từ RC, chưa theo tỷ lệ vật lý. Item anchor là ứng viên, không phải vị trí spawn cố định.

**Đền0:** Hai cánh quanh cột W, hội tụ ở sảnh R rồi vòng qua đà trần C bằng chuỗi bật vách đến GoalZone G. Bệ hẹp, L và bệ sập T tăng độ chính xác. Hai mép G có F và đường quay lại S3–S4. Roof Cap giữ toàn bộ khu tranh đích trong khung.

> `[Hình 1.4-04]` Bản phác Đền0 từ RC: hai cánh, F và G. T là bệ sập theo v1.0.0, vị trí cụ thể chờ greybox.

### 1.4.3. Quy chuẩn ghép module và độ khó

**Chuẩn module/chunk:** Cùng tile grid, kích thước, tọa độ Entry/Exit và vùng trống. Designer chọn thứ tự cố định. Tọa độ, padding chính xác và hình học seam cần chốt trong Map Technical Contract khi dựng greybox, chưa được duyệt số cụ thể.

| Thông số | Preset | Quy tắc |
|---|---|---|
| Tile / viewport / display | 16 × 16 / 640 × 360 / 1280 × 720 px | Giữ baseline |
| Chunk | 640 × 320 px (40 × 20 tile) | Đồng nhất |
| Sector | 640 × 1280 px (40 × 80 tile) | 1 Entry + 2 Challenge + 1 Exit |
| Map | 3 sector / 3840 px | 5 module trong pool |
| Short / Extended chunk count | 3 / 5 chunk | Tune sau playtest; thay challenge count đồng loạt |

> **[CHỜ XEM XÉT] Giới hạn nhảy cho Map Technical Contract** (tính từ thông số v0.1 ở 1.3.2, cần xác nhận bằng prototype):
>
> | Giới hạn | Công thức | Giá trị |
> |---|---|---|
> | Độ cao nhảy tối đa | $V_{max}^2 / 2g$ | ≈ 149 px ≈ 9 tile |
> | Độ cao nhảy tối thiểu | $V_{min}^2 / 2g$ | ≈ 11 px |
> | Thời gian bay khi nhảy max (đáp cùng độ cao) | $2V_{max} / g$ | ≈ 1,13 s |
> | Tầm xa ngang khi nhảy max (đáp cùng độ cao) | $v_h \cdot 2V_{max} / g$ | ≈ 238 px ≈ 15 tile |
> | Thời gian camera Solo cuộn tới Roof Cap | $(3840 - 360) / 16$ | ≈ 218 s ≈ 3,6 phút |
>
> Bệ cao hơn hoặc xa hơn các giới hạn này là không thể tới được, trừ khi có vách nảy hỗ trợ.

Khi đo thời lượng trận trung bình khác đáng kể 10 phút, ưu tiên đánh giá độ khó, loại sớm và tranh GoalZone. Sau đó thêm hoặc bớt Challenge Chunk đồng nhất cho cả năm module. Không scale hình học chunk cũ và không dùng chiều cao để phân tier.

**Yêu cầu khi ghép:**

- Mặt đất liên tục, collider không tắc và hướng nhảy qua mối nối hợp lệ.
- Cách đặt trap và khả năng hồi sinh Main/Aux1/Aux2.
- Đảm bảo sự thống nhất giữa module và phông nền.
- Bệ đủ chiều rộng để nhận biết và chọn hướng, các bề mặt nảy rõ ràng.

**Pacing:**

- **Tier 1 (Rừng0/Núi0):** Giới thiệu căn lực, route dễ đọc, bệ nghỉ thường xuyên, ít mất tiến độ.
- **Tier 2 (Rừng1/Núi1):** Đòi hỏi lựa chọn chiến thuật hoặc đọc route, ít dung sai hơn.
- **Tier 3 (Đền0):** Ưu tiên precision, bounce, bệ sập và GoalZone.

Độ khó không phụ thuộc số chunk hay kích thước.

**Giới hạn hình ảnh và cơ chế:** Trang trí không được che chân nhân vật, bệ hoặc báo hiệu collision. Không bổ sung leo dây, nhảy kép, bơi, gió tác động lực hay platform di động chỉ vì đồ họa có hình những đối tượng đó.

### 1.4.4. GoalZone, vật phẩm và trap trong bản đồ

- **Rừng:** Item ở nhánh phụ chậm hơn tuyến chính để tạo đánh đổi.
- **Núi:** Spawn ngẫu nhiên trên anchor hợp lệ để ưu tiên tìm route.
- **Đền:** Placement không phá hai đường vào GoalZone.
- **Mọi theme [v1.0.1 — CHỐT]:** Nullifier được quyết định spawn khi camera đi vào khu vực chứa anchor, với giới hạn 1 Nullifier trong khung camera (xem 1.2.3).
- Recovery, Nullifier và Direction Lock tuân Global Rules ở mục 1.2.3. Bẫy Đền là bệ sập.

Vùng đích đặt ở sector Đền cuối, đủ rộng để có tương tác tranh chấp nhưng không dễ bị đứng chặn vĩnh viễn. Vùng đích phải đủ rộng để hai nhân vật cùng đứng được ngay cả khi một người mang Nullifier (đối thủ va vào sẽ nảy ra như va tường). Hiệu ứng khu vực phản hồi trạng thái đồng hồ mà không tự thêm luật.

**Đánh giá một module trước khi đưa vào pool:**

- Bậc độ khó đúng. Đường chính vượt được bằng controller thật, và entry/exit vượt được.
- Bệ Main/Aux1/Aux2 nằm trong khung camera. Trap không khóa mọi lối đi.
- Hiệu ứng lợi/bất lợi không làm bản đồ bất khả thi. Nhân vật nổi bật trên nền.
- GoalZone, bệ F ở tầng đích và tuyến quay lại phải cùng nằm trong khung camera tại Roof Cap.

### 1.4.5. Ngôn ngữ thiết kế map chung

Mỗi module phải có tuyến chính khả thi với controller trái/phải hiện hành, nhịp nghỉ, các điểm đáp đọc được và Entry/Exit tương thích. Độ khó tăng theo vị trí sector: tăng yêu cầu đọc route, căn lực hoặc chuỗi thao tác, không chỉ tăng chiều cao.

**Ký hiệu trên sơ đồ:**

| Ký hiệu | Ý nghĩa |
|---|---|
| S | Bệ leo |
| R | Bệ nghỉ |
| F | Bệ đỡ địa hình |
| W | Vách nảy |
| C | Block trần |
| L | Surface modifier (trên bệ Núi/Đền) |
| E / X | Anchor Entry / Exit |
| I | Item spawn |
| B | Regions nhánh item |
| P | Vị trí phục kích |
| T | Bệ sập |
| G | GoalZone |

F đỡ các cú hụt thường gặp, có đường quay lại, không mất HP khi đáp và không lưu tiến độ. F không mặc nhiên là Main/Aux1/Aux2. Choke phải có khoảng tránh hoặc route vòng. Không teleport để sửa lỗi map.

**Ngôn ngữ riêng:** Núi khám phá route. Rừng đánh đổi route nhanh lấy item. Đền thực thi precision/bounce và tranh đích. GDD giữ sơ đồ nguyên lý. Map Design Language đi kèm quản lý blueprint, collider, tọa độ, graph và item/respawn anchors.

**Nghiệm thu 3 cấp (xem Map Design Language):**

1. **Chunk:** Đúng chuẩn, route và graph khả thi, F có đường về.
2. **Module:** Ghép nối và đúng tier/theme, thoát body block.
3. **Full map:** Test cả A/B, AI, LAN, GoalZone/Roof Cap, thêm/bớt chunk, hướng đến 10 phút.

Chỉ xác nhận khi có test thực tế.

---

## 1.5. Thế giới, nhân vật và cốt truyện

### 1.5.1. Mục tiêu và động cơ

Tin đồn về một lọ thuốc trường sinh duy nhất nằm ở đền trên đỉnh núi khiến nhiều nhà thám hiểm cùng lên đường. Vì bảo vật không thể chia, họ vừa đua lên trước vừa tìm cơ hội chặn nhau bằng va chạm.

Đường mòn đã đứt đoạn, chỉ còn bệ đá và tàn tích, giải thích việc phải leo bằng nhảy tích lực. Không cần nhân vật phe phái, quốc vương, tuyển quân hay mũ vàng.

Cốt truyện chủ yếu được kể qua tượng đổ, dấu vết trên vách và đường leo rừng/đá/đền, giảm hội thoại để không cắt mạch lối chơi. Nhà thám hiểm không mang vũ khí. Húc và đạp là cơ chế tự động từ physics, không phải tấn công chủ động.

### 1.5.2. Nhân vật nam — Male Explorer (PixelLab.ai)

Nhân vật nam được nhóm phát triển bằng PixelLab.ai, có tham khảo nhiều nguồn pixel art miễn phí hoặc công khai về silhouette, tỷ lệ, trang phục và hướng chuyển động. Greg 32 × 32 của PixelPigeon chỉ là nguồn tham khảo ban đầu. Nhân vật hiện có khác đáng kể so với Greg và không dùng trực tiếp sprite Greg.

**Tạo hình:** Nhà thám hiểm 32 × 32 gọn, có mũ, áo/vest, khăn hoặc dây đeo, túi nhỏ và ủng lớn. Cần giữ readability ở kích thước hiển thị thật.

**Nguồn asset:** Ghi rõ PixelLab.ai là công cụ tạo/chỉnh sprite. Các free sources cụ thể phải được ghi tên và kiểm tra license riêng.

Bộ ZIP hiện có pose Idle, Moving và Jump_Ready/Crouching. Mỗi state gồm 8 hướng 32 × 32. Đây là hình tĩnh hoặc key pose theo hướng, chưa phải walking cycle hay charge loop nhiều frame đã nghiệm thu.

> `[Hình 1.5-01]` Các tư thế nhân vật nam tạo/chỉnh với PixelLab.ai (ảnh tham khảo).

### 1.5.3. Nhân vật nữ — Female Explorer

Bản nữ được phát triển bằng PixelLab.ai từ các sprite nguyên mẫu và nguồn tham khảo của nhóm, theo cùng phong cách và tỷ lệ lối chơi với nam.

**Nhận diện:** Nón explorer, tóc đỏ nâu buộc lệch, mắt tối giản, miệng nhỏ màu hồng, hai má hồng, khăn đỏ, áo màu be, dây đeo túi, quần xanh và ủng nâu lớn.

**Tính nhất quán gameplay:** Thân hình có thể thon hơn một chút so với nam nhưng vẫn cùng chiều cao hiển thị chính, vị trí chân và điểm neo. Dùng chung collider, khối lượng, lực nhảy và độ nảy.

Bộ ZIP nữ hiện có Idle và Moving với 8 hướng mỗi state. Pose Crouching/ReadyToJump nữ là bản thử nghiệm riêng, cần đối chiếu Idle nữ và Jump_Ready nam trước khi thay vào asset pack. Không tuyên bố bộ nữ đã hoàn thiện animation frame-by-frame.

> `[Hình 1.5-02]` Các tư thế nhân vật nữ. Tư thế chùng người chưa nghiệm thu.

### 1.5.4. Nhân vật và tính công bằng

Cả nam và nữ có cùng thông số vận động, không có khác biệt class hoặc kỹ năng theo giới tính.

Collision box không lấy nguyên bounding box của hình sprite và không tự đổi theo từng pose. Cần thống nhất vị trí gốc, hitbox kích thước thực, vùng đứng của ủng và cảm giác va chạm nếu sprite nữ hẹp hơn nam.

Tối đa 4 người chơi dùng label P1–P4 và màu nhận diện. Đã có concept phối màu P1–P4, nhưng spritesheet/runtime và animation màu tương ứng chưa hoàn thiện. Không có khác biệt lối chơi giữa bốn người.

**Quy ước nhận diện PvP LAN 2–4 người (đề xuất để duyệt):**

- P1 = đỏ, P2 = xanh dương, P3 = xanh lá, P4 = vàng.
- Tag P1–P4 đặt trên đầu nhân vật, có tương phản và viền dễ đọc. Màu tag trùng với điểm nhấn trang phục (khăn, vành mũ, dây đeo).
- Mỗi người chơi giữ collider, mass, jump charge, bounce và tốc độ như nhau. Có thể chọn hình nhân vật nam/nữ độc lập với số người chơi, không ép P1 hoặc P3 luôn là nam.

> `[Hình 1.5-03]` Phương án nhận diện P1 đỏ, P2 xanh dương, P3 xanh lá, P4 vàng. Chưa là spritesheet hoàn chỉnh.

### 1.5.5. Mở đầu, kết thúc và vai trò lượt sống

**Cách kể chuyện MVP:** Môi trường, mô tả ngắn mở đầu và kết quả bằng key pose/text. Cutscene động chi tiết là Future Decision.

Nếu bổ sung cutscene ở phiên bản sau, host đồng bộ skip trong PvP. Solo/PvE xác nhận cá nhân. Không yêu cầu cinematic trong MVP.

Khi mất HP nhưng vẫn còn HP, nhà thám hiểm hụt hơi rồi tìm lại bệ. HP về 0 thì kiệt sức và bỏ cuộc. Không dùng cái chết hoặc hồi sinh ma thuật. Recovery biểu thị hồi phục sức lực ngay, không tạo lớp bảo vệ.

Khi thắng theo điều kiện của mode, màn kết quả nêu người thắng, lý do thắng hoặc draw. Nếu thắng GoalZone hoặc Solo, có thể minh họa giơ lọ thuốc bằng key pose tĩnh. Không cam kết pose hoặc cinematic chưa sản xuất.

---

## 1.6. Định hướng hình ảnh, UI/UX và âm thanh

### 1.6.1. Quy chuẩn pixel art và nguồn mỹ thuật

Sprite nhân vật có độ phân giải nguồn 32 × 32 pixel/pose, định dạng PNG với nền trong suốt. Không upscale/resample để tạo nguồn 32 × 32 giả. Không blur hoặc smoothing làm phá cụm pixel. Trong game có thể hiển thị lớn hơn bằng nearest-neighbor/pixel-perfect scaling, nhưng tệp gốc giữ nguyên 32 × 32.

**Nguồn mỹ thuật môi trường chính:** Open Pixel Project (OPP) Jungle & Temple, có bộ ô hình Rừng/Đền và bảng màu DB32 để tham khảo.

**Núi đá:** Chưa chọn tileset phù hợp. Định hướng hình khối đá phân tán, cạnh rõ, xám lạnh/trung tính và điểm nhấn bệ trơn. Cần kiểm tra pixel scale, palette, outline và license. Concept bảng màu chỉ là đề xuất, không phải asset đã duyệt.

**Các hướng mỹ thuật đã loại khỏi baseline hiện tại:**

- Chroma Dave (tỷ lệ cao). OPP Traveler làm base nhân vật chính.
- Nhân vật mascot quá tròn kiểu Totoro/Matryoshka và hướng chủ đề Lính Ngự Lâm.

Tập trung giữ sprite nguồn và chỉnh vừa đủ, không ép AI regenerate từ bản AI gần nhất. Bản artwork female render lớn chỉ là tham khảo. Asset ingame phải được kiểm tra native 32 × 32.

> `[Hình 1.6-01]` Tư liệu môi trường OPP Rừng và Đền, chưa phải ảnh chơi thử.

> `[Hình 1.6-01b]` Moodboard hình khối và bảng màu đề xuất theo theme. Không thay thế DB32 hoặc asset nguồn.

### 1.6.2. Animation/poses và visual readability

**Visual states tối thiểu:** Idle, Moving, ReadyToJump (crouch). Airborne tạm dùng hình Idle và facing theo vận tốc sau bounce. Jump, Fall, Land và Impact là animation bổ sung, chưa sản xuất xong.

Nếu sau này tạo walking hoặc charge loop, mọi frame cần cùng canvas 32 × 32 và chân neo cùng baseline. Mũ, tóc, áo và ủng giữ tính nhất quán, không nhảy pixel bất thường. Crouch phải thể hiện rõ trạng thái nén lực và có chân bám đất, không tạo tư thế ngồi hoặc đáp đất.

Các pose 8 hướng lưu trong ZIP phục vụ reference. Runtime không bắt buộc dùng đủ 8 hướng nếu lối chơi chỉ đọc trái/phải. Có thể flipX một hướng nếu thiết kế đối xứng, hoặc dùng art riêng khi có tóc buộc lệch hoặc cặp túi.

Kiểm tra ở kích thước hiển thị thực để chắc chắn nhìn rõ hướng và mức tích lực.

### 1.6.3. Giao diện và màn hình thông tin

**Luồng điều hướng đề xuất:** Từ menu chính có ba nhánh:

- **Một người** → Solo / PvE vs Bot (bổ sung so với mockup hiện tại).
- **Nhiều người** → Tạo phòng (chủ phòng là P1) / Vào phòng (IP và cổng nếu cần) → Sảnh chờ.
- **Cài đặt** → Màn hình thiết lập.

Cổng mặc định prototype là 7777. Lỗi kết nối hiển thị thông báo và quay lại lobby/menu. Chi tiết giao diện là wireframe đề xuất, không phải build.

> `[Hình 1.6-02]` Menu chính: Một người / Nhiều người / Cài đặt (bản phác giao diện).

> `[Hình 1.6-03]` Chọn Tạo phòng hoặc Vào phòng khi nhấn Nhiều người.

> `[Hình 1.6-04]` Lobby từ RC. Cần thêm điều khiển Bot Fill trước Start.

> `[Hình 1.6-05]` Hộp thoại Vào phòng: địa chỉ IP LAN bắt buộc, cổng để trống nếu dùng cổng mặc định.

> `[Hình 1.6-06]` Màn hình Cài đặt: âm thanh, độ sáng, điều khiển (bản phác, chức năng chưa hoàn thiện).

**Các luồng điều hướng dự kiến:**

- **Một người:** Mở submenu Solo / PvE vs Bot. Hình menu hiện có chưa vẽ submenu PvE, cần cập nhật khi thực hiện UI.
- **Nhiều người:** Hiển thị Tạo phòng hoặc Vào phòng.
- **Tạo phòng:** Host là P1. Thêm hoặc xóa bot tùy chọn trước khi bắt đầu. Tổng số nhân vật từ 2 đến 4, không thay người giữa trận.
- **Vào phòng:** Mở hộp thoại nhập IP mạng nội bộ và cổng tùy chọn. Nếu bỏ trống, dùng cổng mặc định do game cấu hình. Kết nối thành công thì chuyển vào sảnh chờ.
- **Cài đặt:** Mở màn hình cài đặt theo mockup. Màn Cài đặt điều khiển và màn hướng dẫn phải hiển thị nút hủy nhảy (S/↓).

**Giao diện trong trận cần thể hiện:**

- P1–P4 và màu/tag. Số HP/lượt còn lại bằng số hoặc 3 biểu tượng, không thanh HP. Bot ghi AI/BOT. Ghost bán trong suốt. Người bị loại vào Spectator.
- Mức tích lực. Không biểu diễn một lựa chọn nhảy thẳng.
- Đồng hồ giữ đích (10 s), trạng thái contested và kết quả trận. Quick Match không thuộc baseline.
- Biểu tượng cụ thể của từng hiệu ứng đang tác dụng. Direction Lock hiển thị rõ mục tiêu bị khóa và hướng bị khóa.

Không có bản đồ nhỏ. Các yếu tố hiển thị không được che chân nhân vật hoặc mép bệ. Các màn hình này hiện là bản phác giao diện, chưa phải chức năng đã chạy trong Godot.

> `[Hình 1.6-09]` UI/Game Flow theo baseline. Không có Quick Match.

### 1.6.4. Nhạc nền và hiệu ứng âm thanh

Âm thanh giúp người chơi nhận biết trạng thái nhân vật, kết quả va chạm và diễn biến của ván đấu. Nhóm dự kiến chia thành các nhóm sau:

- **Nhạc nền theo chặng:** Chặng 1 có nhịp độ vừa phải, chặng 2 tăng nhịp, chặng 3 (Đền) có nhịp cao nhất. Nhạc của Đền cần phần lặp khi leo và đoạn cao trào khi tranh đích. Chưa xác nhận nguồn nhạc thử có đủ hai đoạn phù hợp (xem [11]).
- **Di chuyển và tích lực:** Tiếng bước chân. Âm charge đổi cao độ theo mức lực: tăng ở pha Min–Max và giảm ở pha Max–Min. Cần cue chuyển pha rõ nhưng không lặp dày. Dừng ngay khi nhả hoặc hủy thao tác.
- **Nhảy và va chạm:** Tiếng bật nhảy, tiếp đất, va tường và va chạm giữa người chơi. Với va chạm mạnh có thể ghép tiếng phản ứng của nhân vật với tiếng tác động vật lý, nhưng phải giới hạn tần suất để tránh phát lặp liên tục.
- **Vật phẩm và trạng thái:** Nhận Buff, hồi HP, chịu hoặc hết Debuff, rơi/mất HP, respawn/Ghost, bệ sập cảnh báo và khôi phục.
- **Khu vực đích và kết quả:** Tín hiệu đồng hồ bắt đầu, bị tranh chấp/tạm dừng, đặt lại và hoàn tất. Âm thắng hoặc thua.
- **Âm nền môi trường:** Âm rừng, nước, gió, đá và di tích cổ. Tiếng gió chỉ là âm thanh trang trí, không tạo lực gió tác động lên nhân vật.

Đây là danh mục thiết kế, chưa phải danh sách tệp đã nhập vào Godot. Nguồn, giấy phép và tệp được chọn cuối cùng sẽ ghi trong bảng quản lý tài nguyên.

### 1.6.5. Tiếng nhân vật và âm va chạm — nguồn nghe thử

Để trình bày, mỗi nhóm âm dưới đây có liên kết nguồn ở phần Tài liệu tham khảo. Các liên kết dẫn đến trang nguồn hoặc bản nghe thử, không phải âm thanh nhúng trong PDF.

- **Tích lực (Charge-up):** Một âm tổng hợp theo chu kỳ Min–Max–Min: cao độ tăng rồi giảm theo mức lực, có thể kèm cue đảo pha. Âm dừng khi người chơi nhả nút. Nhóm cần tự tạo hoặc chọn thêm. Demo tổng hợp tại [10] không phải tệp cuối và có thể chưa mô phỏng luật mới.
- **Bật nhảy (Jump Release):** Một tiếng nỗ lực ngắn khi nhân vật thực sự rời bệ. Dự kiến chọn biến thể giọng nam và nữ từ Character Grunts and Vocal Efforts [8]. Không phát khi chỉ mới bắt đầu giữ nút tích lực.
- **Va chạm (Collision):** Tiếng "oof" khi xung lực đủ lớn, có thể phối với âm "bonk"/"thump" từ Kenney Impact Sounds [9]. Chỉ phát trên va chạm đạt ngưỡng và có khoảng nghỉ chống trùng lặp. Không phát dày khi các collider còn chạm nhau.
- **Rơi khỏi khung nhìn (Fall):** Tiếng phản ứng riêng của nhân vật, phát một lần tại thời điểm vượt qua mép dưới camera và bị trừ lượt. Giọng tham khảo tại [8]. Hạn chế tiếng hét quá mạnh hoặc không hợp phong cách trò chơi.
- **Các tín hiệu bổ sung:** Tiếng tiếp đất nhẹ, nhận hiệu ứng, hết hiệu ứng, đồng hồ tranh đích và kết quả trận. Chọn sau khi đã thống nhất các âm cơ bản. Không mặc định thư viện tham khảo chứa đủ mọi sự kiện.

**Tình trạng quyền sử dụng của nguồn tiếng tham khảo:**

- Full Grunts là nguồn trả phí. Nhóm chưa xác nhận đã mua hoặc có quyền dùng tệp gốc [8].
- Kenney Impact Sounds được giới thiệu là miễn phí, nhưng vẫn phải lưu giấy phép tại thời điểm tải [9].
- Bản nghe thử tổng hợp [10] chỉ minh họa sự kiện âm thanh, không thay thế tiếng nam/nữ thật.

**Nguyên tắc phát và phối âm:** Giọng nói và âm va chạm được phát ở hai lớp riêng. Điều chỉnh âm lượng theo ngữ cảnh, giới hạn số tiếng nhân vật đồng thời khi có 2–4 người chơi. Chỉ dùng biến thể hoặc cao độ phù hợp sau khi nghe kiểm tra. Tệp đưa vào bản build cần có nguồn, giấy phép và ghi nhận hỗ trợ AI nếu có.

**Bảng event âm thanh:**

| Event | Âm thanh / bus | Quy tắc |
|---|---|---|
| Charge begin / phase / release / cancel | Charge pitch / SFX | Tăng–giảm theo q; stop khi cancel/release |
| Jump / land / wall / player impact | Voice + SFX | Chỉ phát jump thật; impact threshold + cooldown |
| Fall / respawn / Ghost end | Voice + SFX | Một cue cho mỗi event host xác nhận |
| Recovery / Nullifier / Lock | SFX riêng | Đầy HP không có cue nhận Recovery |
| Nullifier sắp hết | SFX | **[CHỜ XEM XÉT]** theo quyết định cảnh báo hết hiệu lực |
| Trap warning / collapse / restore | SFX | Theo state bệ sập |
| Goal enter / contested / reset / victory | SFX + Music | Không phát lặp mỗi tick |
| Sector 1/2/3 / ambience | Music / SFX | Nhịp tăng dần, Temple loop/peak; không dùng audio làm physics |

---

## 1.7. Thiết kế kỹ thuật và các mốc

### 1.7.1. Công nghệ

**Engine và nền tảng:** Godot 4.7 Mono/C# (.NET 8) theo baseline dự án, Windows, Git/GitHub.

**Lý do chọn:** Scene/component 2D, fixed physics step, C# phù hợp kiến trúc phân tách trách nhiệm, ENet/RPC cho LAN, Resource cho tuning và hỗ trợ pixel art. Cần xác minh tương thích engine/SDK và cấu hình máy mục tiêu qua build.

**Các node và tài nguyên Godot dự kiến dùng:**

- **Cấu trúc:** Scene/node, PackedScene. TileMapLayer cho màn chơi.
- **Nhân vật và vật lý:** Sprite2D/AnimatedSprite2D, AnimationPlayer, CollisionShape2D và CharacterBody2D. Xử lý bước vật lý trong `_PhysicsProcess()`, tránh tính xung lực trùng solver.
- **Điều khiển và dữ liệu:** Input Map ánh xạ nút. Resource (`.tres`) cho tuning, module và item.
- **Âm thanh và UI:** AudioStreamPlayer/AudioStreamPlayer2D. Control cho HUD và menu.

Đồ họa nguồn 32 × 32 dùng lọc nearest-neighbor, điểm neo sprite nhất quán và thiết lập pixel art phù hợp. Cấu hình import chưa được xem là kết quả nghiệm thu.

### 1.7.2. Các thành phần hệ thống

Kiến trúc đề xuất chia thành các component với trách nhiệm tách biệt:

- **MatchManager/GameFlow:** Chọn Solo/PvE/PvP, bắt đầu và kết thúc ván đấu, số người và bot, kết quả, chơi lại.
- **InputReader/PlayerController:** A/D, tích lực, nhả, kiểm tra grounded. Đọc hướng tại thời điểm thả Jump (Last Input Wins), kiểm tra Direction Lock lúc thả, xử lý nút hủy S/↓. Không cho nhảy thẳng hoặc air control. Khóa input sau respawn và sau khi hủy (phải nhấn lại Jump).
- **PlayerStateMachine/VisualFacing:** Tách gameplay state và sprite state (idle/move/crouch). Hướng nhìn đổi theo bounce với ngưỡng vx.
- **PhysicsTuning/CollisionResolver:** Va chạm người–người, bounce, bề mặt L có độ bám thấp, Kinetic Nullifier, phát hiện và gỡ kẹt đối hướng. Tránh xung lực trùng lặp.
- **MapAssembler/ModuleCatalog/ChunkCatalog:** Chọn A/B theo seed, ghép thứ tự chunk cố định, kiểm tra Entry/Exit, graph nối, anchor và phiên bản catalog.
- **CameraRig:** Solo tự cuộn. PvE/PvP theo nhân vật còn thi đấu cao nhất. Chỉ lên hoặc giữ nguyên và dừng ở Roof Cap (mọi chế độ).
- **LivesRespawn:** HP, loại/spectator, Main/Aux1/Aux2 theo từng nhân vật, Last Grounded Height và trần hồi sinh, respawn 0 s, pending respawn, Ghost, persistence.
- **BotController/BotPlanner:** FSM + A* trên graph, sinh input hợp lệ vào cùng PlayerController. Chạy local trong PvE hoặc trên host khi Bot Fill.
- **ItemSystem / TrapController:** Recovery +1 HP, Dynamic Item Limit, Nullifier (spawn theo khung camera, giới hạn 1 trong khung), Direction Lock (mục tiêu và hướng ngẫu nhiên do host gieo), lifecycle/cooldown, bệ sập. Host authoritative. Bộ sinh ngẫu nhiên được truyền vào qua dependency injection để unit test cố định được seed.
- **GoalZone/MatchRules:** Default (giữ 10 s), Solo (chạm lọ thuốc), timer pause/reset, last-player-standing, draw cùng tick. Quick Match hoãn.
- **NetworkSession/StateSync:** Host–client PvP, input, trạng thái vật lý, camera, module và lobby. PvE chạy local không cần mạng.
- **HUD, UI, Audio, VFX:** Thể hiện luật và phản hồi của ván đấu.

> `[Hình 1.7-01]` Kiến trúc mục tiêu v1.0.1. Host/local simulation có quyền quyết định. Client hiển thị snapshot, không tự xác nhận kết quả.

Các script/component trên là kiến trúc đề xuất, chưa phải thành phần đã hiện thực đầy đủ. TuningConfig (Godot Resource, `.tres`) chứa các tham số tập trung, tránh magic numbers rải rác trong nhiều script.

### 1.7.3. LAN và tính nhất quán

**LAN:** Godot MultiplayerAPI / ENetMultiplayerPeer + RPC, host authoritative. Client gửi input theo tick (kèm thứ tự phím). Host mô phỏng physics, bot, camera, HP/respawn/Ghost, item, bệ sập, GoalZone và kết quả. Host phát state snapshot/RPC. Client không tự quyết định xung lực hay thắng.

Đồng bộ transform đơn thuần không quyết định quyền sở hữu physics. Các client không tự phát impulse hoặc xác nhận chiến thắng. Phải thử sai lệch hiển thị, độ trễ, tần suất snapshot, bù trễ/interpolation và sửa trạng thái trước khi chốt giải pháp.

**Map consistency:** Host gửi seed, thứ tự module/chunk, phiên bản catalog/tuning, item anchor/state, đồng hồ bẫy và camera. Không chỉ gửi seed. Client phải có cùng catalog. Mismatch thì báo lỗi, không vào trận.

**Kết quả ngẫu nhiên [v1.0.1]:** Mọi kết quả ngẫu nhiên trong trận (spawn item khi camera vào khu vực, mục tiêu và hướng của Direction Lock) do host quyết định và gửi cho client. Client không tự gieo ngẫu nhiên.

**Camera2D:** PvP dùng cùng viewport và camera logic do host quyết định, chỉ lên hoặc giữ nguyên, dừng ở Roof Cap. Client nhận cùng thông số camera. Solo tự cuộn cục bộ và dừng ở Roof Cap. Cần test kích thước cửa sổ và smoothing.

**Các tình huống LAN phải kiểm tra:**

- Jitter, độ trễ và va chạm khi có 3–4 vị trí người chơi/bot.
- Người bị loại, disconnect, thay đổi người dẫn đầu camera và đồng hồ vùng đích.
- Client disconnect: nhân vật bị loại, cập nhật Recovery Limit và điều kiện thắng. Host disconnect: kết thúc trận, client trở về menu có thông báo.
- Reconnect, host migration và bot thay disconnect là Future Decisions.

Phải có bản thử sớm hai máy trước khi thêm scope phụ.

**Cách khởi tạo đối thủ theo chế độ:**

- **Solo:** Dùng controller và level trên một máy, không cần bot hoặc LAN.
- **PvE:** Tạo một BotController local với cùng physics/controller và luật đối kháng. Không cần giả client mạng.
- **PvP:** Theo thiết kế host authoritative qua ENet.

Chỉ khi có build/test chứng minh bot tự quyết định mới được tuyên bố đã hiện thực AI. AI-assisted art không đồng nghĩa với NPC AI, và vẫn phải kiểm tra rubric với giảng viên.

### 1.7.4. Phạm vi tối thiểu và các mốc

**MVP nghiệm thu:** Phải chứng minh 4 ràng buộc đề bài (physics, network, AI, modern game engine) và core loop hoàn chỉnh. Phạm vi dưới đây là baseline đề xuất tích hợp các luật đã duyệt. Ưu tiên tuyến A, hoàn thiện B ở M3. Đây là kế hoạch, không phải bằng chứng hoàn thành.

- **Controller:** Grounded walk, cyclic charge trái/phải, đọc hướng lúc thả Jump với Last Input Wins, hủy khi hướng bị khóa hoặc nhấn S/↓, giữ quán tính và giới hạn vận tốc. Không có air control.
- **Physics:** Va chạm player/terrain, ground shove, anti-stalemate, L có ma sát, bệ sập, F. Không gây mất HP trực tiếp.
- **Gameplay:** Camera theo mode, 3 HP, Recovery, Main/Aux1/Aux2, Ghost, elimination/spectator, GoalZone/last survivor và replay.
- **Item:** Recovery, Kinetic Nullifier, Direction Lock và giới hạn/cooldown. Trap đặc trưng Đền.
- **Chế độ chơi:** Solo. PvE với ít nhất một bot tự quyết định. PvP LAN Default, test tối thiểu hai máy, tổng 2–4 nhân vật có Bot Fill. HUD/menu/lobby/result. Kiểm tra 3–4 slot. Art và audio phản hồi tối thiểu nhất quán.

AI là hạng mục nghiệm thu bắt buộc. Bot chạy cùng controller và có video/log tự chọn tuyến, thực hiện charge, tranh đích. Không tính AI tạo asset là NPC AI.

**Map delivery:** Tuyến A playable đầu tiên. Tuyến B và năm module thuộc pool thiết kế hiện tại dự kiến hoàn thành ở M3. Khi phải rút phạm vi vì playtest hoặc tiến độ, ghi Change Log ASS2 kèm lý do và cập nhật nghiệm thu. Không tự đánh dấu đã xong.

**Future Decisions (ngoài MVP):** Quick Match/tiebreak, Spike Trap, random chunk generation, tăng giới hạn item, camera minimum/escalating scroll, reconnect/host migration, bot thay disconnect, AI nâng cao/nhiều mức khó, cinematic dài, Internet matchmaking, split-screen, theme mới, class, platform chuyển động/gió.

**Các mốc** (thể hiện trình tự tương đối, không thay thế thời hạn của học phần):

| Mốc | Nội dung |
|---|---|
| M0 | Chốt bản GDD baseline, sprite và danh sách test |
| M1 | Prototype controller/physics/camera/lượt/respawn trên một module |
| M2 | LAN 2 máy, authoritative collision/camera, GoalZone |
| M3 | Tích hợp 5 module/2 tổ hợp, chunk validation, item/trap, navigation graph, AI/PvE và Bot Fill; mở rộng test LAN 3–4 nhân vật |
| M4 | Art tích hợp, UI, âm thanh, tune controller và playtest có log |
| M5 | Sửa lỗi, regression, build Windows, README, credits, bản trình bày và demo |

Phân công theo kế hoạch ASS2 v1.3 (07/11/2026). Trách nhiệm map và asset giữ nguyên, cập nhật theo đặc tả chunk và luật v1.0.1. Mốc M0–M5 tương đối, không tự đặt deadline.

**Phân công:**

| Owner | Trách nhiệm | Đầu ra |
|---|---|---|
| TV1 | Rừng0/Rừng1; asset gap; QA bot và respawn | Scene/map, graph, asset register, clip test |
| TV2 | Núi1 ưu tiên A, Núi0 cho B; music/audio/SFX | Scene/map, graph, event map, nguồn/license, clip |
| TV3 | Đền0, GoalZone/Roof Cap; HUD/menu/lobby | Scene/map, graph, UI flow/readability, clip |
| Cả nhóm | Review layout, ghép module, công bằng, playtest, build/README | Test logs, changelog, demo; agent hỗ trợ code theo ticket |

---

## 1.8. Kiểm thử, rủi ro và quyết định mở

Danh sách test nghiệm thu được quản lý trong tài liệu riêng *Acceptance Test Plan v1.0.0*. Các test case cần bổ sung hoặc sửa theo v1.0.1 được liệt kê trong `design/gdd/bounce-bash-v1.0.1-changes.md` (mục D) để cập nhật vào Acceptance Test Plan.

### 1.8.1. Tuning, rủi ro và công việc chưa kiểm chứng

- **Tuning:** Bảng mục 1.3.2 là preset, không phải kết quả cân bằng. Cần đo độ khó, quãng trượt, anti-stalemate, respawn và thời lượng 10 phút trung bình.
- **Map:** Xác định tọa độ Entry/Exit, collider/anchor chi tiết khi dựng greybox. Kiểm tra module bằng controller thật và test A/B. Không đánh dấu hoàn thành chỉ từ sơ đồ.
- **Camera/respawn:** Kiểm chứng safe margin, Roof Cap (cả Solo), PendingRespawn timeout và tránh soft-lock. Bảo toàn High-water Mark. Kiểm tra trần hồi sinh LGH với respawn 0 s và Recovery Buff (test T-EL).
- **Input/Item:** Kiểm tra simultaneous input tick, đọc hướng lúc thả Jump, nút hủy, anchor spawn và spawn Nullifier theo khung camera. Cooldown, vận tốc cap, friction L còn tuning. Luật HP, Recovery, mục tiêu/hướng Direction Lock, giới hạn Nullifier và điều khiển đã chốt.
- **PvP:** Goal hold chốt 10 s. Test đồng thời GoalZone/HP cuối, client disconnect và host rời. Quick Match, reconnect và host migration hoãn.
- **Art:** Rà soát tư thế crouch nữ thử nghiệm, tên hướng và trạng thái, tệp PNG nguồn 32 × 32, nhãn và màu P1–P4, frame animation thực, shader và outline nhất quán.
- **Audio/UI:** Kiểm tra bài nhạc có loop/peak, bộ SFX có giấy phép, mockup màn hình và HUD.
- **AI:** Kiểm tra graph và replanning khi stuck. Tần suất quyết định, cost/risk, sai số và mức khó cần tune. Bot dùng item chung. Không khẳng định AI đã code xong.
- **Rủi ro:** Jump/seam bất khả thi, camera/respawn soft-lock, LAN desync, bot stuck, asset license, scope lớn.
  - **Mitigation:** Greybox từng chunk, test hai máy sớm, kiểm thử AI/camera, asset register, ưu tiên tuyến A, lưu changelog khi giảm scope.

**Trạng thái bằng chứng:** Chỉ đánh dấu đã triển khai khi có scene, build, video, log hoặc kết quả test tương ứng. Tài liệu này xác nhận đặc tả, không xác nhận build.

**Playtest:** Ghi thời lượng trận và từng sector, số lần mất HP, vị trí rơi, tỷ lệ route, thời gian tìm route, thời gian tranh GoalZone, bot stuck và tỷ lệ bị loại trước Đền. Thử nội bộ rồi người ngoài nhóm ở ASS2. Log số người/bot, seed/map, preset, kết quả và thay đổi. Không có số liệu playtest xác nhận tại thời điểm nộp.

### 1.8.2. Quyết định mở sau v1.0.1

| Mục | Trạng thái | Cần gì |
|---|---|---|
| Cảnh báo Nullifier sắp hết | [CHỜ XEM XÉT] | Đề xuất 2 s cuối nhấp nháy kèm SFX |
| Anchor Nullifier trong khung Roof Cap | [CHỜ XEM XÉT] | Cho phép hay cấm |
| Giới hạn nhảy cho Map Technical Contract | [CHỜ XEM XÉT] | Xác nhận bằng prototype |
| ADR vật lý (CharacterBody2D + CollisionResolver) | [CHỜ XEM XÉT] | Nhóm duyệt để ghi ADR |

---

## Nguồn và tài liệu tham khảo

1. GDD reworked 1.4–1.5 (ASS2) — Mở nguồn
2. Bản phác lịch sử v0.3 — Mở nguồn
3. Bảng theo dõi ASS1 — Mở nguồn
4. Mod Jump King tham khảo, không phải thông số chính thức — Mở nguồn
5. Greg 32 × 32, chỉ là tài liệu tham khảo nhân vật — Mở nguồn
6. OPP Jungle and Temple — Mở nguồn
7. PixelLab.ai — công cụ hỗ trợ tạo/chỉnh nhân vật — Mở nguồn
8. Outta This World Audio — Character Grunts and Vocal Efforts SFX Library (nguồn tiếng nhân vật trả phí; tham khảo/đánh giá) — Mở trang nguồn và nghe mẫu nếu nhà cung cấp có hỗ trợ
9. Kenney — Impact Sounds (nguồn tiếng va chạm) — Mở trang nguồn
10. Bounce Bash — SFX Preview v0.8 (âm tổng hợp minh họa, không phải file SFX chính thức) — Tải bản demo HTML trên Drive để mở bằng trình duyệt
11. Marma — Epic Adventure Orchestral Background Music Free Sample (nhạc tham khảo; chưa xác nhận phù hợp phần lặp/cao trào và giấy phép) — Mở trang nguồn nhạc
12. Bounce Bash — Map Design Language, nhóm 28, cập nhật 24/11/2026 — Mở nguồn
13. Bounce Bash — Chốt nội dung GDD, phản hồi thiết kế ngày 01/12/2026

**Tài liệu khác:**

- BK-LMS CO3045 Proposal và Tiêu chí đánh giá — Mở nguồn
- GitBook — How to write a GDD — Mở nguồn
- Game Developer — A GDD Template for the Indie Developer — Mở nguồn
- GDD Template for Beginners — Mở nguồn
- Artsybarrels — Simple GDD Template (chưa kiểm chứng toàn bộ nội dung) — Mở nguồn
- Phân công ASS2 v1.3 (07/11/2026) — Mở nguồn
- Repository BounceBash — prototype v0.1 — Mở nguồn

---

## Phụ lục A — Tư liệu mỹ thuật

Nhân vật nam hiện có ảnh tư thế đứng yên, di chuyển và chùng người chờ nhảy ở kích thước nguồn 32 × 32 theo nhiều hướng. Nhân vật nữ có ảnh đứng yên và di chuyển. Tư thế chùng người của nữ là bản thử nghiệm. Phông nền Rừng/Đền tham khảo từ OPP. Không coi các hình tĩnh là bộ hoạt ảnh hoàn chỉnh hoặc ảnh chụp trò chơi đã chạy.

> `[Hình A1]` Tư liệu tư thế nhân vật đã có. Không thể hiện đủ hoạt ảnh.

> `[Hình A2]` Tư liệu môi trường OPP, chưa phải ảnh lối chơi.

---

## Phụ lục B — Nguồn asset và ghi công

Asset Register ghi file, nguồn, license, AI assistance, trạng thái duyệt và nơi dùng. PixelLab.ai hỗ trợ tạo/chỉnh ảnh nhân vật. Greg chỉ là nguồn tham chiếu, không nhập trực tiếp. Không tuyên bố đã có quyền dùng asset chưa kiểm chứng. Bảng dưới là inventory thiết kế, không phải danh sách asset đã import.

| Asset / nguồn | Dùng ở đâu | Trạng thái / giấy phép |
|---|---|---|
| Male/Female Explorer – PixelLab.ai | Player poses 32 × 32 | Có concept/key pose; nữ crouch cần QA; khai báo AI; kiểm tra nguồn đầu vào |
| Greg 32 × 32 [5] | Tham khảo silhouette | Không dùng trực tiếp |
| OPP Jungle/Temple [6] | Rừng/Đền | Có reference/pack; lưu license và file đã dùng |
| Núi, trap, item icons | Map / HUD | Thiếu hoặc chờ chọn, TV1 phối hợp owner |
| Full Grunts [8] | Voice | Trả phí; chưa xác nhận mua/quyền sử dụng |
| Kenney Impact [9] | Collision SFX | Tham khảo miễn phí; lưu license |
| SFX Preview [10] | Minh họa event | Âm tổng hợp, không phải SFX cuối |
| Marma [11] | BGM tham khảo | Chưa xác minh license/loop; thay nếu không phù hợp |
| UI wireframes / diagrams | GDD, HUD/menu | Concept hỗ trợ AI; không phải screenshot build |

**Khai báo AI:** PixelLab.ai hỗ trợ mỹ thuật. ChatGPT hỗ trợ review, hợp nhất đặc tả, sơ đồ, wireframe và tài liệu. Claude (Claude Code) hỗ trợ rà soát và cập nhật GDD v1.0.1. Agent hỗ trợ code/scene theo kế hoạch ASS2. Nhóm cần bổ sung danh sách công cụ, phạm vi sử dụng thực tế và kiểm chứng từng asset/code trước khi nộp. Không coi AI tạo art là yêu cầu AI gameplay. Thành viên chịu trách nhiệm giải thích phần mình làm.

---

## Change Log

### v1.0.1 — 03/12/2026

Cập nhật theo phản hồi thiết kế ngày 01/12/2026.

**Đã chốt:**

| # | Thay đổi | Mục |
|---|---|---|
| 1 | Goal hold 5 s → **10 s**. Luật tạm dừng khi tranh chấp giữ nguyên | 1.2.5, 1.3.2, 1.6.3 |
| 2 | Kinetic Nullifier giữ 8 s và hiệu lực như v1.0.0 | 1.2.3, 1.3.2 |
| 3 | Nullifier **spawn theo khung camera**: host quyết định khi camera vào khu vực chứa anchor | 1.2.3, 1.4.4, 1.7.3 |
| 4 | Giới hạn Nullifier: **1 trong khung camera**, tính cả vật phẩm và hiệu ứng đang hoạt động | 1.2.3, 1.3.2 |
| 5 | Solo: camera **dừng ở Roof Cap**; thắng khi chạm lọ thuốc, không dùng đồng hồ GoalZone | 1.2.4, 1.2.5, 1.3.2 |
| 6 | Direction Lock: **mục tiêu ngẫu nhiên, hướng ngẫu nhiên** trái/phải; host gieo; Nullifier không chặn Lock | 1.2.3, 1.3.2, 1.7.3 |
| 7 | Ghi thêm ràng buộc: GoalZone đủ rộng để hai người cùng đứng khi một người mang Nullifier | 1.4.4 |
| 8 | Respawn delay 6 s → **0 s** mọi chế độ; chọn điểm respawn tại thời điểm spawn | 1.3.2, 1.3.3 |
| 9 | Đọc hướng tại thời điểm thả Jump; nút hủy **S/↓**; giữ A+D dùng Last Input Wins; sau khi hủy lực về 0 và phải nhấn lại Jump | 1.2.1, 1.6.3, 1.7.2, 1.7.4 |
| 10 | Direction Lock kiểm tra lúc thả Jump: giữ hướng bị khóa thì hủy nhảy. Bỏ luật "hướng đã lưu" | 1.2.3 |
| 11 | Chống "thang máy": **trần hồi sinh theo Last Grounded Height**; Main/Aux1/Aux2 tính theo từng nhân vật | 1.3.2, 1.3.3, 1.7.2 |

**Chờ xem xét:** xem bảng ở mục 1.8.2.

### v1.0.0 — 11/2026

Submission Freeze.
