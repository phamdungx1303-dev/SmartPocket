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

## Kết quả kiểm thử local

Ngày 26/12/2026, chạy `dotnet test SmartPocket.slnx -c Release --no-restore --logger "trx;LogFileName=US07-local.trx"`. Kết quả 105/105 đạt, gồm 9 trường hợp US07. Bản publish Release chạy trên SQLite riêng với 5 migration hiện có. Log và bốn ảnh `US07-*.png` lưu trong `tests/SmartPocket.Tests/TestResults/`.

### TC-US07-01 — Unit + UAT (AC01–02)
- Given: Budget 1tr, Expense 800k, Income 100k.
- When: Xem budget sau lưu.
- Then: 80%, còn 200k; Income không cộng. UI refresh đúng.
- Kết quả đạt. `Progress_UpdatesAfterExpensesAndIgnoresIncomeAndOtherUsers` xác nhận 800.000 VND chi trong tháng, còn 200.000 VND, 80%. Giao dịch thu, giao dịch ngoài tháng và của tài khoản khác không ảnh hưởng. Chrome ở 375px và 1280px hiển thị đúng sau F5.

### TC-US07-02 — Edge (AC03)
- Given: Không budget; hoặc spent 1.2tr / limit 1tr.
- When: Mở progress.
- Then: Hướng dẫn nếu chưa đặt, 120% và vượt mức nếu có; không division error.
- Kết quả đạt. Sau khi chi thêm 400.000 VND, Chrome hiển thị 120%, vượt 200.000 VND, thanh đạt 100%. Danh mục Travel chưa có hạn mức vẫn hiển thị 40.000 VND đã chi. Nút Đặt hạn mức chọn đúng danh mục.

Kiểm tra bổ sung gồm mốc 0%, 80%, 100%, 120%, ngày 29/02/2028 và 31/12/9999. Tỷ lệ hiển thị tối đa hai chữ số thập phân. Khi tỷ lệ vượt miền `decimal`, phần hiển thị dùng số nguyên lớn. Test US06 về tháng khác xác nhận danh mục vẫn xuất hiện nhưng hạn mức tháng khác không được áp dụng.

## Ngoài phạm vi
Không cộng Income hoặc deposit.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
