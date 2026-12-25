# US12 — Tạo mục tiêu

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 5 | 6 | Must | Phạm Anh Dũng | TECH | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn đặt số tiền và thời hạn mục tiêu để có động lực tích góp.

## Acceptance Criteria
- [ ] AC01. Tên bắt buộc, mục tiêu >0, hạn không trước ngày hiện tại.
- [ ] AC02. Lưu mục tiêu chính mình với tổng góp ban đầu =0.
- [ ] AC03. Danh sách hiện tên, hạn và số tiền; không truy cập mục tiêu người khác.

## Thiết kế kỹ thuật
SavingsGoal tên, target >0, deadline hợp lệ; user server, tổng góp từ deposit ban đầu 0.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Form mục tiêu, list tên/hạn/số tiền, empty state. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US12-01 — Integration (AC01–03)
- Given: Tên Laptop, target 5tr, hạn 31/12/2027.
- When: Tạo goal, reload.
- Then: 1 goal u1, total góp=0, ngày/tên đúng.
- Kết quả: Not Run.

### TC-US12-02 — Negative (AC01)
- Given: Tên rỗng, target 0, hạn trước hôm nay.
- When: Gửi form.
- Then: Validation, không lưu.
- Kết quả: Not Run.

## Ngoài phạm vi
Không tự thiết kế công thức số dư hoặc deposit.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
