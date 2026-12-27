# US14 — Tiến độ mục tiêu

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 5 | 3 | Must | Phạm Anh Dũng | US12, US13 | R1.0 |

Issue [#48](https://github.com/phamdungx1303-dev/SmartPocket/issues/48) · T054–T056

## User Story
Là sinh viên, tôi muốn xem phần trăm tiến độ tự động để biết số tiền còn thiếu.

## Acceptance Criteria
- [ ] AC01. Hiển thị đã góp, mục tiêu, còn thiếu, % đúng.
- [ ] AC02. Đạt/vượt mục tiêu đánh dấu hoàn thành; thanh tối đa 100%.
- [ ] AC03. Không chia cho 0; cập nhật tức thì sau góp, đúng UserId.

## Thiết kế kỹ thuật
Trang `/SavingsGoals` dùng tổng góp chính xác `ExactTotalContributed` từ US13 theo người dùng và mục tiêu. Số còn thiếu bằng mục tiêu trừ tổng góp, tối thiểu 0 ₫. Hoàn thành khi tổng góp đạt hoặc vượt mục tiêu, so sánh trước khi làm tròn. Mục tiêu không dương trả về tiến độ 0 và chưa hoàn thành.

Tỷ lệ hiển thị tối đa hai chữ số thập phân, giữ dấu bất đẳng thức khi làm tròn sát 0% hoặc 100%. Thanh tiến độ dừng ở 100%, tỷ lệ vẫn hiển thị phần vượt. Sau POST góp tiền, trang danh sách tính lại từ dữ liệu đã lưu.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Thanh tối đa 100%, text % thật kể cả vượt; cập nhật sau góp. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử local
### TC-US14-01 — Unit/UAT (AC01–03)
- Given: Goal 1tr, tổng góp 0/500k/1tr/1.2tr.
- When: Mở progress từng trường hợp.
- Then: 0/50/100/120%; thanh tối đa100%; trạng thái hoàn thành từ100%.
- Kết quả: Đạt trên Chrome 375px và 1280px. Sau mỗi lần góp và F5, tỷ lệ đúng 0/50/100/120%, thanh hiển thị 0/50/100/100%, còn thiếu lần lượt 1.000.000/500.000/0/0 ₫. Mục tiêu thứ hai giữ nguyên 0%. Khi số dư đã hết, yêu cầu góp thêm bị từ chối và tiến độ vẫn là 120%.

### Hồi quy và minh chứng

- 219/219 test đạt, gồm 9 ca `SavingsGoalProgressTests`. Kiểm tra mục tiêu không dương, số tiền lẻ, làm tròn sát 100%, tổng góp vượt `decimal.MaxValue`, hai tài khoản và cập nhật sau POST góp tiền.
- Restore, build Release (0 cảnh báo, 0 lỗi), publish và smoke đạt. `/health` trả 200, khách vào `/SavingsGoals` nhận 302. Dùng SQLite riêng với 7 migration đến `AddSavingsDeposits`. US14 chỉ tính giá trị hiển thị từ dữ liệu hiện có.
- Chrome không gặp lỗi console, HTTP 4xx/5xx hoặc tràn ngang trong luồng demo. TRX `US14-regression.trx` và 12 ảnh `US14-*.png` lưu local tại `tests/SmartPocket.Tests/TestResults/`.

## Ngoài phạm vi
Không tự sửa lịch sử giao dịch hoặc số dư.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
