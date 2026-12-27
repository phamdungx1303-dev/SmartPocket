# Sprint 6 — Kiểm thử tổng thể và bàn giao

[Issue #55](https://github.com/phamdungx1303-dev/SmartPocket/issues/55) · S6-01 · Phạm Anh Dũng · T061, T062, T063, T066

## Bản kiểm tra

Ngày 27/12/2026, kiểm tra `develop` tại [`df8fe11`](https://github.com/phamdungx1303-dev/SmartPocket/commit/df8fe11e6f836863c1898139b499e7dd43932688). [PR #57](https://github.com/phamdungx1303-dev/SmartPocket/pull/57) của US11 đã được Approve và merge. [CI #57](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52080058385) đạt cả 3 job sau khi chạy lại Docker do lỗi kết nối lúc checkout. [Báo cáo Sprint 5](sprint-5-review.md) ghi kết quả tích hợp US12–US14.

Bản tích hợp có 14 US, tổng 97 SP theo kế hoạch. Số SP nghiệm thu chờ PO xác nhận. Phạm vi bàn giao gồm [hướng dẫn chạy](../../README.md), [seed demo](../runbooks/sprint-6-demo.md), [diễn tập SQLite](../runbooks/sqlite-backup.md) và kết quả dưới đây.

## T061 — Hồi quy và dữ liệu giả

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx -c Release --no-restore
dotnet test SmartPocket.slnx -c Release --no-build --no-restore --logger "trx;LogFileName=T061-regression.trx" --collect "XPlat Code Coverage"
dotnet publish src/SmartPocket.Web -c Release --no-restore -o <thu-muc-tam>
```

Restore, build Release và publish thành công. Build có 0 lỗi, 0 cảnh báo. **238/238 test đạt** trong 27 giây, 0 lỗi, 0 bỏ qua. Gồm 219 test Sprint 1–5 và 19 test US11. Đo coverage theo dòng từ Cobertura trên các lớp trong `Services/` cùng `ExactDecimal` và `VndAmountParser`. Có 769/898 dòng được thực thi (**85,63%**, mục tiêu 70%).

PowerShell trên máy kiểm thử hạn chế chạy file `.ps1`. Đã chạy trực tiếp các lệnh của [script tạo dữ liệu](../../scripts/Seed-Demo.ps1) trong phiên PowerShell với mật khẩu demo tạm. SQLite xác nhận 1 tài khoản, 3 danh mục, 3 giao dịch, 1 ngân sách, 1 mục tiêu và 1 khoản góp.

## T062 — Sao lưu, migration và rollback

| Kiểm tra trên SQLite riêng | Kết quả |
| --- | --- |
| Sao lưu bằng `VACUUM INTO` và phục hồi file mới | `integrity_check` trả `ok`, `foreign_key_check` rỗng. Đủ 7 migration và số bản ghi khớp nguồn, gồm khoản góp 500.000 ₫. |
| Chép riêng file chính khi còn WAL | Bản sao thiếu cả 3 giao dịch. Dùng bản sao lưu SQLite nhất quán và kiểm tra lại số bản ghi. |
| Rollback bản sao về `AddSavingsGoals` | Còn 6 migration, 3 giao dịch, 1 ngân sách và 1 mục tiêu. Bảng `SavingsDeposits` bị xóa. |
| Nâng cấp lại `AddSavingsDeposits` | Đủ 7 migration, bảng góp tiền rỗng. Dữ liệu góp ban đầu còn trong backup. |
| Smoke bản publish trên bản phục hồi | `/health` trả 200, khách vào `/Transactions/ExportCsv` nhận 302. Đăng ký và chạy các luồng demo thành công. |

Hosting chờ [D-S2-05](../specs/S2-01-budget-kickoff.md). Dũng và Quang Anh cần chốt môi trường, chi phí và quyền triển khai trước khi thử smoke trên hosting.

## T063 — Demo đầu cuối và KPI

Chạy Chrome tự động ở 375×812 và 1280×800 với hai tài khoản riêng mỗi lượt. Dùng ngày 27/12/2026, ghi thu 1.500.000 ₫, chi Food 45.000 ₫ và 35.000 ₫, đặt hạn mức Food 100.000 ₫.

| Phạm vi | Quan sát trên cả hai kích thước |
| --- | --- |
| US05, US01, US02 | Tạo Lương, Food, Rent. Ghi thu và chi, F5 giữ dữ liệu. |
| US03, US04 | Lọc ngày và Food thấy 2 khoản. Sửa 35.000 thành 55.000 ₫. Hủy xóa giữ bản ghi, xác nhận xóa loại đúng khoản đã sửa. |
| US06–US08 | Food đạt 80% rồi 100%, có cảnh báo tương ứng. Sau xóa còn 45%, cảnh báo biến mất. |
| US09, US10 | Thêm Rent 200.000 ₫. Biểu đồ tròn tổng chi 245.000 ₫. Biểu đồ cột tháng 11–12 hiện thu 0/1.500.000 ₫ và chi 0/245.000 ₫. |
| US12–US14 | Laptop 1.000.000 ₫, góp 500.000 ₫. Sau F5 tiến độ 50%, số dư khả dụng 755.000 ₫. Lịch sử vẫn có 3 giao dịch. |
| US11 | CSV tháng 12 có BOM, 5 cột và 3 giao dịch. Ghi chú công thức có tiền tố an toàn. Test TC-US11-01/02 kiểm tra tiếng Việt, quote, newline, cách ly người dùng và tháng rỗng. |
| Quyền và giao diện | Đăng xuất rồi mở Lịch sử được chuyển về đăng nhập. Tài khoản thứ hai có lịch sử và mục tiêu rỗng, số dư 0 ₫. Không gặp lỗi console, HTTP 500 hoặc tràn ngang trong luồng demo. |

TC-US01-01 chạy riêng với Food 45.000 ₫, ngày 24/12/2026, ghi chú Lunch. Từ bắt đầu nhập đến khi thấy thông báo lưu, Chrome tự động đo **0,250 giây ở 375px** và **0,138 giây ở 1280px**. F5 xác nhận chỉ có một khoản chi. Cần đo thao tác thủ công để đối chiếu mục tiêu 15 giây của người dùng.

Minh chứng local trong `tests/SmartPocket.Tests/TestResults/` gồm `T061-regression.trx`, `T061-coverage.cobertura.xml`, 24 ảnh `T063-*.png` và 2 file `T063-*.csv`. SQLite và backup lưu riêng ngoài repository. Không gặp lỗi Critical/High trong các luồng đã chạy. [#56](https://github.com/phamdungx1303-dev/SmartPocket/issues/56) phụ trách kiểm thử độc lập và chuẩn bị phát hành.

## T066 — Bàn giao và các quyết định còn mở

| Hồ sơ | Kết quả và việc còn lại |
| --- | --- |
| SCR-10 | Regression, coverage, CI và minh chứng đã đối chiếu. |
| SCR-11 | Demo đầu cuối đã chạy. Chờ phản hồi PO và buổi Review của nhóm. |
| SCR-12 | Đề xuất giữ kiểm tra biên số tiền và đối chiếu tổng giữa các trang. Vấn đề gặp phải là chép file SQLite riêng khi còn WAL. Đề xuất Quang Anh kiểm tra số bản ghi sau restore trong #56. Chờ nhóm chốt Retro. |
| SCR-15 | README, hướng dẫn demo và backup đã có. Chờ #56 kiểm thử độc lập, release notes, nghiệm thu PO và quyết định phát hành. |

Workbook bàn giao riêng ghi minh chứng và trạng thái thực tế. Giờ thực tế, ngày Done, phản hồi stakeholder và Accepted SP cần người phụ trách xác nhận. Link PR và CI của #55 được ghi trong Issue. Nhóm cần đối chiếu trạng thái #54 với PR #57 đã merge trước khi đóng.

AI hỗ trợ kiểm thử, tổng hợp minh chứng, chuẩn bị script và tài liệu. Quyết định nghiệm thu và phát hành thuộc PO và nhóm.
