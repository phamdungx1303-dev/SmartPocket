# US06 — Hạn mức tháng

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 2 | 8 | Must | Đặng Quang Anh | US05, US01 | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn đặt giới hạn chi cho mỗi danh mục theo tháng.

## Acceptance Criteria
- [ ] AC01. Chọn danh mục chi của mình, tháng và hạn mức VND >0.
- [ ] AC02. Mỗi UserId/CategoryId/Month có một hạn mức; sửa không tạo trùng.
- [ ] AC03. Từ chối số âm/0 hoặc danh mục người khác; lưu và đọc lại đúng.

## Thiết kế kỹ thuật
Budget unique owner/category/tháng; chỉ category Expense; limit >0; upsert không trùng.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Chọn tháng, category, số tiền hạn mức; sửa và reload xem kết quả. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US06-01 — Integration (AC01–02)
- Given: u1, Food, 12/2026, 1.000.000 VND.
- When: Lưu rồi sửa 1.200.000.
- Then: Đúng 1 budget, hạn mức sau F5 =1.200.000.
- Kết quả: Not Run.

### TC-US06-02 — Negative (AC03)
- Given: Limit 0/-1, category u2.
- When: POST budget.
- Then: Từ chối, không ghi budget sai quyền hoặc âm.
- Kết quả: Not Run.

## Ngoài phạm vi
Chưa gồm alert hay progress đầy đủ.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
