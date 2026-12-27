# US11 — Xuất CSV

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế và kết quả kiểm thử local; nghiệm thu chính thức chờ peer review và PO xác nhận.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 6 | 7 | Should (R1.1) | Đặng Quang Anh | US03, US04 | R1.1 |

Issue [#54](https://github.com/phamdungx1303-dev/SmartPocket/issues/54) · T058–T060

## User Story
Là sinh viên, tôi muốn tải lịch sử giao dịch tháng dưới dạng CSV để lưu trữ.

## Acceptance Criteria
- [ ] AC01. CSV gồm ngày, loại, danh mục, số tiền và ghi chú của mình, đúng tháng.
- [ ] AC02. UTF-8, escape quote/phẩy/xuống dòng; chống spreadsheet formula injection.
- [ ] AC03. Tháng rỗng trả tiêu đề; tổng và số bản ghi khớp lịch sử.

## Thiết kế kỹ thuật
- `ITransactionCsvExportService` / `TransactionCsvExportService` tái sử dụng `ITransactionService.GetHistoryAsync(userId, start, end, null)` để đảm bảo cùng phạm vi `UserId`, khoảng tháng lịch và thứ tự mới nhất trước như trang Lịch sử. Không thay đổi schema hay migration.
- Định dạng CSV chuẩn RFC 4180 (CRLF `\r\n`), **UTF-8 có BOM** (`0xEF, 0xBB, 0xBF`), đúng 5 cột: `Ngày,Loại,Danh mục,Số tiền (VND),Ghi chú`.
  - `Ngày`: `yyyy-MM-dd` (`InvariantCulture`).
  - `Loại`: `Thu` hoặc `Chi`.
  - `Số tiền (VND)`: `0.############################` (`InvariantCulture`, không làm tròn).
  - `Danh mục` & `Ghi chú`: trung hòa formula injection bằng tiền tố `'` khi ô bắt đầu bởi `=`, `+`, `-`, `@`, `\t`, `\r` hoặc bắt đầu bằng `=`, `+`, `-`, `@` sau khoảng trắng/xuống dòng đầu; escape `"` thành `""` và bọc ngoặc kép nếu có `,`, `"`, `\r`, `\n`.
- Endpoint `GET /Transactions/ExportCsv?year=YYYY&month=M` (`[Authorize]`, `Cache-Control: no-store`): mặc định tháng/năm hiện tại nếu bỏ trống, trả `400` khi tháng/năm không hợp lệ, trả file `text/csv; charset=utf-8` dạng attachment `smartpocket-giao-dich-YYYY-MM.csv`.
- Giao diện `/Transactions/History` bổ sung thẻ **Xuất CSV theo tháng** (mặc định theo tháng lọc hoặc tháng hiện tại).

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). Xem [kiến trúc](../architecture/system.md).

## UI
Thẻ **Xuất CSV theo tháng** nằm giữa bộ lọc và danh sách giao dịch; responsive desktop (`1280×800`) và mobile (`375×812`). Áp dụng [Design System](../ux/design-system.md).

## Case kiểm thử local
### TC-US11-01 — Integration (AC01–02)
- Given: Tháng 12/2026 u1 có 3 giao dịch gồm danh mục/ghi chú tiếng Việt, dấu phẩy, ngoặc kép, xuống dòng, `=HYPERLINK("http://evil")` và `=SUM(1)`; u1 có giao dịch tháng kề; u2 có giao dịch tháng 12.
- When: Tải `/Transactions/ExportCsv?year=2026&month=12&userId={u2}` và parse bằng RFC 4180 parser.
- Then: `200`, `text/csv; charset=utf-8`, `attachment`, `Cache-Control: no-store`, UTF-8 BOM, 1 header + 3 dòng u1 (bỏ qua `userId` giả, tháng kề và dữ liệu u2), escape nguyên vẹn tiếng Việt/phẩy/quote/newline, vô hiệu tiền tố công thức ở cả Danh mục và Ghi chú, tổng và số bản ghi khớp `GetHistoryAsync`.
- Kết quả: Đạt (`TransactionCsvExportTests.ExportCsv_ExportsOnlyOwnedMonthTransactions_Utf8Bom_EscapedAndNeutralized`).

### TC-US11-02 — Edge (AC03)
- Given: Tháng 11/2026 của u1 không có giao dịch (trong khi u1 có giao dịch tháng 12 và u2 có giao dịch tháng 11).
- When: Tải `/Transactions/ExportCsv?year=2026&month=11`.
- Then: `200`, UTF-8 BOM, chỉ có đúng 1 dòng header và không lộ dữ liệu.
- Kết quả: Đạt (`TransactionCsvExportTests.ExportCsv_EmptyMonthReturnsHeaderOnlyWithUtf8Bom`).

### Hồi quy và minh chứng
- Build Release: `0 Warning(s)`, `0 Error(s)`.
- Test tự động: **238/238 pass**, `0 Failed`, `0 Skipped` (219 test cũ + 19 test mới trong `TransactionCsvExportTests`: khách `302`, `TC-US11-01`, `TC-US11-02`, 7 tiền tố công thức nguy hiểm ở cả `Danh mục` & `Ghi chú`, biên tháng 2 năm nhuận `2024-02`, từ chối tháng/năm sai `400`, mặc định tháng hiện tại và UI form trên `/Transactions/History`). TRX local: `tests/SmartPocket.Tests/TestResults/US11-local.trx` (gitignored).
- UAT Chrome (`Production`, SQLite tạm riêng, 7 migration đến `AddSavingsDeposits`, `http://127.0.0.1:5185`):
  - `/health` → `200`; khách truy cập `/Transactions/ExportCsv` → `302` `/Account/Login`.
  - Desktop `1280×800`: đăng ký `uat_us11`, tạo danh mục `Lương`/`Ăn uống`, ghi thu `1.000.000 ₫` (`Lương, "tháng 12"`) và chi `150.000 ₫` (`=SUM(1)`), tải CSV `12/2026` (`200`, `text/csv; charset=utf-8`, `attachment; filename=smartpocket-giao-dich-2026-12.csv`, `cache-control: no-store,no-cache`, `155` bytes) và tháng rỗng `1/2025` (`200`, `55` bytes header-only).
  - Mobile `375×812` (emulated): bố cục 1 cột gọn, `Tháng`/`Năm` cạnh nhau, nút `Xuất CSV` full-width, không tràn ngang.
  - Console: `0` lỗi/cảnh báo; Network: `0` HTTP `500`, toàn bộ stylesheet nạp `200`/`304`.
- Schema/Migration: Không thay đổi schema hay migration.

## Ngoài phạm vi
Không export đa user, không xuất dữ liệu bí mật và không lưu file CSV trên server.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có review và PO acceptance thì không đánh Done.
