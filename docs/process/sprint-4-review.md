# Sprint 4 — Kiểm thử tích hợp dashboard và Sprint Review

[Issue #42](https://github.com/phamdungx1303-dev/SmartPocket/issues/42) · S4-01 / T046 · Phạm Anh Dũng · TECH, 0 SP

## Bản tích hợp

Kiểm tra ngày 27/12/2026 trên [`develop` tại `8bc2dc5`](https://github.com/phamdungx1303-dev/SmartPocket/commit/8bc2dc55d9afb2cca01b12ccc203d5b856648d17). Cả hai PR đã được review chéo, Approve và merge vào `develop`. Hai trang dùng chung Chart.js 4.5.1 cục bộ và giữ nguyên 5 migration từ Sprint 2.

| Phạm vi | PR | Commit tích hợp | CI của PR |
| --- | --- | --- | --- |
| [US09](../specs/US09-expense-pie.md) · [#40](https://github.com/phamdungx1303-dev/SmartPocket/issues/40) | [#43](https://github.com/phamdungx1303-dev/SmartPocket/pull/43) | `1971edd` | [52052612165](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52052612165) · success |
| [US10](../specs/US10-monthly-bar.md) · [#41](https://github.com/phamdungx1303-dev/SmartPocket/issues/41) | [#44](https://github.com/phamdungx1303-dev/SmartPocket/pull/44) | `8bc2dc5` | [52064822287](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52064822287) · success |

[Báo cáo Sprint 3](sprint-3-review.md) đã tích hợp qua [PR #39](https://github.com/phamdungx1303-dev/SmartPocket/pull/39). PO xác nhận nhóm đã thống nhất Sprint 3 trước khi triển khai Sprint 4. Nhóm tiếp tục kiểm tra tổng chi vượt miền `decimal` và việc tính lại sau sửa/xóa theo đề xuất Retro. Demo T046 chạy local. Quyết định hosting [D-S2-05](../specs/S2-01-budget-kickoff.md) vẫn đang chờ nhóm chốt.

## Hồi quy và smoke

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx -c Release --no-restore
dotnet test SmartPocket.slnx -c Release --no-build --no-restore --logger "trx;LogFileName=T046-regression.trx"
dotnet publish src/SmartPocket.Web -c Release --no-restore -o <thu-muc-tam>
```

Restore, build và publish thành công. Build có 0 cảnh báo, 0 lỗi. **167/167 test đạt** trong 17 giây, 0 lỗi, 0 bỏ qua.

| Phạm vi | Nhóm test | Đạt |
| --- | --- | ---: |
| Sprint 1–3 | Home, DbContext, Account, Categories, Expense, Income, History, Budgets, TransactionChanges, BudgetAlerts | 142/142 |
| US09 | ExpenseChartTests | 9/9 |
| US10 | MonthlyCashFlowTests | 16/16 |

Bản publish dùng SQLite kiểm thử riêng ngoài thư mục publish. `GET /health` trả 200. Khách vào `/Dashboard/Expenses` hoặc `/CashFlow` nhận 302. Các test tích hợp dùng SQLite cách ly và kiểm tra quyền sở hữu, UserId giả trong query, antiforgery trên các POST giao dịch và dữ liệu sau reload.

## Đối chiếu AC và TC

| Tiêu chí | Kết quả |
| --- | --- |
| US09 AC01–02 · TC-US09-01 | Tháng 12/2026 có Food 60.000 ₫, Rent 40.000 ₫ và thu 200.000 ₫. Hai lát chiếm 60% và 40%, tổng 100.000 ₫. Chú giải và tooltip Food hiển thị 60.000 ₫ · 60%. Đạt. |
| US09 AC03 · TC-US09-02 | Đổi sang tháng 11/2026 hiện thông báo chưa có khoản chi. Tháng chỉ có thu nhập cũng hiện trạng thái rỗng. Đạt. |
| US10 AC01–02 · TC-US10-01 | Thu 500.000 / 0 / 100.000 ₫ và chi 200.000 / 0 / 50.000 ₫ theo thứ tự tháng 1–3/2026. Tổng thu 600.000 ₫, chi 250.000 ₫, chênh lệch +350.000 ₫. Đạt. |
| US10 AC02 · TC-US10-02 | Tài khoản thứ hai có thu 900.000 ₫ và chi 700.000 ₫ trong tháng 1. Tài khoản thứ nhất vẫn thấy thu 500.000 ₫ và chi 200.000 ₫. Cả hai trang giữ đúng phạm vi người dùng. Đạt. |
| US10 AC03 | Đổi khoảng tháng, kiểm tra 24 tháng, tháng rỗng và khoảng đảo ngược. Hai series, đơn vị VND, bảng và thông báo lỗi hiển thị đúng. Đạt. |

### Demo tích hợp trên Chrome 375px và 1280px

Mở **Lịch sử → Chi tiêu theo danh mục** và **Thu chi theo tháng**. Dùng dữ liệu giả của cùng một tài khoản. Chọn từng tháng trên biểu đồ tròn và so với cột chi tương ứng trên biểu đồ thu chi.

| Tháng | Chi theo danh mục | Tổng biểu đồ tròn | Cột chi |
| --- | --- | ---: | ---: |
| 01/2026 | Food 120.000 ₫, Rent 80.000 ₫ | 200.000 ₫ | 200.000 ₫ |
| 02/2026 | Tháng rỗng | 0 ₫ | 0 ₫ |
| 03/2026 | Rent 50.000 ₫ | 50.000 ₫ | 50.000 ₫ |

Sửa Food tháng 1 từ 120.000 lên 150.000 ₫. Hai trang cùng hiển thị 230.000 ₫. Xóa Food rồi tải lại, cả hai còn 80.000 ₫. Tài khoản thứ hai vẫn có 700.000 ₫ chi. Với tổng chi `decimal.MaxValue + 1`, cả hai trang hiển thị chính xác 79.228.162.514.264.337.593.543.950.336 ₫.

Lỗi trùng nhãn trục Y từng ghi nhận trong [review #44](https://github.com/phamdungx1303-dev/SmartPocket/pull/44#pullrequestreview-6519480093) đã được sửa ở `282ba23`. Hai cặp thu/chi 0,02/0,01 ₫ và 0,002/0,001 ₫ đều có 11 nhãn phân biệt sau F5. Các luồng demo trên hai kích thước không gặp lỗi console, HTTP 500 hoặc tràn ngang.

**Minh chứng local** nằm trong `tests/SmartPocket.Tests/TestResults/`. Log `T046-regression.trx` và 36 ảnh `T046-*.png` dùng dữ liệu giả. Nhóm `T046-TC09-*` minh họa TC-US09-01/02. Nhóm `T046-375-*` và `T046-1280-*` ghi hai biểu đồ, tháng rỗng, sửa/xóa, số nhỏ và tổng lớn.

## Sprint Review và Retro

- **Nghiệm thu** · Chờ PO xác nhận riêng US09 (10 SP) và US10 (10 SP). Sprint 4 dự kiến 20 SP. Hai Issue #40 và #41 đã đóng nhưng còn nhãn `in review`. Cần đối chiếu với quyết định nghiệm thu trước khi ghi Accepted SP.
- **Retro đề xuất** · Keep: kiểm tra cùng dữ liệu trên hai trang. Problem: test HTML vẫn đạt khi nhãn trục Y bị trùng trên canvas. Try: bổ sung kiểm tra nhãn thực tế trong trình duyệt cho dữ liệu tiền lẻ khi review biểu đồ. Chờ Dũng và Quang Anh xác nhận.
- **Kế hoạch** · Chưa tìm thấy workbook `SmartPocket_Project_Plan_Complete.xlsx` trong thư mục dự án hoặc Google Drive. Cần ghi giờ thực tế, ngày hoàn tất T046 và liên kết minh chứng vào Task Board và Evidence. PO cập nhật Product Backlog sau nghiệm thu. SM cập nhật Sprint Tracking, Release Plan & Burndown và RAID Retro khi có số liệu.

AI hỗ trợ chạy kiểm thử, tổng hợp minh chứng và soạn báo cáo. Nhóm xác nhận nghiệm thu và Retro.
