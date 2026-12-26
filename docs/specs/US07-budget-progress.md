# US07 — Thanh tiến độ

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 2 | 6 | Must | Phạm Anh Dũng | US06, US01 | R1.0 |

Issue [#26](https://github.com/phamdungx1303-dev/SmartPocket/issues/26) · T025–T027

## User Story
Là sinh viên, tôi muốn xem tiến độ chi theo ngân sách để biết còn bao nhiêu.

## Acceptance Criteria
- [ ] AC01. Tổng Expense đúng tháng/danh mục; không cộng Income.
- [ ] AC02. Hiển thị đã chi, hạn mức, còn lại và %, cập nhật sau giao dịch.
- [ ] AC03. Chưa có hạn mức có hướng dẫn, không chia cho 0, >100% hiển thị vượt.

## Thiết kế kỹ thuật
Mở rộng `GET /Budgets?year={year}&month={month}` theo [quyết định S2-01](S2-01-budget-kickoff.md). Tính tổng Expense theo người dùng, danh mục và tháng, bao gồm ngày đầu và cuối tháng. Số còn lại bằng hạn mức trừ số đã chi. Tỷ lệ bằng số đã chi chia hạn mức nhân 100. Khi chưa có hạn mức, vẫn hiển thị số đã chi và hướng dẫn đặt hạn mức. Thanh tiến độ tối đa 100%, tỷ lệ hiển thị có thể vượt 100%.

Dữ liệu và ràng buộc trong [ERD](../data/erd.md) và [data dictionary](../data/dictionary.md). Dùng schema US06 và UserId của tài khoản đăng nhập.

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
