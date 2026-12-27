# US09 — Biểu đồ tròn chi

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 4 | 10 | Must | Phạm Anh Dũng | US01, US03, US04 | R1.0 |

Issue [#40](https://github.com/phamdungx1303-dev/SmartPocket/issues/40) · T038–T041

## User Story
Là sinh viên, tôi muốn xem cơ cấu chi theo danh mục để biết nhóm chi lớn.

## Acceptance Criteria
- [ ] AC01. Lọc tháng, tổng hợp Expense theo danh mục của mình.
- [ ] AC02. Tổng lát bằng tổng chi; chú giải tên và VND.
- [ ] AC03. Tháng rỗng hiện thông báo; biểu đồ responsive.

## Thiết kế kỹ thuật
`GET /Dashboard/Expenses?year=2026&month=12` trả trang Razor cho người đã đăng nhập. Mở từ Lịch sử giao dịch. Mặc định là tháng hiện tại. Năm 1–9999, tháng 1–12. Nếu tham số sai, hiển thị lỗi và tháng hiện tại.

T038 lọc Expense theo UserId của Identity và khoảng ngày bao gồm hai biên tháng. Nhóm theo ID danh mục, cộng VND bằng `ExactDecimal` để giữ độ chính xác khi tổng vượt miền decimal. Sắp xếp theo số tiền giảm dần. T039–T040 dùng Chart.js cục bộ, chú giải có tên, tỷ lệ và số tiền. Tháng rỗng chỉ hiện thông báo. T041 kiểm tra lại sau sửa/xóa, dữ liệu hai tài khoản và màn hình 375px.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). Trang thống kê chỉ đọc. Truy vấn lấy ID danh mục, tên và số tiền của các khoản chi đã lọc trong SQLite. Chart.js 4.5.1 dùng trọng số cùng thang đo để vẽ lát. Số tiền trên chú giải và tooltip lấy từ kết quả chính xác phía server. Xem [kiến trúc](../architecture/system.md).

## UI
Pie chart responsive, legend, VND, bảng/tóm tắt số liệu dễ đọc. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử local
### TC-US09-01 — Integration/UAT (AC01–03)
- Given: Food 60k, Rent 40k, Income 200k.
- When: Xem pie tháng đã chọn.
- Then: Hai lát 60/40, tổng100k, không cộng Income; mobile vừa màn.
- Kết quả: Đạt. Chrome 375px và 1280px hiển thị đúng tỷ lệ 60/40 và tổng 100.000 ₫. Tooltip Food hiển thị 60.000 ₫ · 60%.

### TC-US09-02 — Edge (AC03)
- Given: Tháng không có Expense.
- When: Chuyển filter.
- Then: Empty state, không lỗi chart.
- Kết quả: Đạt. Đổi sang tháng 11/2026, trang báo chưa có khoản chi và không tạo biểu đồ. Test tự động kiểm tra thêm tháng chỉ có thu nhập.

### Hồi quy

- `ExpenseChartTests` kiểm tra hai tài khoản, UserId giả trong query, khách, hai biên tháng, tháng/năm sai, mã hóa tên danh mục, số lẻ và tổng vượt `decimal.MaxValue`.
- Trên cả hai màn hình, sửa Food từ 60.000 lên 80.000 ₫ đưa tổng lên 120.000 ₫. Xóa Food rồi F5 chỉ còn Rent 40.000 ₫. Không gặp lỗi console, HTTP 500 hoặc tràn ngang.
- Restore, build Release, publish và smoke thành công. `/health` trả 200, khách vào `/Dashboard/Expenses` nhận 302. SQLite dùng riêng cho kiểm thử.
- 151/151 test đạt, gồm 9 test US09. TRX `US09-regression.trx` và 8 ảnh `US09-*.png` lưu local tại `tests/SmartPocket.Tests/TestResults/`.

## Ngoài phạm vi
Không dùng Income hoặc dữ liệu ngoài tháng.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
