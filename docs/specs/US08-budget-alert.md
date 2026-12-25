# US08 — Cảnh báo 80% / 100%

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 3 | 9 | Must | Đặng Quang Anh | US06, US07, US04 | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn nhận cảnh báo trong app khi gần hoặc vượt ngân sách.

## Acceptance Criteria
- [ ] AC01. Dưới 80% không cảnh báo; 80% đến dưới 100% cảnh báo gần ngưỡng.
- [ ] AC02. Từ 100% trở lên cảnh báo đạt/vượt hạn mức; không cộng thu.
- [ ] AC03. Cập nhật sau tạo/sửa/xóa; tách biệt tháng và UserId.

## Thiết kế kỹ thuật
Alert tính theo spent/limit; 80%–<100% near, >=100% exceeded; cập nhật khi giao dịch đổi.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Thông báo trong app có text và màu, không dựa riêng vào màu. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US08-01 — Unit (AC01–02)
- Given: Limit 100k, spent 79k/80k/99k/100k/101k.
- When: Tính alert từng giá trị.
- Then: None, Near, Near, Exceeded, Exceeded theo biên.
- Kết quả: Not Run.

### TC-US08-02 — Integration (AC03)
- Given: u1 spent 80k, hạn mức100k; u2 riêng.
- When: Sửa chi xuống 79k rồi xóa.
- Then: Alert mất, tháng/u2 không đổi.
- Kết quả: Not Run.

## Ngoài phạm vi
Không email/SMS/push; không tạo alert sai owner/tháng.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
