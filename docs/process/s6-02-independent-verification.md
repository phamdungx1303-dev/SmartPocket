# S6-02 — Kiểm thử độc lập, bảo mật và chuẩn bị R1.1

[Issue #56](https://github.com/phamdungx1303-dev/SmartPocket/issues/56) · S6-02 / T064, T065 · Đặng Quang Anh · TECH, 0 SP

## Bản kiểm chứng

Kiểm chứng độc lập ngày 27/12/2026 trên [`develop` tại `8ac5490`](https://github.com/phamdungx1303-dev/SmartPocket/commit/8ac549060bd0348e6206c7feab16b50a9ade1ee4) (GitHub Actions [52084115914](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52084115914) · **success** 3/3 check; `CD` skipped), sau khi tích hợp [PR #57](https://github.com/phamdungx1303-dev/SmartPocket/pull/57) (`df8fe11`, US11) và [PR #58](https://github.com/phamdungx1303-dev/SmartPocket/pull/58) (`8ac5490`, S6-01).

## T064 — Kiểm thử hồi quy độc lập, bảo mật và đối chiếu restore

### 1. Hồi quy và độ phủ mã nguồn

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx --configuration Release --no-restore
dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore --logger "trx;LogFileName=T064-independent-regression.trx" --collect:"XPlat Code Coverage"
```

- **Build Release:** `0 Warning(s)`, `0 Error(s)`.
- **Test tự động:** **238/238 pass**, `0 Failed`, `0 Skipped` trong 31 giây (TRX local `tests/SmartPocket.Tests/TestResults/T064-independent-regression.trx`, gitignored).
- **Coverage core logic (đo độc lập từ Cobertura):** `770/899` dòng (**85,65%**, vượt mục tiêu `>= 70%`) trên `SmartPocket.Web.Services.*`, `ExactDecimal` và `VndAmountParser` (56 lớp/kiểu compiler-generated).

### 2. Ma trận kiểm tra bảo mật và phân quyền (bản publish `Production`)

| Hạng mục kiểm tra | Phạm vi | Kết quả thực tế |
| --- | --- | --- |
| Liveness | `GET /health` | HTTP `200` (`{"application":"SmartPocket","status":"ok"}`). |
| Chặn chưa đăng nhập | `/Categories`, `/Transactions/History`, `/Transactions/CreateExpense`, `/Transactions/CreateIncome`, `/Transactions/ExportCsv`, `/Budgets`, `/Dashboard/Expenses`, `/CashFlow`, `/SavingsGoals`, `/Account/Profile` | **10/10** trả HTTP `302` chuyển hướng về `/Account/Login`. |
| Bảo vệ CSRF | `POST` thiếu `__RequestVerificationToken` vào `/Categories/Create`, `/Transactions/CreateExpense`, `/Budgets/Save`, `/SavingsGoals/Create`, `/SavingsGoals/Deposit` | **5/5** trả HTTP `400 BadRequest`. |
| Cách ly IDOR hai tài khoản | Tài khoản B truy cập dữ liệu của tài khoản A (`/Transactions/Edit/1`, `/Transactions/Delete/1`, `/Transactions/Expense/2`, `/Transactions/Income/1`) | **4/4** trả HTTP `404 NotFound`. |
| Góp tiền chéo owner | Tài khoản B `POST /SavingsGoals/Deposit` với `SavingsGoalId` của A | Từ chối: `Không tìm thấy mục tiêu tiết kiệm hợp lệ.`, không ghi DB. |
| Xuất CSV bảo mật | Tài khoản A tải CSV tháng hiện tại; Tài khoản B tải kèm `&userId=<userA>` | Cả hai trả `200`, `text/csv; charset=utf-8`, `Cache-Control: no-store,no-cache`, **UTF-8 BOM** (`EF BB BF`); CSV của A có đủ 3 giao dịch (`183` bytes), CSV của B chỉ có header (`55` bytes, `0` rò rỉ dữ liệu A). |
| Rò rỉ dữ liệu / secrets | Kiểm tra HTML `/SavingsGoals`, `/Budgets`, `/CashFlow` của B | Không chứa dữ liệu nghiệp vụ của A; không xuất hiện `PasswordHash`. |

### 3. Đối chiếu độc lập Backup / Restore SQLite (`VACUUM INTO`)

Thực hiện theo hành động đề xuất Retro tại `SCR-12` của [báo cáo Sprint 6](sprint-6-review.md): dừng server sau khi seed dữ liệu giả, chạy `VACUUM INTO` từ `source.db` → `backup.db`, phục hồi sang `restored.db` và đối chiếu bằng SQLite read-only.

| Kiểm tra | `source.db` | `backup.db` | `restored.db` |
| --- | ---: | ---: | ---: |
| `PRAGMA integrity_check` | `ok` | `ok` | `ok` |
| `PRAGMA foreign_key_check` | `[]` (0 lỗi) | `[]` (0 lỗi) | `[]` (0 lỗi) |
| `__EFMigrationsHistory` | 7 | 7 | 7 |
| `AspNetUsers` (1 demo + 2 test bảo mật) | 3 | 3 | 3 |
| `Categories` | 3 | 3 | 3 |
| `Transactions` | 3 | 3 | 3 |
| `Budgets` | 1 | 1 | 1 |
| `SavingsGoals` | 1 | 1 | 1 |
| `SavingsDeposits` | 1 | 1 | 1 |

**Xác minh trên trình duyệt Chrome với `restored.db` (`Production`, `1280×800` và `375×812`):**
- `/Transactions/History`: đủ 3 giao dịch đã phục hồi (`Salary` `+1.500.000 ₫`, `Food` `−80.000 ₫`, `Rent` `−200.000 ₫`).
- `/Budgets`: `Food` chi `80.000 ₫ / 100.000 ₫` (`80%`), hiện đúng cảnh báo gần đạt hạn mức.
- `/Dashboard/Expenses`: tổng chi `280.000 ₫` (`Rent` `71,43%`, `Food` `28,57%`).
- `/CashFlow`: tháng 12/2026 thu `1.500.000 ₫`, chi `280.000 ₫`, chênh lệch `+1.220.000 ₫`.
- `/SavingsGoals`: `Số dư khả dụng` `720.000 ₫`, `Laptop` đạt `50%` (`500.000 ₫` / `1.000.000 ₫`, còn thiếu `500.000 ₫`).
- Mobile `375×812` (emulated): bố cục 1 cột sạch, không tràn ngang. **Console:** `0` lỗi/cảnh báo; **Network:** `0` HTTP `4xx`/`5xx`, toàn bộ CSS/JS nạp `200`/`304`.

### 4. Nhật ký lỗi và mục còn mở

- **Lỗi Critical / High:** `0` lỗi chưa xử lý.
- **Mục còn mở (chờ nhóm / PO):**
  1. Quyết định hosting **[D-S2-05](../specs/S2-01-budget-kickoff.md)** chưa được duyệt — ghi nhận **blocker môi trường** cho bước triển khai production.
  2. Đo thao tác thủ công cho `TC-US01-01` (mục tiêu `<= 15s` của người dùng thật; số đo Chrome tự động đã có trong báo cáo Sprint 6).
  3. PO nghiệm thu chính thức và ghi nhận Accepted SP trong workbook ngoài repo; đối soát trạng thái nhãn các Issue (`#54`, `#55`, `#56` và các Issue đã đóng trước đó).

## T065 — Kiểm tra Publish Artifact & Chuẩn bị R1.1

- **Publish:** `dotnet publish src/SmartPocket.Web/SmartPocket.Web.csproj -c Release --no-restore -o <thu-muc-tam>`
- **Audit gói đóng gói (kiểm thử local, đã xóa sau khi đối chiếu):**
  - Tổng số file publish: **`82` file**.
  - File cấm (`.db`, `.sqlite`, `.sqlite3`, `.env`, `.pfx`, `.pem`): **`0` file**.
  - Dung lượng zip kiểm chứng: **`19.729.275` bytes** (`~18,82 MB`).
  - SHA-256 gói kiểm chứng: `7188D3F8F10140AFCB4157F883C1A83EF468226AD5BFDE382FC34CA44AE838D9`.
- **Dự thảo Release Notes:** [R1.1-release-notes.md](R1.1-release-notes.md).
- **Chưa thực hiện trong task này (đúng quy định):** Chưa deploy production, chưa mở PR `develop → main` và chưa tạo release tag `v1.1.0` do chờ PO nghiệm thu, review chéo PR `#59` (Issue `#56`) và quyết định `D-S2-05`.

*Lưu ý minh bạch theo Team Agreement: có sử dụng AI hỗ trợ chạy kiểm thử, kiểm chứng bảo mật, đối chiếu restore SQLite và soạn báo cáo. Quyết định nghiệm thu, tạo PR `develop → main` và phát hành R1.1 thuộc PO và nhóm.*
