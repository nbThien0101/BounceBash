# Bounce Bash — Change Notes & Decision Log v1.0.1

**Trạng thái:** Đã duyệt đặc tả, phát hành 03/12/2026. Baseline: GDD v1.0.0; phản hồi ngày 01/12/2026 và quyết định review bổ sung. Chưa xác nhận hiện thực/playtest.

## Các quyết định đã chốt
| ID | Hạng mục | v1.0.0 | v1.0.1 | Lý do / vị trí |
|---|---|---|---|---|
| D-01 | GoalZone | 5 giây (preset). | 10 giây; pause khi tranh chấp, reset về 10 giây khi rời vùng. Solo không dùng timer. | Tăng thời gian giữ đích theo quyết định ngày 01/12. §1.2.5, 1.3.2; T09. |
| D-02/03 | Tụt hậu và tiến độ ở Đền | Camera chung, hồi sinh ưu tiên điểm thấp; chưa mô tả riêng nguy cơ kết hợp Recovery. | Ghi nhận nhóm đã báo cáo xử lý “thang máy”; cần kiểm chứng với Recovery. Không thêm luật chờ đối thủ ở GoalZone. | Giữ luật camera/HP; không coi lỗi đã được loại bỏ. §1.2.5, 1.3.3; T07a, T09. |
| D-04 | Nullifier và spawn theo camera | Tối đa 1 item hoặc hiệu ứng trên toàn trận; anchor hợp lệ; 8 giây. | Map/anchor chọn khi vào trận, quyết định spawn khi camera vào vùng. Chỉ spawn nếu không có item Nullifier trong camera VÀ không có nhân vật (kể cả bot) đang có buff; đủ cooldown/anchor. Item ngoài camera không chặn spawn mới. | Giữ 8 giây và hiệu lực; bỏ giới hạn toàn map đối với item chưa nhặt. §1.2.3, 1.3.2, 1.4.4, 1.7; T08, T08a, T12. |
| D-05 | Solo Camera | Auto-scroll; thắng khi chạm lọ thuốc. | Dừng tại Roof Cap; chạm lọ thuốc thắng, không giữ GoalZone. | Làm rõ phạm vi Roof Cap và luật Solo. §1.2.4–1.2.5, 1.7.3; T06, T09. |
| D-06 | Direction Lock: mục tiêu và hướng | Chưa chốt cách chọn đối thủ/hướng; cấm trái hoặc phải. | Chọn ngẫu nhiên một đối thủ còn thi đấu; chọn ngẫu nhiên trái hoặc phải để khóa. Giữ hiệu ứng khi respawn. | Chốt cách chọn; không thay đổi duration preset hoặc cap. §1.2.3, 1.3.2, 1.7; T08, T12. |
| D-07 | Respawn Delay | 6 giây (preset); Main/Aux1/Aux2 và fallback. | 0 giây cho mọi mode. Nếu HP > 0 và có điểm hợp lệ, hồi sinh ngay; cập nhật Main/Aux1/Aux2 liên tục, chọn tại thời điểm spawn. Nếu không có điểm hợp lệ thì PendingRespawn; HP = 0 bị loại. | Giảm thời gian mất quyền điều khiển; giữ Ghost, ưu tiên điểm thấp, không hạ camera. §1.2.2, 1.3.2–1.3.3, 1.7.2; T07/T07a. |
| D-08 | Jump Direction / Last Input Wins | Lưu hướng hợp lệ trong Charging, kể cả nhả A/D trước Jump. | Chỉ đọc A/D đang giữ tại thời điểm nhả Jump. Hai phím cùng giữ: Last Input Wins; nhả phím ưu tiên trước Jump thì xét phím còn giữ. Nhả hết hướng trước Jump: hủy. | Yêu cầu giữ hướng đến lúc release; giữ chu kỳ Min–Max–Min và không nhảy thẳng. §1.2.1, 1.7.2/4; T02. |
| D-09 | Direction Lock và hủy nhảy | Hướng bị cấm xóa hướng đã lưu. Không có nút hủy riêng. | Nếu hướng ưu tiên lúc nhả Jump bị cấm thì hủy, không tự đảo sang hướng khác. Không thêm nút S/mũi tên xuống. Nhả cả A/D trước Jump để hủy; nhả rồi nhấn lại Jump để charge mới. | Đơn giản hóa điều khiển; đề xuất nút xuống bị loại. §1.2.1, 1.2.3; T02, T08. |

## Các điểm còn mở
- Chính sách dọn item ngoài camera, cooldown chi tiết, cảnh báo hết hiệu lực, anchor Roof Cap, giới hạn nhảy/vận tốc, ADR vật lý và kiểm chứng chống “thang máy” khi có Recovery. Thứ tự sự kiện không phân biệt được cùng tick cần test.
- Không bổ sung nút hủy riêng. Hai đề xuất P-07/P-08 đã được thay thế bằng các quyết định D-07–D-09; điều kiện active buff của Nullifier đã chốt tại D-04.
- PPTX, Canva, Map Design Language chưa đồng bộ v1.0.1; không thay đổi các phiên bản cũ.
- GDD, Acceptance Test Plan, nguồn LaTeX và bảng so sánh Word thuộc bản phát hành này.
