# US02 — Ghi khoản thu

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 1 | 5 | Must | Đặng Quang Anh | US05, dùng chung US01 | R1.0 |

Issue: [#7](https://github.com/phamdungx1303-dev/SmartPocket/issues/7)

## User Story
Là sinh viên, tôi muốn nhập trợ cấp, học bổng, lương để theo dõi thu nhập.

## Acceptance Criteria
- [ ] AC01. Nhập số tiền dương, ngày, danh mục thu hợp lệ, ghi chú tùy chọn.
- [ ] AC02. Lưu Type=Income đúng UserId; còn dữ liệu sau F5.
- [ ] AC03. Tổng thu tháng tăng đúng, tổng chi không đổi.

## Thiết kế kỹ thuật
Cùng Transaction và validator của US01; Type Income xác định server; category Income của owner.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Form thu có các trường tương tự chi, thông báo thành công và tổng thu tháng đúng. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US02-01 — Unit + Int (AC01–03)
- Given: u1 có Salary, thu 2.000.000 VND.
- When: Lưu và F5.
- Then: 1 Income, total thu +2.000.000, total chi giữ nguyên.
- Kết quả: Not Run.

### TC-US02-02 — Negative (AC01)
- Given: Amount 0 hoặc ngày/danh mục sai.
- When: Gửi form.
- Then: Lỗi rõ, không có transaction mới.
- Kết quả: Not Run.

## Ngoài phạm vi
Không tạo bảng thu riêng; không thay đổi tổng chi.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
