# S2-01 / T028 — Pair kickoff US06 & thống nhất thiết kế ngân sách (US06 / US07)

**Issue:** [#23](https://github.com/phamdungx1303-dev/SmartPocket/issues/23) · **Sprint 2 (Day 4)** · **0 SP (TECH, 1.5h)** · **Phụ trách:** Đặng Quang Anh (`@dangquanganh-0909`) · **Phối hợp / Review:** Phạm Anh Dũng (`@phamdungx1303-dev`, PO)

**Trạng thái:** SM (`@dangquanganh-0909`) đã xác nhận các đề xuất `D-S2-01`–`D-S2-04` ngày 26/12/2026; chờ PO (`@phamdungx1303-dev`) xác nhận chính thức và Approve PR #29. Chưa viết mã nguồn `US06`/`US07` trong task này.

---

## 1. Kiểm tra baseline `develop` (`7fc0e2d`)

Sprint 1 đã tích hợp đầy đủ trên `develop` tại commit `7fc0e2d` (PR #17–#22, `61/61` test pass, 4 migration: `InitialCreate` → `AddIdentity` → `AddCategories` → `AddTransactions`):

- **`Categories`:** đã có alternate key duy nhất `AK_Categories_Id_UserId_Type (Id, UserId, Type)` từ migration `20261226020657_AddTransactions` và unique index `(UserId, Type, NormalizedName)`.
- **`Transactions`:** dùng `decimal` (`Amount`, CHECK `CAST(Amount AS NUMERIC) > 0`), `DateOnly` (`OccurredOn`), composite FK `(CategoryId, UserId, Type)` → `Categories(Id, UserId, Type)` (`ON DELETE RESTRICT`), index `IX_Transactions_UserId_OccurredOn`.
- **Services hiện có:**
  - `ICategoryService`: `GetUserCategoriesAsync`, `GetOwnedCategoryAsync(userId, categoryId, expectedType)`, `GetDropdownOptionsAsync(userId, type)`.
  - `ITransactionService`: `CreateAsync`, `GetOwnedTransactionAsync`, `GetMonthlyTotalsAsync(userId, year, month)` (dùng cận trên bao gồm ngày cuối tháng `DateTime.DaysInMonth`).
- **Bảo mật:** `[Authorize]` mặc định (`SetFallbackPolicy`), CSRF toàn cục (`AutoValidateAntiforgeryTokenAttribute`), `UserId` lấy từ principal (`UserManager.GetUserId(User)`).

---

## 2. Đề xuất schema `Budget` & migration (`T021` — `AddBudgets`)

Áp dụng một migration duy nhất trong Sprint 2: **`AddBudgets`**, nối tiếp sau `20261226020657_AddTransactions`. `US03` (`#24`) không cần migration.

| Cột | Kiểu C# / SQLite | Ràng buộc |
| --- | --- | --- |
| `Id` | `int` / `INTEGER` | PK, autoincrement |
| `UserId` | `string` / `TEXT` (max 450) | Required; FK → `AspNetUsers.Id` (`ON DELETE RESTRICT`) |
| `CategoryId` | `int` / `INTEGER` | Required |
| `CategoryType` | `TransactionType` / `TEXT` (max 16) | Required, luôn gán `TransactionType.Expense` phía server; CHECK `CategoryType = 'Expense'` |
| `MonthStart` | `DateOnly` / `TEXT` (`yyyy-MM-01`) | Required, chuẩn hóa ngày 1 của tháng; CHECK `substr(MonthStart, 9, 2) = '01'` |
| `LimitAmount` | `decimal` / `TEXT` (VND) | Required; CHECK `CAST(LimitAmount AS NUMERIC) > 0` (không dùng `float`/`double`) |

- **Composite FK:** `(CategoryId, UserId, CategoryType)` → `Categories(Id, UserId, Type)` (`ON DELETE RESTRICT`).
  - Tái sử dụng trực tiếp `AK_Categories_Id_UserId_Type` hiện có — **không cần rebuild bảng `Categories`** khi migrate SQLite.
  - Bảo đảm ngay ở tầng DB rằng hạn mức chỉ gắn với danh mục **chi** (`Expense`) thuộc **đúng chủ sở hữu** (`UserId`).
- **Unique index:** `IX_Budgets_UserId_CategoryId_MonthStart` trên `(UserId, CategoryId, MonthStart)` — đảm bảo mỗi `(UserId, CategoryId, Month)` có đúng 1 hạn mức.
- **Rollback:** hạ về `AddTransactions` sẽ xóa bảng `Budgets` và dữ liệu hạn mức (bắt buộc sao lưu trước nếu có dữ liệu cần giữ).

---

## 3. Quy tắc upsert & validation (`T022`)

- **Xác định chủ sở hữu:** `UserId` lấy từ `UserManager.GetUserId(User)`; bỏ qua mọi `UserId`/`CategoryType`/`Id` gửi từ client; ViewModel chỉ bind `CategoryId`, `Year`, `Month` (hoặc `Month` kiểu `yyyy-MM`), `LimitAmount`.
- **Tái sử dụng parser VND:** tách logic parse số tiền Việt Nam (`45000` / `45.000`, `decimal > 0`, từ chối `0`/âm/chữ/trống) từ `TransactionViewModel` thành helper dùng chung (vd `VndAmountParser`) khi triển khai `US06` để tránh lặp regex giữa `US01`, `US02` và `US06`.
- **Kiểm tra danh mục:** gọi `ICategoryService.GetOwnedCategoryAsync(userId, categoryId, TransactionType.Expense)`; nếu `null` (danh mục người khác, không tồn tại hoặc loại `Income`), trả lỗi chung `"Danh mục chi không hợp lệ."` và không ghi DB.
- **Chuẩn hóa tháng:** kiểm tra `year` (`1..9999`) và `month` (`1..12`), tạo `monthStart = new DateOnly(year, month, 1)`.
- **Upsert an toàn:**
  - Nếu chưa có bản ghi `(userId, categoryId, monthStart)` → `INSERT` mới.
  - Nếu đã có → cập nhật `LimitAmount` (không tạo bản ghi trùng).
  - Xử lý race condition nếu đụng unique index (`DbUpdateException`) bằng lỗi validation/cập nhật lại sạch, không để HTTP 500.
- **CSRF & PRG:** POST có antiforgery (bật toàn cục), lưu thành công chuyển hướng `GET /Budgets?year={year}&month={month}` kèm thông báo thành công để F5 không ghi lặp.

---

## 4. Hợp đồng Service & UI dùng chung giữa `US06` (`#25`) và `US07` (`#26`)

### 4.1. Interface `IBudgetService` (`src/SmartPocket.Web/Services/BudgetService.cs`)

| Giai đoạn | Method / DTO | Trách nhiệm |
| --- | --- | --- |
| **`US06` (`#25`)** | `GetMonthlyBudgetsAsync(string userId, int year, int month, CancellationToken ct)` → `IReadOnlyList<BudgetItemDto>` | Trả danh sách hạn mức tháng của user (`Id`, `CategoryId`, `CategoryName`, `CategoryIcon`, `CategoryColor`, `MonthStart`, `LimitAmount`), `AsNoTracking()`, sắp xếp theo tên danh mục. |
| **`US06` (`#25`)** | `UpsertAsync(string userId, UpsertBudgetInput input, CancellationToken ct)` → `BudgetUpsertResult` | Validate owner + `Expense` + `LimitAmount > 0` + `MonthStart`, tạo mới hoặc cập nhật hạn mức không trùng. |
| **`US07` (`#26`)** | `GetMonthlyProgressAsync(string userId, int year, int month, CancellationToken ct)` → `IReadOnlyList<BudgetProgressItemDto>` | Mở rộng trên cùng service: lấy **toàn bộ danh mục chi (`Expense`) của `userId`** ghép với hạn mức và tổng chi tháng `[monthStart, monthEnd]`. Trả `CategoryId`, `CategoryName`, `CategoryIcon`, `CategoryColor`, `MonthStart`, `HasBudget`, `LimitAmount?`, `SpentAmount`, `RemainingAmount?`, `UtilizationPercent?`, `IsExceeded`. Danh mục chi **chưa có hạn mức** vẫn phải có mặt trong kết quả (`HasBudget = false`, `LimitAmount = null`, `RemainingAmount = null`, `UtilizationPercent = null`, `IsExceeded = false`, kèm `SpentAmount` thực tế) để `US07` không bỏ sót danh mục và hiển thị hướng dẫn đặt hạn mức. |

### 4.2. Quy tắc biên tháng & công thức tiến độ (áp dụng Retro Sprint 1)

- **Biên tháng (bài học PR #21):** luôn dùng **cận trên bao gồm ngày cuối tháng**:
  ```csharp
  var monthStart = new DateOnly(year, month, 1);
  var monthEnd = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
  // Lọc: t.OccurredOn >= monthStart && t.OccurredOn <= monthEnd
  ```
  An toàn tuyệt đối trên toàn miền `01/0001`–`12/9999`, kể cả năm nhuận.
- **Công thức `US07`:**
  - `SpentAmount`: tổng `Amount` các `Transaction` có `UserId == userId`, `Type == TransactionType.Expense`, `CategoryId == categoryId`, và `OccurredOn` trong `[monthStart, monthEnd]`. **Không cộng `Income` hay `SavingsDeposit`.**
  - Khi **`HasBudget == false`** (danh mục chi chưa có hạn mức tháng đó): **vẫn trả về trong danh sách** kèm `SpentAmount` thực tế; `LimitAmount = null`, `RemainingAmount = null`, `UtilizationPercent = null`, `IsExceeded = false` (không chia cho `0`, UI hiển thị số đã chi + hướng dẫn đặt hạn mức).
  - Khi **`HasBudget == true`** (`LimitAmount > 0`): `RemainingAmount = LimitAmount - SpentAmount` (có thể âm khi vượt hạn mức); `UtilizationPercent = SpentAmount / LimitAmount * 100`; `IsExceeded = SpentAmount > LimitAmount` (hiển thị `%` thực tế kể cả `>100%`, thanh tiến độ giới hạn trực quan tối đa `100%`).

### 4.3. Route & điều hướng

- Đã thống nhất đề xuất dùng `BudgetsController` (`[Authorize]`, `[ResponseCache(NoStore = true)]`) và **mở rộng trực tiếp `/Budgets`** (không tách trang `/Budgets/Progress`):
  - `GET /Budgets?year={YYYY}&month={M}`: chọn tháng, form upsert hạn mức (`US06`), danh sách hạn mức đã đặt; `US07` mở rộng trực tiếp trên trang này để hiển thị cột/thanh tiến độ, số đã chi cho cả danh mục chưa có hạn mức và hướng dẫn đặt hạn mức.
  - `POST /Budgets/Save`: upsert hạn mức theo `(UserId, CategoryId, MonthStart)` và PRG redirect về `GET /Budgets?year={YYYY}&month={M}`.
- Thêm liên kết `Ngân sách` trong `_Layout.cshtml` khi đã đăng nhập (từ `US06`).

---

## 5. Phân rã task (`T021–T027`), thứ tự thực hiện, capacity & rủi ro

Tất cả task đều **≤ 2 giờ**, đạt quy tắc DoR `≤ 4 giờ` cho US > 5 SP:

| Task | US | Owner | Ngày | Giờ | Nội dung chính |
| :---: | :---: | --- | :---: | ---: | --- |
| `T021` | `US06` (8 SP) | Đặng Quang Anh | Day 4 | 2.0h | Entity `Budget`, `BudgetConfiguration`, migration `AddBudgets`, cập nhật `erd.md`/`dictionary.md`. |
| `T022` | `US06` (8 SP) | Đặng Quang Anh | Day 4 | 2.0h | Tách `VndAmountParser`, tạo `IBudgetService`/`BudgetService` upsert + `BudgetsController` (CSRF, owner, `Expense`-only). |
| `T023` | `US06` (8 SP) | Đặng Quang Anh | Day 5 | 2.0h | Razor `/Budgets` (chọn tháng, chọn danh mục chi, nhập/sửa hạn mức, empty state, responsive `375px`). |
| `T024` | `US06` (8 SP) | Đặng Quang Anh | Day 5 | 1.5h | Test `TC-US06-01`, `TC-US06-02` (upsert không trùng, F5, `0`/âm, danh mục thu/người khác, CSRF, biên `12/9999`, migrate từ `AddTransactions`). |
| `T025` | `US07` (6 SP) | Phạm Anh Dũng | Day 5 | 2.0h | Mở rộng `GetMonthlyProgressAsync`: tính `Spent`, `Remaining`, `%`, không cộng `Income`, không chia `0`. |
| `T026` | `US07` (6 SP) | Phạm Anh Dũng | Day 6 | 2.0h | Razor progress bar (tối đa `100%`, text `%` thực tế), trạng thái vượt, hướng dẫn chưa đặt hạn mức, responsive `375px`. |
| `T027` | `US07` (6 SP) | Phạm Anh Dũng | Day 6 | 1.5h | Test `TC-US07-01`, `TC-US07-02` (`0/80/100/>100%`, refresh sau giao dịch, biên tháng, 2 user). |

**Tổng capacity:** Quang Anh `7.5h` (`US06`) + `1.5h` (`T028`) + `2.0h` (`T029` nếu mở khóa hosting) + `1.0h` (`T030`); Dũng `7.5h` (`US03`, song song từ `develop`) + `5.5h` (`US07`).

**Thứ tự tích hợp:**
1. `#23 (T028)` review/chốt trên PR → merge vào `develop` (song song Dũng có thể làm `#24 US03` ngay vì không đổi schema).
2. `#25 (US06)` triển khai trên `feature/US06-monthly-budget` → CI xanh + review chéo → merge vào `develop`.
3. `#26 (US07)` tách nhánh từ `develop` sau `#25` → CI xanh + review chéo → merge vào `develop`.
4. `#27 (S2-02 / T029)` khảo sát/thử hosting (chỉ triển khai môi trường demo nếu nhóm chốt hosting/chi phí/quyền; nếu chưa thì ghi blocker trung thực).
5. `#28 (S2-03 / T030)` hồi quy toàn bộ Sprint 1 + Sprint 2, UAT desktop/`375px`, Sprint 2 Review & Retro.

**Rủi ro chính & giảm thiểu:**
- *Trùng migration:* chỉ `US06` tạo migration `AddBudgets` trong Sprint 2 (`US03` và `US07` không tạo migration).
- *Lỗi tràn `DateOnly` hoặc sai biên tháng:* bắt buộc dùng `DateTime.DaysInMonth` và thêm test biên `31/12/9999` + tháng nhuận.
- *Chênh lệch quy ước URL/UI `US06`↔`US07`:* chốt ở mục 6 trước khi code `T023`/`T026`.
- *Blocker hosting (`#27`):* theo dõi riêng tại Issue `#27`, **không** chặn điều kiện bắt đầu `#25 (US06)` hay `#26 (US07)`; không tự tạo tài nguyên/mua dịch vụ khi nhóm chưa chốt hosting, chi phí và quyền triển khai.

---

## 6. Bảng quyết định & xác nhận PO / SM

| Mã | Quyết định | Lựa chọn đã thống nhất (đề xuất) | Người xác nhận | Trạng thái |
| --- | --- | --- | --- | --- |
| `D-S2-01` | Schema `Budget` & composite FK tái sử dụng `AK_Categories_Id_UserId_Type` (`CategoryType = 'Expense'`, unique `(UserId, CategoryId, MonthStart)`) | Giữ nguyên thiết kế hiện tại | SM `@dangquanganh-0909` (26/12/2026); chờ PO `@phamdungx1303-dev` | Chờ PO xác nhận / Approve PR #29 |
| `D-S2-02` | Lưu `LimitAmount` bằng `decimal` (EF Core 10 SQLite `TEXT`, CHECK `> 0`) và tách `VndAmountParser` dùng chung với `US01`/`US02` | Giữ nguyên thiết kế hiện tại | SM `@dangquanganh-0909` (26/12/2026); chờ PO `@phamdungx1303-dev` | Chờ PO xác nhận / Approve PR #29 |
| `D-S2-03` | Quy ước biên tháng inclusive (`monthStart` .. `DateTime.DaysInMonth`) | Giữ nguyên theo Retro S1 và `TransactionService` | SM `@dangquanganh-0909` (26/12/2026); chờ PO `@phamdungx1303-dev` | Chờ PO xác nhận / Approve PR #29 |
| `D-S2-04` | Route `US07` và dữ liệu danh mục chưa có hạn mức | Mở rộng trực tiếp `/Budgets`; `GetMonthlyProgressAsync` lấy toàn bộ danh mục chi của user (trả `HasBudget = false`, `LimitAmount = null`, kèm `SpentAmount` thực tế + hướng dẫn đặt hạn mức) | SM `@dangquanganh-0909` (26/12/2026); chờ PO `@phamdungx1303-dev` | Chờ PO xác nhận / Approve PR #29 |
| `D-S2-05` | Hosting cho `#27 (S2-02 / T029)`: môi trường, chi phí, quyền triển khai | Theo dõi riêng tại Issue `#27`; **tách khỏi điều kiện bắt đầu `US06`/`US07`** | Nhóm (PO/SM) | Chờ xác nhận hosting, chi phí và quyền triển khai tại `#27` |

*(Ghi chú: AI hỗ trợ tổng hợp đặc tả thiết kế, đối chiếu baseline `develop` tại `7fc0e2d` và phân rã task theo yêu cầu của `@dangquanganh-0909`.)*
