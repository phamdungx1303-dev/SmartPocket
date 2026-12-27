# Sprint 5 — Tích hợp, kiểm thử hồi quy và Sprint Review

[Issue #49](https://github.com/phamdungx1303-dev/SmartPocket/issues/49) · S5-01 / T057 · Đặng Quang Anh · TECH, 0 SP

## Bản tích hợp

Kiểm tra ngày 27/12/2026 trên [`develop` tại `b6e4c6c`](https://github.com/phamdungx1303-dev/SmartPocket/commit/b6e4c6cd189170785d8642bdf0d7a7b9b84c48ca) (GitHub Actions [52076253229](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52076253229) · success). Cả ba PR Sprint 5 đã được review chéo, Approve và merge vào `develop`. Cơ sở dữ liệu có 7 migration đến `20261227065010_AddSavingsDeposits`.

| Phạm vi | PR | Commit tích hợp | CI của PR |
| --- | --- | --- | --- |
| [US12](../specs/US12-savings-goal.md) · [#46](https://github.com/phamdungx1303-dev/SmartPocket/issues/46) (6 SP) | [#50](https://github.com/phamdungx1303-dev/SmartPocket/pull/50) | `bb247fd` | [52067794912](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52067794912) · success |
| [US13](../specs/US13-savings-deposit.md) · [#47](https://github.com/phamdungx1303-dev/SmartPocket/issues/47) (9 SP) | [#51](https://github.com/phamdungx1303-dev/SmartPocket/pull/51) | `8923b9c` | [52073785077](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52073785077) · success |
| [US14](../specs/US14-savings-progress.md) · [#48](https://github.com/phamdungx1303-dev/SmartPocket/issues/48) (3 SP) | [#52](https://github.com/phamdungx1303-dev/SmartPocket/pull/52) | `b6e4c6c` | [52075387218](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52075387218) · success |

Quyết định kỹ thuật **T050** (công thức số dư khả dụng, số dư đầu kỳ, phạm vi ngày và schema `SavingsDeposits`) đã được ghi rõ trên Issue #47 qua [`#issuecomment-8114000665`](https://github.com/phamdungx1303-dev/SmartPocket/issues/47#issuecomment-8114000665), review PO tại [`#pullrequestreview-6519833394`](https://github.com/phamdungx1303-dev/SmartPocket/pull/51#pullrequestreview-6519833394) và cập nhật chốt [`#issuecomment-8114699751`](https://github.com/phamdungx1303-dev/SmartPocket/issues/47#issuecomment-8114699751): `Available = Tổng Thu (OccurredOn <= today) - Tổng Chi (OccurredOn <= today) - Tổng Góp (SavingsDeposits)`, số dư đầu kỳ `0 ₫`, tính bằng `ExactDecimal`. Quyết định hosting [D-S2-05](../specs/S2-01-budget-kickoff.md) vẫn đang chờ nhóm chốt.

## Hồi quy và smoke

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx --configuration Release --no-restore
dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore --logger "trx;LogFileName=T057-regression.trx"
dotnet publish src/SmartPocket.Web/SmartPocket.Web.csproj -c Release --no-restore -o <thu-muc-tam>
```

Restore, build và publish thành công. Build Release đạt **0 cảnh báo, 0 lỗi**. **219/219 test đạt** trong 29 giây (`0 Failed`, `0 Skipped`).

| Phạm vi | Nhóm test | Đạt |
| --- | --- | ---: |
| Sprint 1–4 | Home (3), Data (7), Account (9), Categories (16), Expense (13), Income (13), History (9), Budgets (35), TransactionChanges (12), BudgetAlerts (25), ExpenseChart (9), MonthlyCashFlow (16) | 167/167 |
| US12 | SavingsGoalTests | 18/18 |
| US13 | SavingsDepositTests | 25/25 |
| US14 | SavingsGoalProgressTests | 9/9 |

Bản publish (`Production`) chạy trên SQLite tạm riêng ngoài repo với đủ 7 migration đến `AddSavingsDeposits`. `GET /health` trả HTTP `200` (`{"application":"SmartPocket","status":"ok"}`). Khách chưa đăng nhập truy cập `/SavingsGoals` bị chuyển hướng `302` về `/Account/Login?ReturnUrl=%2FSavingsGoals`. Các test tự động kiểm chứng SQLite cách ly, cách ly hai tài khoản, antiforgery (`400`), submit lặp (`RequestKey`), transaction nguyên tử `BEGIN IMMEDIATE`, từ chối vượt độ chính xác `decimal` và chống tràn `decimal.MaxValue + 1`.

## Đối chiếu AC và TC

| Tiêu chí | Kết quả |
| --- | --- |
| US12 AC01–03 · TC-US12-01/02 | Tạo mục tiêu hợp lệ (trim tên, target > 0, deadline >= hôm nay), từ chối rỗng/0/âm/sai định dạng/quá khứ, reload giữ nguyên, cô lập hai tài khoản, tổng góp ban đầu `0 ₫`. Đạt (`SavingsGoalTests` 18/18 + UAT). |
| US13 AC01–03 · TC-US13-01/02 | Góp `> 0` và `<= Available` (`OccurredOn <= today`, bỏ qua Thu/Chi ngày tương lai), ghi nguyên tử `BEGIN IMMEDIATE` không tạo `Expense` kép, F5 giữ nguyên, từ chối 0/âm/vượt số dư/vượt độ chính xác `decimal`/ID người khác/thiếu CSRF (`400`), chặn trùng `RequestKey` kể cả request đồng thời. Đạt (`SavingsDepositTests` 25/25 + UAT). |
| US14 AC01–03 · TC-US14-01 | Tính `Remaining`, `%` và trạng thái hoàn thành từ `ExactTotalContributed` bằng `BigInteger` (không chia cho 0, so sánh `>= target` trước khi làm tròn), hiển thị `0/50/100/120%` với thanh `<progress>` tối đa `100`, giữ nguyên dấu `< 100%`/`> 100%`, cập nhật tức thì sau góp và cô lập theo `UserId`. Đạt (`SavingsGoalProgressTests` 9/9 + UAT). |

## Demo tích hợp trên Chrome 375px và 1280px

Dùng tài khoản giả `s5_u1` trên bản publish `Production` (`http://127.0.0.1:5184`):
- Tạo danh mục `Lương` (Thu), `Ăn uống` (Chi). Ghi thu hôm nay `1.500.000 ₫`, chi hôm nay `300.000 ₫`, và thu tương lai `500.000 ₫` ngày `31/12/2027`.
- Trang `/SavingsGoals` hiển thị **Số dư khả dụng: `1.200.000 ₫`** (bỏ qua đúng khoản thu tương lai `500.000 ₫`).
- Tạo hai mục tiêu: `Laptop` (`1.000.000 ₫`, `31/12/2027`) và `Xe đạp` (`2.000.000 ₫`, `31/12/2027`).

| Bước góp vào `Laptop` | Đã góp | Còn thiếu | Tiến độ (%) | Giá trị thanh | Trạng thái | Số dư khả dụng | `Xe đạp` |
| --- | ---: | ---: | ---: | ---: | --- | ---: | --- |
| Ban đầu | `0 ₫` | `1.000.000 ₫` | `0%` | `0` | Đang tích lũy | `1.200.000 ₫` | `0%` |
| Góp `500.000 ₫` | `500.000 ₫` | `500.000 ₫` | `50%` | `50` | Đang tích lũy | `700.000 ₫` | `0%` |
| Góp `500.000 ₫` | `1.000.000 ₫` | `0 ₫` | `100%` | `100` | Đã hoàn thành | `200.000 ₫` | `0%` |
| Góp `200.000 ₫` + F5 | `1.200.000 ₫` | `0 ₫` | `120%` | `100` | Đã hoàn thành | `0 ₫` | `0%` |

- **Kiểm tra âm trên UI:** Thử góp `100.000` khi số dư `0 ₫` báo lỗi inline `Số dư khả dụng không đủ. Hiện còn 0 ₫.`; thử góp `1.000.000,000000000000000000000001` báo lỗi inline `Số tiền góp vượt quá độ chính xác hỗ trợ (tối đa 28 chữ số có nghĩa hoặc 28 chữ số thập phân).`; cả hai đều giữ nguyên `120%` và `0 ₫`.
- **Không ghi kép thành Chi:** `/Transactions/History` chỉ có đúng 3 giao dịch gốc (`+1.500.000 ₫`, `−300.000 ₫`, `+500.000 ₫` tương lai).
- **Cách ly hai tài khoản:** Đăng xuất `s5_u1`, đăng ký `s5_u2`, mở `/SavingsGoals` thấy `Số dư khả dụng: 0 ₫` và danh sách rỗng (`Laptop`, `Xe đạp` bị ẩn hoàn toàn).
- **Responsive & Audit:** Desktop `1280×800` và mobile `375×812` hiển thị rõ ràng, thẻ xếp 1 cột, nút `Góp tiền` full-width; `0` lỗi/cảnh báo console, `0` HTTP `500`, toàn bộ stylesheet nạp đầy đủ. TRX local lưu tại `tests/SmartPocket.Tests/TestResults/T057-regression.trx` (gitignored).

## Đánh giá sẵn sàng MVP R1.0 (13 US / 90 SP dự kiến)

- **Về mặt kỹ thuật trên `develop` (`b6e4c6c`):** Đã tích hợp đủ 13/13 US của R1.0 (`US01–US10`, `US12–US14`), 7 migration sạch, **219/219 test pass**, CI xanh trên `develop`.
- **Điều kiện cần hoàn tất trước khi tạo PR `develop → main` hoặc tag `v1.0.0`:**
  1. PO nghiệm thu chính thức và ghi nhận Accepted SP cho **US12 (`#46`, 6 SP)**, **US13 (`#47`, 9 SP)**, **US14 (`#48`, 3 SP)**; đồng thời đối chiếu lại Issue `#46` (đang Closed nhưng còn nhãn `status: in review`), `#47`/`#48` (Open, `status: in review`) và các hồ sơ nghiệm thu Sprint 4 (`#40`, `#41`).
  2. Peer review và merge PR **S5-01 (`#49`)** vào `develop`.
  3. Nhóm và PO thống nhất cho phép tạo PR `develop → main` và release tag `v1.0.0` (chưa tạo PR `main` hay tag nào trong task này).

## Sprint Review, Retro và cập nhật kế hoạch

- **Ghi chú UI nhỏ (không chặn R1.0):** Thanh điều hướng trên cùng hiện truy cập `/SavingsGoals` thông qua trang **Tài khoản → Mục tiêu tiết kiệm**; nếu nhóm muốn, có thể cân nhắc bổ sung liên kết trực tiếp ở Sprint 6.
- **Retro đề xuất (chờ Dũng và Quang Anh xác nhận):**
  - *Keep:* Kiểm tra tương tác thật trên bản publish và test các ca biên độ chính xác/đồng thời ngay trong PR.
  - *Problem:* Giao dịch ngày tương lai và giới hạn `decimal.TryParse` chỉ lộ khi kiểm thử biên trong review PR #51; một số Issue đã đóng vẫn còn nhãn `status: in review`.
  - *Try:* Chuẩn hóa checklist kiểm tra `OccurredOn`/biên `ExactDecimal` và đối soát nhãn Issue trước khi chuyển sang Sprint mới.
- **Cập nhật workbook kế hoạch:** Hiện chưa có `SmartPocket_Project_Plan_Complete.xlsx` trong repository. Sau Sprint Review và PO acceptance, cần cập nhật `Task Board` (giờ thực tế, ngày hoàn tất T057), `Product Backlog` (Accepted US/SP), `Sprint Tracking`, `Release Plan & Burndown`, `Evidence` và `RAID Retro`.

*Lưu ý minh bạch theo Team Agreement: AI hỗ trợ chạy kiểm thử, tổng hợp minh chứng và soạn báo cáo. Nghiệm thu, Retro và quyết định phát hành R1.0 do PO/nhóm xác nhận.*
