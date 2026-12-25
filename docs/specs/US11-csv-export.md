# US11 — Xuất CSV

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 6 | 7 | Should (R1.1) | Đặng Quang Anh | US03, US04 | R1.1 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn tải lịch sử giao dịch tháng dưới dạng CSV để lưu trữ.

## Acceptance Criteria
- [ ] AC01. CSV gồm ngày, loại, danh mục, số tiền và ghi chú của mình, đúng tháng.
- [ ] AC02. UTF-8, escape quote/phẩy/xuống dòng; chống spreadsheet formula injection.
- [ ] AC03. Tháng rỗng trả tiêu đề; tổng và số bản ghi khớp lịch sử.

## Thiết kế kỹ thuật
Xuất CSV theo tháng/user, đúng 5 cột; UTF-8 BOM, escape quote/comma/newline, neutralize formula text.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Nút xuất CSV trên lịch sử; tháng rỗng vẫn tải header. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US11-01 — Integration (AC01–02)
- Given: Tháng12 u1 có note chứa tiếng Việt, phẩy, quote, newline, =SUM(1); u2 có giao dịch.
- When: Tải CSV và đọc parser.
- Then: Đúng cột/số dòng u1, UTF-8, escape và vô hiệu prefix công thức.
- Kết quả: Not Run.

### TC-US11-02 — Edge (AC03)
- Given: Tháng không có dữ liệu.
- When: Export CSV.
- Then: Chỉ header; file tải được và không lộ dữ liệu.
- Kết quả: Not Run.

## Ngoài phạm vi
Không export đa user hay dữ liệu bí mật.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
