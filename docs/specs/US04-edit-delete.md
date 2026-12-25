# US04 — Sửa/xóa giao dịch

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 3 | 8 | Must | Phạm Anh Dũng | US03 | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn sửa hoặc xóa khoản đã nhập để chỉnh sai sót.

## Acceptance Criteria
- [ ] AC01. Sửa dữ liệu hợp lệ và lưu đúng bản ghi của mình.
- [ ] AC02. Xóa có xác nhận; hủy không thay đổi dữ liệu.
- [ ] AC03. ID người khác bị từ chối; tổng thu/chi và ngân sách cập nhật.

## Thiết kế kỹ thuật
ID + owner kiểm tra server cho edit/delete; valid data, POST CSRF; cập nhật số liệu từ source.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Form edit có dữ liệu hiện tại; xác nhận xóa/hủy, feedback lỗi và thành công. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US04-01 — Integration (AC01–03)
- Given: u1 Expense 50k nằm trong budget.
- When: Sửa 70k; hủy xóa; xác nhận xóa.
- Then: Chi cập nhật 70k; hủy giữ; xác nhận xóa và trừ tổng chi.
- Kết quả: Not Run.

### TC-US04-02 — Security (AC03)
- Given: ID giao dịch của u2.
- When: POST edit/delete dưới u1.
- Then: Từ chối; record u2 không đổi.
- Kết quả: Not Run.

## Ngoài phạm vi
Không dùng GET để xóa, không sửa dữ liệu người khác.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
