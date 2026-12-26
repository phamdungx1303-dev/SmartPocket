# US04 — Sửa/xóa giao dịch

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 3 | 8 | Must | Phạm Anh Dũng | US03 | R1.0 |

Issue [#34](https://github.com/phamdungx1303-dev/SmartPocket/issues/34) · T031–T033

## User Story
Là sinh viên, tôi muốn sửa hoặc xóa khoản đã nhập để chỉnh sai sót.

## Acceptance Criteria
- [ ] AC01. Sửa dữ liệu hợp lệ và lưu đúng bản ghi của mình.
- [ ] AC02. Xóa có xác nhận; hủy không thay đổi dữ liệu.
- [ ] AC03. ID người khác bị từ chối; tổng thu/chi và ngân sách cập nhật.

## Thiết kế kỹ thuật
ID + owner kiểm tra server cho edit/delete; valid data, POST CSRF; cập nhật số liệu từ source.

### Triển khai

US03 đã tích hợp qua PR #30. Bản `develop` tại `7758634` đạt 105/105 test khi kiểm tra ngày 26/12/2026. PO Phạm Anh Dũng đã xác nhận nghiệm thu Sprint 2 trước khi bắt đầu T031.

| Công việc | Cách triển khai | Kiểm tra |
| --- | --- | --- |
| T031 | Từ lịch sử, mở `GET /Transactions/Edit/{id}` hoặc `GET /Transactions/Delete/{id}` để xem giao dịch. Kiểm tra chủ sở hữu ở cả GET và POST. POST cùng đường dẫn cần token hợp lệ, xóa cần thêm `confirm=true`. Khi thành công, chuyển hướng về lịch sử. | TC-US04-02, khách chưa đăng nhập, ID sai và POST thiếu token. |
| T032 | Dùng lại form số tiền, ngày, danh mục và ghi chú. Giữ loại giao dịch theo bản ghi. Trang xác nhận xóa hiển thị thông tin khoản cần xóa. Hủy quay về lịch sử. | TC-US04-01, dữ liệu sai, danh mục sai loại, màn hình 375px và desktop. |
| T033 | Sau mỗi thao tác, tải lại lịch sử, tổng tháng và tiến độ ngân sách. Kiểm tra cả tháng cũ và tháng mới khi đổi ngày. | TC-US04-01, TC-US04-02, đối chiếu dữ liệu SQLite của hai tài khoản. |

Ca hồi quy cho US08 dùng hạn mức 100.000 VND. Sửa khoản chi từ 80.000 xuống 79.000 rồi xóa. Kiểm tra số đã chi lần lượt là 80.000, 79.000 và 0 VND. Phần cảnh báo thuộc #35.

Dữ liệu và ràng buộc trong [ERD](../data/erd.md), [data dictionary](../data/dictionary.md) và [kiến trúc](../architecture/system.md). Dùng schema hiện có, không thêm migration.

## UI
Form edit có dữ liệu hiện tại; xác nhận xóa/hủy, feedback lỗi và thành công. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Kết quả kiểm thử local

Chạy `dotnet test SmartPocket.slnx -c Release --no-restore --logger "trx;LogFileName=US04-local.trx"` trên SQLite riêng. 117/117 test đạt, gồm 12 trường hợp US04. Chrome trên bản publish Release ở 375px và 1280px kiểm tra sửa thu/chi, hủy xóa, xác nhận xóa, F5 và ngân sách. Log TRX và 6 ảnh `US04-*.png` nằm trong `tests/SmartPocket.Tests/TestResults/`.

### TC-US04-01 — Integration (AC01–03)
- Given: u1 Expense 50k nằm trong budget.
- When: Sửa 70k; hủy xóa; xác nhận xóa.
- Then: Chi cập nhật 70k; hủy giữ; xác nhận xóa và trừ tổng chi.
- Kết quả đạt. `Expense_EditCancelAndDelete_RecalculatesTotalsAndBudget` xác nhận tổng chi và ngân sách sau sửa, hủy, xóa, thử lại POST và chuyển từ 80.000 xuống 79.000 VND. `Income_ChangingMonthAndCategory_UpdatesBothMonthlyTotals` xác nhận đổi tháng, danh mục và xóa khoản thu.

### TC-US04-02 — Security (AC03)
- Given: ID giao dịch của u2.
- When: POST edit/delete dưới u1.
- Then: Từ chối; record u2 không đổi.
- Kết quả đạt. `Changes_RejectOtherUsersOnGetAndPost` xác nhận HTTP 404, bản ghi giữ nguyên. Kiểm tra thêm khách chưa đăng nhập, thiếu CSRF, thiếu xác nhận, số tiền và ngày sai, danh mục ngoài quyền hoặc sai loại.

## Ngoài phạm vi
Không dùng GET để xóa, không sửa dữ liệu người khác.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
