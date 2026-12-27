# US08 — Cảnh báo 80% / 100%

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế và kết quả kiểm thử local; chưa phải minh chứng nghiệm thu PO (Done).

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 3 | 9 | Must | Đặng Quang Anh | US06 (#25), US07 (#26), US04 (#34) | R1.0 |

Issue [#35](https://github.com/phamdungx1303-dev/SmartPocket/issues/35) · T034–T036

## User Story
Là sinh viên, tôi muốn nhận cảnh báo trong app khi gần hoặc vượt ngân sách.

## Acceptance Criteria
- [ ] AC01. Dưới 80% không cảnh báo; 80% đến dưới 100% cảnh báo gần ngưỡng.
- [ ] AC02. Từ 100% trở lên cảnh báo đạt/vượt hạn mức; không cộng thu.
- [ ] AC03. Cập nhật sau tạo/sửa/xóa; tách biệt tháng và UserId.

## Thiết kế kỹ thuật đã triển khai
Không thay đổi schema hay migration; cảnh báo được tính trực tiếp từ bảng `Budgets` và `Transactions` qua `GetMonthlyProgressAsync` (theo `UserId` từ principal, `AsNoTracking`, chỉ tính `TransactionType.Expense` theo biên tháng bao gồm `01..DaysInMonth`).

- **Quy tắc ngưỡng chính xác (`T034`):**
  - `BudgetAlertLevel` (`None`, `Near`, `Exceeded`) và `VndAmountParser.EvaluateBudgetAlert(limitAmount, spentAmount)`:
    - Không có hạn mức (`<= 0` hoặc `null`) hoặc `spent <= 0` → `None`.
    - `spent >= limit` (`>= 100%`) → `Exceeded` (bao gồm cả mốc đúng `100%`, không đổi `BudgetProgressItemDto.IsExceeded` của `US07` để giữ tương thích).
    - Ngưỡng `80%` dùng phép nhân chéo `BigInteger`: `5 * spent >= 4 * limit` (chính xác tuyệt đối, không làm tròn `79,9999%`, không tràn `decimal.MaxValue`).
  - `BudgetProgressItemDto.AlertLevel` và `BudgetAlertItemDto` (`IsOverLimit`, `OverAmount`, `RemainingAmount`).
  - `IBudgetService` / `BudgetService`: thêm `GetMonthlyAlertsAsync(userId, year, month, ct)` và `GetCategoryAlertAsync(userId, categoryId, year, month, ct)`.
- **Hiển thị trong ứng dụng (`T035`):**
  - **`/Budgets`:** thêm khu vực banner cảnh báo tháng (`role="region"`) liệt kê các danh mục đạt ngưỡng (sắp xếp `Exceeded` trước `Near`), kèm nhãn chữ rõ ràng (`Cảnh báo gần ngưỡng`, `Cảnh báo đạt hạn mức`, `Cảnh báo vượt hạn mức`), số tiền VND và `%` thực tế (xử lý an toàn cả khi tỷ lệ vượt miền `decimal`). Trong từng dòng tiến độ cũng gắn nhãn chữ + màu tương phản cao (`budget-near` màu hổ phách `#7c4700`/`#fff7e6`, `budget-exceeded` màu đỏ `#b42337`/`#fdf0f2`), không dựa riêng vào màu.
  - **`/Transactions/Expense/{id}`:** dùng `ExpenseReceiptViewModel(Transaction, BudgetAlertItemDto?)` hiển thị ngay cảnh báo trong app (nếu có) sau khi ghi khoản chi, kèm link chuyển tới `/Budgets?year={YYYY}&month={M}`.

## UI
Thông báo trong app có chữ và màu tương phản cao, `overflow-wrap: anywhere` và responsive sạch ở `<= 600px` / `375px`. Áp dụng [Design System](../ux/design-system.md).

## Kết quả kiểm thử local (`T036`)

Ngày 26/12/2026 trên nhánh `feature/US08-budget-alert` (từ `develop` `34e7e75`):
- `dotnet restore SmartPocket.slnx` → đạt.
- `dotnet build SmartPocket.slnx --configuration Release --no-restore` → `0 Warning(s)`, `0 Error(s)`.
- `dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore --logger "trx;LogFileName=US08-local.trx"` → **142/142 passed** (`0 failed`, `0 skipped`, `18 s`), gồm **25 test cases** mới trong `tests/SmartPocket.Tests/BudgetAlertsTests.cs`.
- HTTP smoke (Release, SQLite tạm): `GET /health` → `200`, `GET /Budgets` (chưa đăng nhập) → `302` tới `/Account/Login?ReturnUrl=%2FBudgets`.

### TC-US08-01 — Unit (AC01–02)
- Given: Limit 100k, spent 79k/80k/99k/100k/101k.
- When: Tính alert từng giá trị.
- Then: None, Near, Near, Exceeded, Exceeded theo biên.
- Kết quả local: Đạt (`EvaluateBudgetAlert_BoundaryThresholds_ReturnsExpectedLevel` kiểm tra thêm `null`, `0`, `79.999,99`, `99.999,99`; `EvaluateBudgetAlert_ExtremeDecimalValues_NeverOverflows`).

### TC-US08-02 — Integration (AC03)
- Given: u1 spent 80k, hạn mức 100k; u2 riêng.
- When: Sửa chi xuống 79k rồi xóa.
- Then: Alert mất, tháng/u2 không đổi.
- Kết quả local: Đạt (`Alerts_CreateEditAndDeleteExpense_UpdatesAlertsAndIsolatesMonthsAndUsers` kiểm tra đủ luồng ghi `80.000` → hiện cảnh báo trên receipt và `/Budgets` → thêm thu `500.000` không làm đổi cảnh báo → sửa xuống `79.000` mất cảnh báo → sửa `100.000` đạt hạn mức → sửa `101.000` vượt hạn mức → xóa về `0 ₫` mất cảnh báo → tháng `11/2026` và tài khoản `u2` giữ nguyên).
- Kiểm tra bổ sung: không đặt hạn mức không hiện cảnh báo, mã hóa HTML chống XSS trên tên danh mục ở banner và receipt, tỷ lệ cực đại `decimal.MaxValue / 1` không lỗi 500, loại bỏ triệt để mọi phép `Sum`/`SumAsync` kiểu `decimal` trong `BudgetService` bằng kiểu `ExactDecimal` (`BigInteger` + scale) nên cả danh mục **có hạn mức** lẫn **chưa đặt hạn mức** khi tràn tổng chi (`decimal.MaxValue + 1`) đều trả `200` sau POST và F5 với tổng chi/số vượt chính xác (`BudgetedAndUnbudgetedOverflow_ReceiptAndBudgetsPageReturn200WithExactTotalsAfterReload`, `ExactDecimal_SumSubtractAndTryToDecimal_HandleOverflowAndFractions`), và định dạng chung `VndAmountParser.FormatUtilizationPercent` hiển thị `< 80%` / `< 100%` khi giá trị sát ngưỡng bị làm tròn qua biên ở cả banner `/Budgets`, dòng tiến độ và trang xác nhận (`Alerts_SubThresholdRounding_DisplaysConsistentLessThanLabelsAcrossAllViews`, `FormatUtilizationPercent_NearThresholds_NeverContradictsAlertLevel`).

## Ngoài phạm vi
Không email/SMS/push; không tạo alert sai owner/tháng; không thêm bảng DB mới.

## Nghiệm thu
Chờ CI, kiểm tra trình duyệt desktop/`375px` (nếu bổ sung ảnh demo), peer review/Approve và PO acceptance theo [DoD](../process/scrum.md). Không đánh Done khi chưa đủ điều kiện.
