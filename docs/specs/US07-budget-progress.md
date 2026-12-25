# US07 — Thanh tiến độ

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 2 | 6 | Must | Phạm Anh Dũng | US06, US01 | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn xem tiến độ chi theo ngân sách để biết còn bao nhiêu.

## Acceptance Criteria
- [ ] AC01. Tổng Expense đúng tháng/danh mục; không cộng Income.
- [ ] AC02. Hiển thị đã chi, hạn mức, còn lại và %, cập nhật sau giao dịch.
- [ ] AC03. Chưa có hạn mức có hướng dẫn, không chia cho 0, >100% hiển thị vượt.

## Thiết kế kỹ thuật
Tính spent Expense cùng owner/category/month, remaining=limit-spent, phần trăm; limit thiếu không chia.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Progress bar, số đã chi/còn lại, trạng thái vượt và hướng dẫn khi chưa đặt. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US07-01 — Unit + UAT (AC01–02)
- Given: Budget 1tr, Expense 800k, Income 100k.
- When: Xem budget sau lưu.
- Then: 80%, còn 200k; Income không cộng. UI refresh đúng.
- Kết quả: Not Run.

### TC-US07-02 — Edge (AC03)
- Given: Không budget; hoặc spent 1.2tr / limit 1tr.
- When: Mở progress.
- Then: Hướng dẫn nếu chưa đặt, 120% và vượt mức nếu có; không division error.
- Kết quả: Not Run.

## Ngoài phạm vi
Không cộng Income hoặc deposit.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
