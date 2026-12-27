# US12 — Tạo mục tiêu

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 5 | 6 | Must | Phạm Anh Dũng | TECH | R1.0 |

Issue [#46](https://github.com/phamdungx1303-dev/SmartPocket/issues/46) · T047–T049

## User Story
Là sinh viên, tôi muốn đặt số tiền và thời hạn mục tiêu để có động lực tích góp.

## Acceptance Criteria
- [ ] AC01. Tên bắt buộc, mục tiêu >0, hạn không trước ngày hiện tại.
- [ ] AC02. Lưu mục tiêu chính mình với tổng góp ban đầu =0.
- [ ] AC03. Danh sách hiện tên, hạn và số tiền; không truy cập mục tiêu người khác.

## Thiết kế kỹ thuật
PO xác nhận nhóm đã thống nhất schema `SavingsGoals` gồm Id, UserId, Name, TargetAmount, Deadline. Khóa chính Id và khóa thay thế (Id, UserId) cho phép US13 tham chiếu mục tiêu cùng chủ sở hữu. US12 tạo bảng này trong migration `AddSavingsGoals`. US13 quản lý khoản góp bằng migration riêng.

- `GET /SavingsGoals` hiển thị form và danh sách của tài khoản hiện tại, ưu tiên hạn gần nhất. Liên kết từ trang Tài khoản.
- `POST /SavingsGoals/Create` nhận Form.Name, Form.TargetAmount, Form.Deadline và antiforgery token. Lấy UserId từ Identity. Tên được bỏ khoảng trắng hai đầu, số tiền dùng định dạng VND hiện có. Hạn tính theo ngày lịch của máy chủ như các giao dịch.
- Khi lưu thành công, chuyển về danh sách để F5 không gửi lại form. Mục tiêu mới có tổng góp ban đầu 0 ₫. US13 sẽ tính tổng từ các khoản góp, US14 hiển thị tiến độ.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Form mục tiêu, list tên/hạn/số tiền, empty state. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử local
### TC-US12-01 — Integration (AC01–03)
- Given: Tên Laptop, target 5tr, hạn 31/12/2027.
- When: Tạo goal, reload.
- Then: 1 goal u1, total góp=0, ngày/tên đúng.
- Kết quả: Đạt. Sau F5 chỉ có một mục tiêu Laptop, hạn 31/12/2027, mục tiêu 5.000.000 ₫ và đã góp 0 ₫.

### TC-US12-02 — Negative (AC01)
- Given: Tên rỗng, target 0, hạn trước hôm nay.
- When: Gửi form.
- Then: Validation, không lưu.
- Kết quả: Đạt. Tên trống hoặc chỉ có khoảng trắng, tiền rỗng, âm, 0, sai định dạng và ngày sai hoặc trước hôm nay đều bị từ chối. Hạn hôm nay hợp lệ.

### Hồi quy và minh chứng

- 185/185 test đạt, gồm 18 ca `SavingsGoalTests`. Kiểm tra khách, POST thiếu CSRF, giả mạo UserId, hai tài khoản, mã hóa tên, tiền lẻ, ràng buộc SQLite và reload.
- Chrome 375px và 1280px trên bản publish với SQLite riêng. Kiểm tra danh sách rỗng, lỗi số tiền, tạo mới, F5 và sắp xếp theo hạn. Không gặp lỗi console, HTTP 4xx/5xx hoặc tràn ngang trong luồng demo.
- Restore, build Release, publish và smoke thành công. `/health` trả 200, khách vào `/SavingsGoals` nhận 302. TRX `US12-regression.trx` và 10 ảnh `US12-*.png` lưu local trong `tests/SmartPocket.Tests/TestResults/`.
- Migration `20261227061155_AddSavingsGoals` áp dụng thành công trên SQLite mới và trên DB kiểm thử tại `AddBudgets`. EF Core xác nhận model khớp snapshot. Khi nâng cấp, kiểm tra đường dẫn và sao lưu DB trước. Rollback về `AddBudgets` sẽ xóa bảng và dữ liệu mục tiêu. Với DB đã sử dụng, khôi phục từ bản sao lưu đã kiểm chứng.

## Ngoài phạm vi
Không tự thiết kế công thức số dư hoặc deposit.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
