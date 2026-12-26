# US06 — Hạn mức tháng

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế và kết quả kiểm thử local; chưa phải minh chứng nghiệm thu PO (Done).

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 2 | 8 | Must | Đặng Quang Anh | US05, US01, T028 (#23) | R1.0 |

Issue [#25](https://github.com/phamdungx1303-dev/SmartPocket/issues/25) · T021–T024 · Thống nhất thiết kế: [S2-01-budget-kickoff.md](S2-01-budget-kickoff.md)

## User Story
Là sinh viên, tôi muốn đặt giới hạn chi cho mỗi danh mục theo tháng.

## Acceptance Criteria
- [ ] AC01. Chọn danh mục chi của mình, tháng và hạn mức VND >0.
- [ ] AC02. Mỗi UserId/CategoryId/Month có một hạn mức; sửa không tạo trùng.
- [ ] AC03. Từ chối số âm/0 hoặc danh mục người khác; lưu và đọc lại đúng.

## Thiết kế kỹ thuật đã triển khai
- **Entity & Schema (`T021`, migration `20261226120649_AddBudgets`):**
  - Bảng `Budgets`: `Id`, `UserId` (max 450, FK `AspNetUsers.Id` `Restrict`), `CategoryId`, `CategoryType` (cố định `'Expense'`, CHECK `CK_Budgets_CategoryType`), `MonthStart` (`DateOnly` lưu `TEXT`, CHECK `CK_Budgets_MonthStart`: `substr(MonthStart, 9, 2) = '01'`), `LimitAmount` (`decimal` lưu `TEXT`, CHECK `CK_Budgets_LimitAmount`: `CAST(LimitAmount AS NUMERIC) > 0`).
  - Composite FK `(CategoryId, UserId, CategoryType)` → `Categories(Id, UserId, Type)` (`ON DELETE RESTRICT`, tái sử dụng `AK_Categories_Id_UserId_Type`).
  - Unique index `IX_Budgets_UserId_CategoryId_MonthStart` trên `(UserId, CategoryId, MonthStart)`.
  - Chi tiết cập nhật tại [ERD](../data/erd.md) và [data dictionary](../data/dictionary.md).
- **Parser dùng chung & Service (`T022`):**
  - Tách `VndAmountParser` dùng chung giữa `TransactionViewModel` (`US01`/`US02`) và `BudgetFormViewModel` (`US06`).
  - `IBudgetService` / `BudgetService`: `GetMonthlyBudgetsAsync(userId, year, month, ct)` (`AsNoTracking`) và `UpsertAsync(userId, input, ct)` (kiểm tra owner + `TransactionType.Expense` + `LimitAmount > 0`, cập nhật không tạo trùng, xử lý `DbUpdateException` nếu va chạm unique index).
- **Controller & Routes:**
  - `BudgetsController` (`[Authorize]`, `[ResponseCache(NoStore = true)]`, CSRF toàn cục `AutoValidateAntiforgeryTokenAttribute`):
    - `GET /Budgets?year={YYYY}&month={M}&editCategoryId={id}`: hiển thị tháng được chọn, form upsert và danh sách hạn mức đã đặt của user (nếu `editCategoryId` thuộc user và có hạn mức trong tháng thì nạp sẵn vào form).
    - `POST /Budgets/Save`: bind `BudgetFormViewModel` (`CategoryId`, `Year`, `Month`, `LimitAmount` đều nullable không mặc định để chặn thiếu trường), bỏ qua `UserId`/`CategoryType` từ payload, redirect PRG về `GET /Budgets?year={YYYY}&month={M}` kèm `TempData["BudgetSuccess"]`.

## UI (`T023`)
Liên kết **Ngân sách** trong `_Layout.cshtml` khi đã đăng nhập. Giao diện `/Budgets` gồm bộ chọn tháng/năm + nút tháng trước/sau an toàn ở biên `01/0001`–`12/9999`, biểu mẫu thêm/sửa hạn mức, tổng hạn mức và danh sách hạn mức tháng kèm nút **Sửa** và trạng thái rỗng. CSS riêng `wwwroot/css/budgets.css`, responsive ở `900px` và `600px` (hướng tới `375px`). Áp dụng [Design System](../ux/design-system.md).

## Kết quả kiểm thử local (`T024`)

Ngày 26/12/2026:
- `dotnet restore SmartPocket.slnx` → đạt.
- `dotnet build SmartPocket.slnx --configuration Release --no-restore` → `0 Warning(s)`, `0 Error(s)`.
- `dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore --logger "trx;LogFileName=US06-local.trx"` → **96/96 passed** (`0 failed`, `0 skipped`), gồm **26 test cases** mới trong `tests/SmartPocket.Tests/BudgetsTests.cs`.
- HTTP smoke check bản Release trên SQLite tạm: `GET /health` → `200`, `GET /Budgets` (chưa đăng nhập) → `302` đến `/Account/Login?ReturnUrl=%2FBudgets`.

### TC-US06-01 — Integration (AC01–02)
- Given: u1, Food, 12/2026, 1.000.000 VND.
- When: Lưu rồi sửa 1.200.000.
- Then: Đúng 1 budget, hạn mức sau F5 = 1.200.000.
- Kết quả local: Đạt (`SaveBudget_CreateThenUpdateSameCategoryAndMonth_UpdatesSingleRecordAndPersistsAfterReload`, `SaveBudget_DifferentMonthsAndCategories_KeepSeparateBudgets`).

### TC-US06-02 — Negative (AC03)
- Given: Limit 0/-1, category u2.
- When: POST budget.
- Then: Từ chối, không ghi budget sai quyền hoặc âm.
- Kết quả local: Đạt (`SaveBudget_InvalidLimitAmounts_RejectedWithoutPersisting`, `SaveBudget_OmittedRequiredFields_RejectedWithoutPersisting`, `SaveBudget_OutOfRangePeriod_RejectedWithoutPersisting`, `SaveBudget_ForeignOrIncomeCategoryAndUserTampering_RejectedAndIsolated`, `SaveBudget_WithoutAntiforgeryToken_ReturnsBadRequest`).
- Kiểm tra bổ sung: biên `12/9999`, `02/2028`, `01/0001`, XSS encoding + cô lập `editCategoryId`, cộng tổng vượt `decimal.MaxValue` bằng `BigInteger` (`VndAmountParser.FormatExactSum`, không làm tròn, không tràn HTTP 500, vẫn xem/F5/sửa được: `SaveBudget_TwoCategoriesSumExceedingDecimalMaxValue_RendersExactTotalAndAllowsReloadAndEdit`, `FormatExactSum_HandlesEmptyFractionalAndOverflowWithoutRounding`), và nâng cấp migration `AddBudgets` từ `20261226020657_AddTransactions` kèm kiểm thử trực tiếp ràng buộc CHECK/FK/unique trên SQLite thật (`AddBudgetsMigration_UpgradesFromAddTransactionsAndEnforcesSqliteConstraints`).

## Ngoài phạm vi
Chưa gồm progress đầy đủ (`US07`), cảnh báo (`US08`).

## Nghiệm thu
Chờ CI, UAT desktop/mobile `375px` (nếu bổ sung ảnh demo), peer review/Approve và PO acceptance theo [DoD](../process/scrum.md). Không đánh Done khi chưa đủ điều kiện.
