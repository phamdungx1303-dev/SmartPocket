# US10 — Biểu đồ cột thu/chi

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế và kết quả kiểm thử local; chưa phải minh chứng nghiệm thu PO (Done).

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 4 | 10 | Must | Đặng Quang Anh | US01 (#6), US02 (#7), US04 (#34) | R1.0 |

Issue [#41](https://github.com/phamdungx1303-dev/SmartPocket/issues/41) · T042–T045

## User Story
Là sinh viên, tôi muốn so sánh thu và chi theo tháng để đánh giá tài chính.

## Acceptance Criteria
- [ ] AC01. Hai series thu/chi theo thứ tự tháng.
- [ ] AC02. Tháng không có dữ liệu =0; tổng khớp dữ liệu của mình.
- [ ] AC03. Đổi khoảng tháng cập nhật chart, đơn vị VND, responsive.

## Thiết kế kỹ thuật đã triển khai
Không thay đổi schema hay migration; dùng lại bảng `Transactions`, `ExactDecimal` (`BigInteger` + `Scale`) và thư viện **Chart.js 4.5.1** lưu cục bộ (`wwwroot/lib/chart.js/`, giống bản của PR #43 để tránh xung đột).

- **Truy vấn & tổng hợp (`T042`):**
  - Mở rộng `ExactDecimal` với `operator +`, `Sum(IEnumerable<ExactDecimal>)` và `ToChartDouble()` (đảm bảo không bao giờ trả `NaN`/`Infinity` cho Chart.js).
  - `ICashFlowReportService` / `CashFlowReportService`: `GetMonthlyComparisonAsync(userId, fromYear, fromMonth, toYear, toMonth, ct)` lọc `AsNoTracking()` theo `UserId` từ principal, biên ngày bao gồm (`01..DaysInMonth`), chỉ lấy `TransactionType.Income` và `TransactionType.Expense` (không cộng `SavingsDeposit`).
  - Tổng hợp bằng `ExactDecimal.Sum(...)` (không dùng SQLite `decimal` `SUM`/`SumAsync` nên không tràn `decimal.MaxValue`). Duyệt tháng bằng số nguyên `(year, month)` để an toàn ở biên `01/0001`–`12/9999`, tự động điền `0` cho tháng thiếu dữ liệu.
- **Controller & Route (`T043`):**
  - `CashFlowController` (`[Authorize]`, `[ResponseCache(NoStore = true)]`): `GET /CashFlow?fromMonth=YYYY-MM&toMonth=YYYY-MM`.
  - Mặc định khi không truyền tham số: 6 tháng gần nhất (kể cả tháng hiện tại). Khi truyền tham số: kiểm tra đủ hai biên, định dạng `YYYY-MM` (`0001-01`..`9999-12`), không đảo ngược và tối đa `24` tháng; lỗi hiển thị `role="alert"` và ẩn biểu đồ/bảng.
- **UI & Chart.js (`T044`):**
  - Liên kết **Thu chi theo tháng** trong `_Layout.cshtml` khi đã đăng nhập.
  - Trang `/CashFlow` gồm bộ chọn khoảng tháng + 3 nút chọn nhanh (`3`, `6`, `12` tháng gần nhất), 3 thẻ tổng hợp (`Tổng thu`, `Tổng chi`, `Chênh lệch`), biểu đồ cột hai series **Thu nhập** (`#08734d`) / **Chi tiêu** (`#b42337`) với trục Y đơn vị VND (`₫`) và tooltip dùng đúng chuỗi server-formatted, cùng bảng chi tiết từng tháng.
  - Khi không có giao dịch trong khoảng: hiển thị empty state rõ ràng và không nạp `<canvas>`/script Chart.js.
  - Mobile `<= 600px` (`375px`): thẻ KPI xếp dọc và bảng tự chuyển thành thẻ dọc có nhãn (`Tháng`, `Thu nhập`, `Chi tiêu`, `Chênh lệch`), không tràn ngang.

## Kết quả kiểm thử local (`T045`)

Ngày 27/12/2026 trên nhánh `feature/US10-monthly-income-expense-chart` (từ `develop` `3ce6a4e`):

- **Vòng kiểm tra 1 — Build, Test & Audit:**
  - `dotnet restore SmartPocket.slnx` → đạt.
  - `dotnet build SmartPocket.slnx --configuration Release --no-restore` → `0 Warning(s)`, `0 Error(s)`.
  - `dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore --logger "trx;LogFileName=US10-local.trx"` → **158/158 passed** (`0 failed`, `0 skipped`, `20 s`), gồm **16 test cases** mới trong `tests/SmartPocket.Tests/MonthlyCashFlowTests.cs`.
  - Audit mã nguồn: không có phép `Sum`/`SumAsync` kiểu `decimal` trong `CashFlowReportService.cs`; không đụng các file của PR #43 (`DashboardController.cs`, `TransactionService.cs`, `History.cshtml`, `history.css`, `docs/specs/README.md`).
- **Vòng kiểm tra 2 — Publish Release & Chrome thật (`1280×800` và `375×812`):**
  - `dotnet publish -c Release --no-build` và áp dụng đủ 5 migration lên SQLite riêng ngoài thư mục publish.
  - Tài nguyên tĩnh (`site.css`, `cashflow-chart.css`, `chart.umd.min.js`, `cashflow-chart.js`, `bootstrap-grid.min.css`) đều trả HTTP `200`, đúng `Content-Type`, có nội dung đầy đủ (brotli).
  - Kiểm tra dữ liệu `TC-US10-01` (`01/2026`: thu `500.000`, chi `200.000`; `02/2026`: rỗng → `0 ₫`; `03/2026`: thu `100.000`, chi `50.000`) → KPI hiển thị `600.000 ₫` / `250.000 ₫` / `+350.000 ₫`; biểu đồ cột Chart.js vẽ đúng cột xanh/đỏ, trục Y `0 ₫`–`500.000 ₫`, đúng sau F5.
  - Kiểm tra `1280×800` và `375×812`: **0 console errors**, **0 HTTP 4xx/5xx**, không tràn ngang, không cắt chữ; bảng chuyển dạng thẻ dọc gọn ở `375px`.
  - Kiểm tra nhãn trục Y động theo bước chia (`cashflow-chart.js`) trên Chrome `1280×800` và `375×812`:
    - `0,02 ₫` / `0,01 ₫` (`01/2026`): đủ 11 nhãn phân biệt `0 ₫`, `0,002 ₫`, `0,004 ₫`, ..., `0,02 ₫` (0 trùng, 0 lỗi console, không tràn ngang).
    - `0,002 ₫` / `0,001 ₫` (`02/2026`): đủ 11 nhãn phân biệt `0 ₫`, `0,0002 ₫`, `0,0004 ₫`, ..., `0,002 ₫` (0 trùng, 0 lỗi console, không tràn ngang).
  - Kiểm tra empty state (`05/2026`–`06/2026`) và khoảng tháng đảo ngược (`03/2026`–`01/2026`) đều hiển thị đúng.

### TC-US10-01 — Integration/UAT (AC01–03)
- Given: Tháng 1 thu 500 chi 200, tháng 2 rỗng, tháng 3 thu 100 chi 50 (nghìn).
- When: Xem bar 3 tháng.
- Then: Series thu 500/0/100, chi 200/0/50; đúng thứ tự và đơn vị.
- Kết quả local: Đạt (`CashFlow_ThreeMonthRange_OrdersChronologicallyFillsMissingMonthWithZeroAndMatchesTotals` + Chrome `1280px`/`375px`).

### TC-US10-02 — Security (AC02)
- Given: u2 có thu/chi trong tháng 1.
- When: Xem dashboard u1.
- Then: Số liệu u2 không xuất hiện.
- Kết quả local: Đạt (`CashFlow_OtherUsersDataAndTamperedUserId_AreStrictlyIsolated`, kiểm tra kèm `userId` giả trên query).
- Kiểm tra bổ sung: khách chưa đăng nhập redirect `/Account/Login`, chuyển năm (`2026-12`–`2027-02`), ngày nhuận (`2028-02-29`), biên `0001-01` & `9999-12`, khoảng tháng sai/đảo ngược/thiếu 1 biên/>24 tháng, tổng vượt `decimal.MaxValue` không lỗi 500 và đồng bộ ngay sau tạo/sửa/xóa (`US04`).

## Ngoài phạm vi
Không cộng `SavingsDeposit` vào `Expense`; không sửa `DashboardController.cs` / trang pie chart `US09` (tích hợp tổng hợp dashboard thuộc `#42`).

## Nghiệm thu
Chờ CI, peer review/Approve và PO acceptance theo [DoD](../process/scrum.md). Không đánh Done khi chưa đủ điều kiện.
