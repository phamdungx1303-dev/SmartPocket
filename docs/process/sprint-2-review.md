# Sprint 2 — Kết quả kiểm thử và nội dung Review

[Issue #28](https://github.com/phamdungx1303-dev/SmartPocket/issues/28) · S2-03 / T030 · Đặng Quang Anh · Phối hợp / Review Phạm Anh Dũng (PO)

## Bản tích hợp

Kiểm tra ngày 26/12/2026 trên [`develop` tại `e4390c3`](https://github.com/phamdungx1303-dev/SmartPocket/commit/e4390c3). Cả 4 PR của Sprint 2 đều đã qua peer review/Approve và merge vào `develop`:

| Phạm vi | PR | Merge SHA | GitHub Actions (PR) |
| --- | --- | --- | --- |
| S2-01 · Pair kickoff ngân sách (T028) | [#29](https://github.com/phamdungx1303-dev/SmartPocket/pull/29) | `fbfb4a6` | [Run 51888105433](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51888105433) |
| US03 · Lịch sử có bộ lọc (6 SP) | [#30](https://github.com/phamdungx1303-dev/SmartPocket/pull/30) | `b860ca8` | [Run 51913961740](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51913961740) |
| US06 · Hạn mức chi tháng (8 SP) | [#31](https://github.com/phamdungx1303-dev/SmartPocket/pull/31) | `628c112` | [Run 51949776303](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51949776303) |
| US07 · Tiến độ ngân sách (6 SP) | [#32](https://github.com/phamdungx1303-dev/SmartPocket/pull/32) | `e4390c3` | [Run 51951528388](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51951528388) |

Push CI trên `develop` sau khi merge PR #32: [Run 51952768468](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51952768468) (`completed`, **`success`**).

Schema hiện có 5 migration nối tiếp trên SQLite: `InitialCreate`, `AddIdentity`, `AddCategories`, `AddTransactions`, và `AddBudgets` (`20261226120649_AddBudgets`). US03 và US07 không tạo thêm migration.

## Hồi quy Sprint 1 + Sprint 2

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx --configuration Release --no-restore
dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore --logger "trx;LogFileName=T030-regression.trx"
```

- **Build Release:** `0 Warning(s)`, `0 Error(s)`.
- **Test tự động:** **105/105 đạt** (`0 failed`, `0 skipped`, `15 s`), file log local `tests/SmartPocket.Tests/TestResults/T030-regression.trx` (không commit):

| Test class | Số test đạt |
| --- | ---: |
| `HomeControllerTests` | 3 |
| `ApplicationDbContextTests` | 7 |
| `AccountTests` | 9 |
| `CategoriesTests` | 16 |
| `ExpenseTests` | 13 |
| `IncomeTests` | 13 |
| `HistoryTests` | 9 |
| `BudgetsTests` (US06 + US07) | 35 |
| **Tổng cộng** | **105** |

- **Publish Release & HTTP smoke (SQLite trỏ ngoài thư mục publish):**
  - `dotnet publish src/SmartPocket.Web/SmartPocket.Web.csproj --configuration Release --no-build --output <tempPublish>` → thành công.
  - Lần chạy 1 (`ASPNETCORE_ENVIRONMENT=Production`, `http://127.0.0.1:5192`):
    - `GET /health` → `200`
    - `GET /` → `200`
    - `GET /Transactions/History` (chưa đăng nhập) → `302` tới `/Account/Login?ReturnUrl=%2FTransactions%2FHistory`
    - `GET /Budgets` (chưa đăng nhập) → `302` tới `/Account/Login?ReturnUrl=%2FBudgets`
  - Dừng và khởi động lại lần 2 cùng cấu hình đường dẫn DB ngoài thư mục publish: `GET /health` → `200`.
  - *Ghi nhận vận hành thực tế:* File SQLite chưa được tạo ngay sau các request `/health`, `/`, và redirect `302` (`DB_EXISTS=False`, `0 byte`) vì ứng dụng không tự chạy `Database.MigrateAsync()` khi startup và các route này chưa truy vấn DB; cần áp dụng migration chủ động khi triển khai hosting demo (`#27`). Lưu ý `/health` hiện là liveness check, chưa kiểm tra DB readiness.

## Đối chiếu AC & Test Cases (Sprint 2)

| Tiêu chí | Case | Kết quả kiểm thử kỹ thuật |
| --- | --- | --- |
| [US03](../specs/US03-history.md) AC01–02 | TC-US03-01 | Đạt tự động (`HistoryTests`, 9 test cases). Lọc đúng biên ngày bao gồm, kết hợp danh mục, sắp xếp `OccurredOn DESC, Id DESC`, cô lập 2 tài khoản. PR #30 đã ghi nhận kiểm tra Chrome ở `375px` và `1280px`. |
| US03 AC03 | TC-US03-02 | Đạt tự động. Bắt lỗi ngày đảo ngược, query sai định dạng và danh mục ngoài quyền mà không fallback về danh sách chưa lọc; tháng rỗng hiện empty state; mã hóa HTML chống XSS. |
| [US06](../specs/US06-budget-limit.md) AC01–02 | TC-US06-01 | Đạt tự động (`BudgetsTests`). Lưu `1.000.000 VND` rồi sửa `1.200.000 VND` giữ đúng 1 bản ghi, F5 vẫn hiển thị đúng; tổng vượt `decimal.MaxValue` được cộng chính xác bằng `BigInteger` (`FormatExactSum`) sau bản sửa `496e4bf`. |
| US06 AC03 | TC-US06-02 | Đạt tự động. Từ chối `0`/âm/trống/sai định dạng, thiếu trường POST, danh mục thu/người khác, thiếu CSRF; nâng cấp migration `AddBudgets` từ `AddTransactions` và kiểm tra CHECK/FK/unique trên SQLite thật. |
| [US07](../specs/US07-budget-progress.md) AC01–02 | TC-US07-01 | Đạt tự động (`BudgetsTests`). Chi `800.000` / hạn mức `1.000.000` → còn `200.000`, `80%`; bỏ qua `Income`, tháng khác và user khác; cập nhật ngay sau khi ghi thêm chi tiêu. PR #32 đã ghi nhận kiểm tra Chrome `375px` và `1280px`. |
| US07 AC03 | TC-US07-02 | Đạt tự động. Danh mục chưa đặt hạn mức vẫn hiện số đã chi + nút **Đặt hạn mức** (không chia 0); chi `1.200.000 / 1.000.000` → `120%`, thanh tối đa `100%`, không tràn tỷ lệ vượt miền `decimal`. Biên `29/02/2028` và `31/12/9999` đạt. |

*Lưu ý minh bạch:* Demo trực tiếp tích hợp trước mặt PO cho buổi Sprint 2 Review **chưa thực hiện** trong lần kiểm tra này; các minh chứng trình duyệt `375px`/`1280px` nêu trên tham chiếu từ kết quả đã ghi nhận tại PR #30 và PR #32.

## Trạng thái `S2-02 / T029` (#27 — Hosting)

- **Trạng thái:** Chưa hoàn tất / chờ quyết định **`D-S2-05`**.
- Nhóm chưa chốt nhà cung cấp hosting, chi phí và quyền triển khai demo cloud, nên không tự tạo tài nguyên hay deploy.
- Đã kiểm chứng local bản Release publish chạy bình thường với đường dẫn `ConnectionStrings__DefaultConnection` trỏ ngoài thư mục publish; cần chạy migration chủ động khi triển khai môi trường demo (và cân nhắc bổ sung bước backup/restore + kiểm tra DB readiness nếu nhóm chốt hosting).

## Sprint 2 Review và Retro

- **Nghiệm thu PO (đang chờ):**
  - [ ] US03 — Lịch sử có bộ lọc (6 SP)
  - [ ] US06 — Hạn mức chi tháng (8 SP)
  - [ ] US07 — Tiến độ ngân sách (6 SP)
  - Chưa ghi `Accepted SP` hoặc ngày nghiệm thu (Planned: 20 SP; Accepted: chưa xác nhận).
- **Cập nhật workbook ngoài repository sau Review:** điền giờ thực tế, ngày hoàn thành và link PR/Actions/TRX vào `Task Board`, `Product Backlog`, `Sprint Tracking`, `Evidence`, và `Release Plan & Burndown` (chưa cập nhật trong repo vì workbook không lưu tại đây).
- **Đề xuất Retro (Keep / Problem / Try) cho Sprint 3 (`US04`, `US08`):**
  - **Keep:** Pair kickoff (`S2-01`) trước khi đụng schema/UI chung giúp `US06` và `US07` tích hợp sạch, không xung đột migration; review chéo phát hiện lỗi biên thực tế (tràn tổng `decimal` trên PR #31).
  - **Problem:** Lỗi tràn `decimal` khi tổng/tỷ lệ vượt miền chỉ lộ ở giai đoạn review/test biên cực đại; quyết định hosting `D-S2-05` (`#27`) vẫn đang mở.
  - **Try:** Bổ sung checklist kiểm tra tràn số & tính lại khi sửa/xóa giao dịch (ảnh hưởng tới `Budget` và cảnh báo `80%/100%`) trước khi mở PR ở Sprint 3 (`US04`, `US08`); chốt `D-S2-05` trước giai đoạn chuẩn bị release.

*(Lưu ý minh bạch theo Team Agreement: AI hỗ trợ chạy build/test/smoke trên `e4390c3`, tổng hợp số liệu từ GitHub Actions/TRX và soạn tài liệu; việc review, demo trực tiếp, quyết định hosting và nghiệm thu PO do thành viên nhóm thực hiện.)*
