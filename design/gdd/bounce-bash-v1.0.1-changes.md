# Bounce Bash — Tóm tắt thay đổi GDD v1.0.0 → v1.0.1

*Cập nhật 03/12/2026, theo phản hồi thiết kế của nhóm ngày 01/12/2026 và lần chốt tiếp theo.*
GDD đầy đủ: `design/gdd/bounce-bash-gdd-v1.0.1.md`.

---

## A. Đã chốt

| # | Nội dung | Luật mới |
|---|---|---|
| 1 | Goal hold | **10 s** (cũ: 5 s). Có tranh chấp thì đồng hồ tạm dừng, như cũ |
| 2 | Kinetic Nullifier | Giữ **8 s**, hiệu lực như v1.0.0. Đếm từ lúc nhặt |
| 3 | Spawn Nullifier | Anchor ứng viên chọn sẵn khi vào trận. Khi camera đi vào khu vực chứa anchor, host mới quyết định có spawn hay không |
| 4 | Giới hạn Nullifier | **Tối đa 1 trong khung camera**, tính cả vật phẩm trên map và hiệu ứng đang hoạt động. Vật phẩm chưa nhặt mà đã ra khỏi khung thì không còn tính |
| 5 | Solo | Camera **dừng ở Roof Cap**. Thắng khi chạm lọ thuốc. Không dùng đồng hồ GoalZone |
| 6 | Direction Lock: mục tiêu, hướng | **Mục tiêu ngẫu nhiên** (đối thủ còn thi đấu, trừ người nhặt). **Hướng khóa ngẫu nhiên** trái/phải. Host gieo, client chỉ nhận kết quả. Nullifier không chặn Lock |
| 7 | GoalZone | Phải đủ rộng để hai người cùng đứng, kể cả khi một người mang Nullifier |
| 8 | Respawn delay | **0 s** mọi chế độ. Điểm respawn chọn **lúc spawn**. Ghost 1 s giữ nguyên |
| 9 | Hướng nhảy | Hướng = phím A/D **đang giữ lúc thả Jump**. Giữ cả A và D → Last Input Wins. Không giữ hướng nào → hủy nhảy |
| 10 | Nút hủy nhảy | **S / ↓** trong lúc Charging. Sau mọi lần hủy: lực về 0, phải nhả rồi nhấn lại Jump |
| 11 | Direction Lock: kiểm tra | Chỉ kiểm tra **lúc thả Jump**. Giữ hướng bị khóa → hủy nhảy. Bỏ luật "hướng đã lưu" |
| 12 | Chống "thang máy" | **Trần hồi sinh theo Last Grounded Height** (xem mục B) |

## B. Cơ chế chống "thang máy"

**Vấn đề:** camera là đáy chung, nên rơi khỏi đáy có thể đưa nhân vật về một bệ cao hơn chỗ vừa đứng. Người chơi có thể cố ý rơi để bỏ qua đoạn khó. Khi delay = 0 s, việc này không tốn thời gian; Recovery còn hoàn lại HP.

**Last Grounded Height (LGH):** độ cao bệ cuối cùng nhân vật đứng vững (≥ 0,05 s). Mỗi nhân vật có LGH riêng.

**Luật chọn điểm respawn:**

| Trường hợp | Cách nhận biết | Hồi sinh ở đâu |
|---|---|---|
| **Tự rơi** (nhảy hụt, cố ý rơi, bị húc) | Có điểm hợp lệ trong khung camera **không cao hơn LGH** | Điểm **cao nhất** trong số đó → về gần chỗ cũ, mất 1 HP, không lời độ cao |
| **Bị bỏ lại** (camera kéo lên vượt qua nhân vật) | Mọi điểm hợp lệ trong khung đều cao hơn LGH | Điểm **thấp nhất** trong khung → mất 1 HP, là cái giá của việc tụt hậu |
| Không có điểm hợp lệ | — | PendingRespawn, spawn ngay khi có điểm |

**Recovery:** không cần thêm luật. Đã không còn cách tự rơi để lời độ cao, nên Recovery chỉ giúp người thật sự bị bỏ lại — đúng Pillar 3.

## C. Chờ xem xét

| Mục | Cần gì |
|---|---|
| Cảnh báo Nullifier sắp hết | Đề xuất: 2 s cuối icon nhấp nháy kèm SFX |
| Anchor Nullifier trong khung Roof Cap | Cho phép hay cấm |
| Giới hạn nhảy (≈ 149 px cao, ≈ 238 px xa) | Xác nhận bằng prototype rồi đưa vào Map Technical Contract |
| ADR vật lý | Duyệt ghi ADR: CharacterBody2D + CollisionResolver tự viết, không dùng RigidBody2D |

## D. Test case cần thêm vào Acceptance Test Plan

*Acceptance Test Plan v1.0.0 không có trong repo. Danh sách dưới đây viết mới cho các mục đã thay đổi, để nhóm chép vào tài liệu đó.*

**GoalZone:**

| ID | Thiết lập | Kết quả mong đợi |
|---|---|---|
| T-GZ-01 | 1 nhân vật đứng một mình trong GoalZone | Thắng đúng sau 10 s |
| T-GZ-02 | A giữ được 6 s thì B vào vùng | Đồng hồ A dừng ở 4 s còn lại. B rời vùng → A tiếp tục từ 4 s |
| T-GZ-03 | A rời vùng khi còn 3 s | Đồng hồ A reset về 10 s |
| T-GZ-04 | A mang Nullifier đứng trong vùng, B đi vào | B nảy ra khi va vào A nhưng vẫn đứng được trong vùng. Đồng hồ A dừng |

**Nullifier:**

| ID | Thiết lập | Kết quả mong đợi |
|---|---|---|
| T-NU-01 | Một Nullifier đang nằm trong khung, camera vào khu vực có anchor khác | Không spawn Nullifier thứ hai |
| T-NU-02 | Một nhân vật đang có hiệu ứng Nullifier, camera vào khu vực có anchor | Không spawn Nullifier |
| T-NU-03 | Nullifier chưa nhặt trôi ra khỏi đáy khung, camera vào khu vực có anchor mới | Được phép spawn Nullifier mới |
| T-NU-04 | Theo dõi anchor trước và sau khi camera vào khu vực | Chỉ quyết định spawn khi khu vực vào khung. Client thấy cùng kết quả với host |
| T-NU-05 | Nhặt Nullifier, đo thời gian | Hết đúng sau 8 s. Respawn trước 8 s thì mất ngay |

**Solo:**

| ID | Thiết lập | Kết quả mong đợi |
|---|---|---|
| T-SO-01 | Đứng yên chờ camera cuộn tới đỉnh | Camera dừng ở Roof Cap, khung chứa GoalZone, F và tuyến quay lại |
| T-SO-02 | Chạm lọ thuốc | Thắng ngay, không có đồng hồ 10 s |

**Direction Lock:**

| ID | Thiết lập | Kết quả mong đợi |
|---|---|---|
| T-DL-01 | PvP 4 nhân vật, nhặt Lock 100 lần với seed cố định | Mục tiêu không bao giờ là người nhặt hoặc người đã bị loại. Mục tiêu và hướng không lệch hẳn về một phía |
| T-DL-02 | PvP LAN 2 máy, nhặt Lock | Host và client hiển thị cùng mục tiêu, cùng hướng |
| T-DL-03 | Mục tiêu đang có Nullifier | Lock vẫn có hiệu lực |
| T-DL-04 | PvE, người chơi nhặt Lock | Mục tiêu luôn là bot |
| T-DL-05 | Lock Left, Charging, thả Jump khi giữ A | Hủy nhảy, lực về 0 |
| T-DL-06 | Đang Charging thì bị Lock | Charging không bị ngắt, chu kỳ lực tiếp tục |

**Điều khiển:**

| ID | Thiết lập | Kết quả mong đợi |
|---|---|---|
| T-IN-01 | Charging, giữ D rồi thả D, sau đó thả Jump | Hủy nhảy, lực về 0 |
| T-IN-02 | Charging, giữ A, nhấn thêm D, thả Jump khi giữ cả hai | Nhảy phải (Last Input Wins) |
| T-IN-03 | Charging, nhấn S | Hủy nhảy, lực về 0. Giữ Jump tiếp không tích lực. Nhả rồi nhấn lại Jump thì tích lực từ Min |
| T-IN-04 | PvE, bot dùng luật hướng mới | Bot vẫn nhảy được, không nhảy thẳng |

**Respawn và chống "thang máy":**

| ID | Thiết lập | Kết quả mong đợi |
|---|---|---|
| T-RS-01 | Rơi khỏi đáy camera khi còn HP | Hồi sinh ngay (cùng tick hoặc tick kế), Ghost 1 s |
| T-RS-02 | Không có điểm hợp lệ | PendingRespawn, không mất thêm HP, spawn ngay khi có điểm |
| T-EL-01 | Solo hoặc PvP: đứng trên bệ trong khung, cố ý nhảy rơi khỏi đáy | Hồi sinh **không cao hơn** bệ vừa đứng |
| T-EL-02 | PvP: Leader leo nhanh, camera kéo lên vượt qua nhân vật B đứng yên | B mất 1 HP, hồi sinh ở điểm hợp lệ **thấp nhất** trong khung |
| T-EL-03 | Như T-EL-02, sau đó B nhặt Recovery | Ghi lại độ cao và thời gian B mất so với Leader, để playtest đánh giá |
| T-EL-04 | Bệ LGH là bệ sập đã sập | Hồi sinh ở điểm cao nhất còn lại không cao hơn LGH |
| T-EL-05 | B đứng trong khung, bị A húc rơi khỏi đáy | Hồi sinh không cao hơn bệ B vừa đứng |
