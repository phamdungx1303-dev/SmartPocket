# US09 — Biểu đồ tròn chi

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 4 | 10 | Must | Phạm Anh Dũng | US01, US03, US04 | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn xem cơ cấu chi theo danh mục để biết nhóm chi lớn.

## Acceptance Criteria
- [ ] AC01. Lọc tháng, tổng hợp Expense theo danh mục của mình.
- [ ] AC02. Tổng lát bằng tổng chi; chú giải tên và VND.
- [ ] AC03. Tháng rỗng hiện thông báo; biểu đồ responsive.

## Thiết kế kỹ thuật
Group Expense theo category/month/user, sum từng lát bằng total. Không dữ liệu thì trả rỗng.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Pie chart responsive, legend, VND, bảng/tóm tắt số liệu dễ đọc. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US09-01 — Integration/UAT (AC01–03)
- Given: Food 60k, Rent 40k, Income 200k.
- When: Xem pie tháng đã chọn.
- Then: Hai lát 60/40, tổng100k, không cộng Income; mobile vừa màn.
- Kết quả: Not Run.

### TC-US09-02 — Edge (AC03)
- Given: Tháng không có Expense.
- When: Chuyển filter.
- Then: Empty state, không lỗi chart.
- Kết quả: Not Run.

## Ngoài phạm vi
Không dùng Income hoặc dữ liệu ngoài tháng.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
