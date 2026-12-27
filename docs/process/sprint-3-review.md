# Sprint 3 — Kiểm thử tích hợp và Sprint Review

[Issue #36](https://github.com/phamdungx1303-dev/SmartPocket/issues/36) · S3-01 / T037 · Phạm Anh Dũng · TECH, 0 SP

## Bản tích hợp

Ngày 27/12/2026, kiểm tra `develop` tại [`52d2731`](https://github.com/phamdungx1303-dev/SmartPocket/commit/52d2731250a6cd10fb9ce43b7a66487e07964658). Cả hai PR đã có Approve chéo và đã merge vào `develop`. Sprint 3 giữ nguyên 5 migration của Sprint 2.

| Phạm vi | PR | Commit tích hợp | CI trên PR |
| --- | --- | --- | --- |
| [US04](../specs/US04-edit-delete.md) · [#34](https://github.com/phamdungx1303-dev/SmartPocket/issues/34) | [#37](https://github.com/phamdungx1303-dev/SmartPocket/pull/37) | `34e7e75` | [51958153871](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51958153871) · success |
| [US08](../specs/US08-budget-alert.md) · [#35](https://github.com/phamdungx1303-dev/SmartPocket/issues/35) | [#38](https://github.com/phamdungx1303-dev/SmartPocket/pull/38) | `52d2731` | [52048855348](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/52048855348) · success |

Sprint 2 đã được PO xác nhận trước T031 theo [US04](../specs/US04-edit-delete.md). Khi kiểm tra, #34 đã đóng nhưng còn nhãn `in review`, #35 đang mở và có nhãn `in review`. Cần đối chiếu trạng thái với kết quả nghiệm thu của nhóm.

## Hồi quy và smoke

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx -c Release --no-restore
dotnet test SmartPocket.slnx -c Release --no-build --no-restore --logger "trx;LogFileName=T037-regression.trx"
dotnet publish src/SmartPocket.Web -c Release --no-restore -o <thu-muc-tam>
```

Restore, build và publish thành công. Build có 0 cảnh báo và 0 lỗi. **142/142 test đạt** trong 18 giây, 0 lỗi, 0 bỏ qua. TRX lưu tại `tests/SmartPocket.Tests/TestResults/T037-regression.trx`.

| Phạm vi | Nhóm test | Đạt |
| --- | --- | ---: |
| Sprint 1–2 | Home 3, DbContext 7, Account 9, Categories 16, Expense 13, Income 13, History 9, Budgets 35 | 105/105 |
| US04 | TransactionChangesTests | 12/12 |
| US08 | BudgetAlertsTests | 25/25 |

Bản publish chạy với SQLite riêng ngoài thư mục publish. `GET /health` trả 200, `GET /Budgets` khi chưa đăng nhập trả 302. Dùng hai tài khoản demo riêng cho hai lượt chạy Chrome. Không gặp lỗi console, HTTP 500 hoặc tràn ngang trong các luồng dưới đây.

## Đối chiếu AC và TC

| Tiêu chí | Ca kiểm thử và kết quả |
| --- | --- |
| US04 AC01–02 | TC-US04-01 · Sửa chi 50.000 thành 70.000 VND, hủy xóa rồi xác nhận xóa. Test kiểm tra bản ghi, tổng tháng và ngân sách sau mỗi bước. Đạt. |
| US04 AC03 | TC-US04-02 · GET và POST sửa/xóa bằng ID của tài khoản khác bị từ chối. Dữ liệu chủ sở hữu giữ nguyên. Test đổi tháng khoản thu cập nhật tổng cả hai tháng. Đạt. |
| US04 · Quyền và dữ liệu | Khách được chuyển tới đăng nhập. POST thiếu antiforgery bị từ chối. Số tiền, ngày hoặc danh mục sai không làm đổi giao dịch gốc. Đạt. |
| US08 AC01–02 | TC-US08-01 · Kiểm tra 5 mốc bên dưới. Test xác nhận khoản thu không làm tăng chi, không có hạn mức thì không cảnh báo. Đạt. |
| US08 AC03 | TC-US08-02 · Sửa chi 80.000 xuống 79.000 rồi xóa. Cảnh báo mất, tháng khác và tài khoản thứ hai giữ nguyên. Đạt. |
| US08 · Hồi quy số tiền | Kiểm tra làm tròn sát ngưỡng, tổng vượt `decimal.MaxValue` và tải lại trang. Đạt. |

### Demo trên Chrome 375px và 1280px

Đăng ký tài khoản demo, tạo danh mục chi Food, đặt hạn mức 100.000 VND cho tháng 12/2026. Ghi một khoản chi ngày 24/12/2026 cho mỗi mốc. Kiểm tra trang xác nhận và tải lại `/Budgets?year=2026&month=12`. Xóa khoản chi trước khi thử mốc tiếp theo.

| Chi (VND) | Tỷ lệ | Kết quả trên cả hai trang và cả hai kích thước |
| ---: | ---: | --- |
| 79.000 | 79% | Không cảnh báo |
| 80.000 | 80% | Cảnh báo gần ngưỡng |
| 99.000 | 99% | Cảnh báo gần ngưỡng |
| 100.000 | 100% | Cảnh báo đạt hạn mức |
| 101.000 | 101% | Cảnh báo vượt hạn mức |

Tại mốc 80%, mở Lịch sử, sửa khoản chi thành 79.000 VND. Sau F5, ngân sách còn 79% và cảnh báo biến mất. Chọn Xóa rồi Hủy, F5 vẫn thấy giao dịch và ngân sách 79%. Xác nhận xóa, F5 thấy lịch sử trống và ngân sách về 0%.

28 ảnh demo lưu local trong `tests/SmartPocket.Tests/TestResults/` theo mẫu `T037-{375|1280}-{receipt|budget|edit|cancel|delete}*.png`. Ảnh và TRX nằm trong thư mục được Git bỏ qua.

## Sprint Review và Retro

- **Hosting #27** · Issue đã đóng với nhãn `blocked`. [D-S2-05](../specs/S2-01-budget-kickoff.md) còn chờ Phạm Anh Dũng và Đặng Quang Anh thống nhất môi trường, chi phí và quyền triển khai. Demo Sprint 3 chạy local.
- **Nghiệm thu** · Chờ PO phản hồi riêng cho US04 (8 SP) và US08 (9 SP). Kế hoạch Sprint 3 là 17 SP. Chưa ghi ngày nghiệm thu hoặc Accepted SP.
- **Retro đề xuất** · Keep: kiểm tra lại ngân sách sau mỗi lần sửa/xóa. Problem: tổng chi vượt miền decimal từng làm trang xác nhận và ngân sách trả 500. Try: giữ ca biên này trong hồi quy Sprint 4 khi tổng hợp dữ liệu biểu đồ. Đề xuất Dũng và Quang Anh đối chiếu trước khi mở PR US09/US10.
- **Cập nhật kế hoạch** · Workbook nằm ngoài repository. Khi có kết quả Review, bổ sung giờ thực tế và ngày hoàn tất T037 vào Task Board, link PR/Actions/TRX và ảnh vào Evidence. PO cập nhật Product Backlog sau nghiệm thu. SM cập nhật Sprint Tracking, Release Plan & Burndown và RAID Retro theo số liệu thật.

AI hỗ trợ chạy kiểm thử, tổng hợp minh chứng và soạn báo cáo. Nhóm xác nhận Retro, nghiệm thu và quyết định hosting.
