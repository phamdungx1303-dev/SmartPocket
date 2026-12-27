# US13 — Góp tiền vào mục tiêu

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế và kết quả kiểm thử local; nghiệm thu chính thức chờ peer review và PO xác nhận.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 5 | 9 | Must | Đặng Quang Anh | US12, US01, US02 | R1.0 |

Issue [#47](https://github.com/phamdungx1303-dev/SmartPocket/issues/47) · T050–T053

## User Story
Là sinh viên, tôi muốn phân bổ tiền khả dụng vào mục tiêu tiết kiệm.

## Acceptance Criteria
- [ ] AC01. Góp số tiền >0 vào mục tiêu của mình và không vượt số dư khả dụng.
- [ ] AC02. Ghi deposit và cập nhật tổng góp nguyên tử; dữ liệu còn sau F5.
- [ ] AC03. Từ chối số không/âm, ID người khác, số dư thiếu; tránh ghi kép.

## Thiết kế kỹ thuật (đã thống nhất T050)
PO (`@phamdungx1303-dev`) đã xác nhận đề xuất **T050** và bổ sung quy tắc giao dịch tương lai trong review PR #51 (`#pullrequestreview-6519833394`, nối tiếp comment [#issuecomment-8114000665](https://github.com/phamdungx1303-dev/SmartPocket/issues/47#issuecomment-8114000665)):

- **Công thức số dư khả dụng:** `Available = Tổng Thu (Income, OccurredOn <= today) - Tổng Chi (Expense, OccurredOn <= today) - Tổng Góp (SavingsDeposits)` tính theo đúng `UserId` lấy từ server, `today` theo lịch máy chủ, số dư đầu kỳ mặc định `0 ₫`. Cả khoản **Thu tương lai** và **Chi tương lai** (`OccurredOn > today`) đều chưa tính vào số dư khả dụng cho tới ngày phát sinh. Tính toán hoàn toàn bằng `ExactDecimal` (`BigInteger` + `Scale`) để tránh tràn `decimal` trên SQLite.
- **Kiểm tra chính xác số tiền nhập (không làm tròn lặng lẽ):** `VndAmountParser.ParsePositive` kiểm tra khả năng biểu diễn chính xác qua `ExactDecimal.TryToDecimal` trước khi lưu; từ chối đầu vào vượt độ chính xác (ví dụ `1.000.000,000000000000000000000001`) kèm lỗi inline gần trường số tiền, giữ nguyên số dư và số bản ghi.
- **Không ghi kép:** Tiền góp chỉ lưu trong `SavingsDeposits`, không tạo bản ghi `Transaction (Expense)`.
- **Edge cases:** Cho phép góp tiếp kể cả khi mục tiêu đã đạt hoặc vượt `TargetAmount` (khớp US14) miễn `Amount > 0` và `Amount <= Available`. Nếu tổng Chi + Góp vượt Thu, hiển thị `Available` thực tế (có thể âm) và từ chối khoản góp mới.
- **Schema & Migration `20261227065010_AddSavingsDeposits`:**
  - Bảng `SavingsDeposits`: `Id` (PK autoincrement), `UserId` (`TEXT` max 450, FK `AspNetUsers.Id` `Restrict`), `SavingsGoalId` (`INTEGER`, composite FK `(SavingsGoalId, UserId)` → `SavingsGoals(Id, UserId)` `Restrict` tái sử dụng `AK_SavingsGoals_Id_UserId` của US12), `Amount` (`TEXT` decimal, CHECK `CAST(Amount AS NUMERIC) > 0`), `CreatedAt` (`TEXT` UTC do server gán), `RequestKey` (`TEXT` max 64, CHECK `length(trim(RequestKey)) > 0`).
  - Unique index `IX_SavingsDeposits_UserId_RequestKey` trên `(UserId, RequestKey)` chống ghi lặp; index `IX_SavingsDeposits_UserId_SavingsGoalId` trên `(UserId, SavingsGoalId)` phục vụ tổng góp cho US13 và US14.
- **Tính nguyên tử:** `SavingsGoalService.DepositAsync` mở SQLite transaction `BEGIN IMMEDIATE` (`IsolationLevel.Serializable, deferred: false`) để kiểm tra trùng `RequestKey`, kiểm tra chủ sở hữu mục tiêu, tính `Available`, kiểm tra `Amount <= Available` và chèn `SavingsDeposit` nguyên tử, tránh race condition.
- **Contract & UI:** Mở rộng `/SavingsGoals` hiển thị `Số dư khả dụng` ở đầu trang, `TotalContributed` theo `ExactDecimal` từ `SavingsDeposits`, và form góp tiền `POST /SavingsGoals/Deposit` (có CSRF token + `RequestKey`, PRG redirect về `/SavingsGoals`). Giữ nguyên contract danh sách mục tiêu sẵn sàng cho US14 (`#48`).

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). Xem [kiến trúc](../architecture/system.md).

## UI
Banner **Số dư khả dụng**, thông báo thành công/nhắc trùng/lỗi chung và form góp tiền gọn trên từng mục tiêu; responsive desktop (`1280×800`) và mobile (`375×812`). Áp dụng [Design System](../ux/design-system.md).

## Case kiểm thử local
### TC-US13-01 — Integration (AC01–02)
- Given: u1 có số dư khả dụng 1.000.000 ₫, goal Laptop 5.000.000 ₫.
- When: Góp 400.000 ₫ và reload (F5).
- Then: 1 `SavingsDeposit` 400.000 ₫, tổng góp 400.000 ₫, số dư khả dụng còn 600.000 ₫; bảng `Transactions` không phát sinh bản ghi Chi.
- Kết quả: Đạt (`SavingsDepositTests.Deposit_UpdatesGoalContributionAndAvailableBalanceAfterReload_WithoutCreatingExpense` và UAT Chrome).

### TC-US13-02 — Negative/Sec (AC03)
- Given: Góp `""`, `0`, `-1`, `abc`, `1.100.000` (vượt số dư 1.000.000 ₫), `1.000.000,000000000000000000000001` (vượt độ chính xác `decimal`), `1.000.000,0000000000000000000001` (vượt số dư cực nhỏ), giao dịch Thu/Chi ngày tương lai (`OccurredOn > today`), goal u2 (kèm tamper payload), thiếu CSRF token, submit lặp cùng `RequestKey` (cùng và khác số tiền).
- When: Thử từng request.
- Then: Không ghi sai hoặc làm tròn lặng lẽ; giao dịch tương lai không làm thay đổi số dư khả dụng; thiếu CSRF trả `400`; request lặp không nhân đôi bản ghi; user khác vẫn dùng độc lập cùng chuỗi `RequestKey`.
- Kết quả: Đạt (`SavingsDepositTests`).

### Hồi quy và minh chứng
- Build Release: `0 Warning(s)`, `0 Error(s)`.
- Test tự động: **210/210 pass**, `0 Failed`, `0 Skipped` (gồm 185 test cũ + 25 test mới trong `SavingsDepositTests`: `TC-US13-01`, `TC-US13-02`, lọc Thu/Chi tương lai `OccurredOn <= today`, từ chối đầu vào vượt độ chính xác `decimal` không làm tròn, từ chối vượt số dư cực nhỏ `1.000.000,0000000000000000000001`, chấp nhận số 0 thừa sau dấu phẩy, khách chưa đăng nhập `302`, thiếu CSRF `400`, tamper payload, 2 request đồng thời `600.000 ₫` trên số dư `1.000.000 ₫` tuần tự hóa qua `BEGIN IMMEDIATE` → 1 thành công + 1 từ chối, 2 request đồng thời cùng `RequestKey` → 1 thành công + 1 báo trùng, góp vượt mục tiêu + tiền lẻ VND, số dư âm, chống tràn `decimal.MaxValue + 1`, ràng buộc CHECK/FK/unique SQLite, và nâng cấp migration từ `AddSavingsGoals` → `AddSavingsDeposits` không còn pending model changes). TRX local: `tests/SmartPocket.Tests/TestResults/US13-local.trx` (gitignored).
- UAT Chrome trên bản publish (`Production`, SQLite tạm riêng, `http://127.0.0.1:5183`):
  - `/health` trả `200`; khách truy cập `/SavingsGoals` bị chuyển `302` về `/Account/Login`.
  - Desktop `1280×800`: đăng ký `uat_us13`, tạo danh mục `Lương`, ghi thu `1.000.000 ₫`, mở `/SavingsGoals` (hiển thị `1.000.000 ₫`), tạo mục tiêu `Laptop` (`5.000.000 ₫`, `31/12/2027`), góp `400.000 ₫` (`Đã góp: 400.000 ₫`, `Số dư khả dụng: 600.000 ₫`), F5 giữ nguyên không ghi lặp, thử góp `700.000 ₫` hiện lỗi `Số dư khả dụng không đủ. Hiện còn 600.000 ₫.` và số dư giữ nguyên.
  - Mobile `375×812`: thẻ và form góp tiền xếp 1 cột, nút `Góp tiền` full-width, viền/khoảng cách rõ ràng.
  - Console: `0` lỗi/cảnh báo; Network: không có HTTP `500`, toàn bộ stylesheet nạp bình thường.
- Migration & Rollback: `20261227065010_AddSavingsDeposits` chỉ thêm bảng `SavingsDeposits` và index liên quan, không sửa bảng cũ. Trước khi nâng cấp DB thực tế cần sao lưu. Rollback về `AddSavingsGoals` sẽ xóa bảng và dữ liệu `SavingsDeposits`; nếu đã có dữ liệu thật thì khôi phục từ bản sao lưu đã kiểm chứng.

## Ngoài phạm vi
Không ghi deposit thành Expense; không triển khai tính % tiến độ/trạng thái hoàn thành (thuộc US14 `#48`).

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có review và PO acceptance thì không đánh Done.
