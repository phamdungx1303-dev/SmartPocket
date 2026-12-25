# US10 — Biểu đồ cột thu/chi

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 4 | 10 | Must | Đặng Quang Anh | US01, US02, US04 | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn so sánh thu và chi theo tháng để đánh giá tài chính.

## Acceptance Criteria
- [ ] AC01. Hai series thu/chi theo thứ tự tháng.
- [ ] AC02. Tháng không có dữ liệu =0; tổng khớp dữ liệu của mình.
- [ ] AC03. Đổi khoảng tháng cập nhật chart, đơn vị VND, responsive.

## Thiết kế kỹ thuật
Series Income/Expense theo tháng, sort và fill zero tháng thiếu, aggregate owner scope.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Bar chart và bộ chọn khoảng tháng; nhãn, đơn vị VND, responsive. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US10-01 — Integration/UAT (AC01–03)
- Given: Tháng1 thu500 chi200, tháng2 rỗng, tháng3 thu100 chi50 (nghìn).
- When: Xem bar 3 tháng.
- Then: Series thu 500/0/100, chi200/0/50; đúng thứ tự và đơn vị.
- Kết quả: Not Run.

### TC-US10-02 — Security (AC02)
- Given: u2 có thu/chi trong tháng1.
- When: Xem dashboard u1.
- Then: Số liệu u2 không xuất hiện.
- Kết quả: Not Run.

## Ngoài phạm vi
Không cộng deposit vào Expense nếu chưa có quyết định khác.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
