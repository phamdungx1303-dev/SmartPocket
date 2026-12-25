# US13 — Góp tiền vào mục tiêu

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 5 | 9 | Must | Đặng Quang Anh | US12, US01, US02 | R1.0 |

Issue: Tạo khi Sprint được chuẩn bị; không giả định số Issue.

## User Story
Là sinh viên, tôi muốn phân bổ tiền khả dụng vào mục tiêu tiết kiệm.

## Acceptance Criteria
- [ ] AC01. Góp số tiền >0 vào mục tiêu của mình và không vượt số dư khả dụng.
- [ ] AC02. Ghi deposit và cập nhật tổng góp nguyên tử; dữ liệu còn sau F5.
- [ ] AC03. Từ chối số không/âm, ID người khác, số dư thiếu; tránh ghi kép.

## Thiết kế kỹ thuật
Atomic check/insert deposit >0; scope owner; request key chống ghi kép. PO phải chốt available balance + opening balance trước khi code.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Form góp tiền trên goal, feedback thiếu số dư và tổng góp sau reload. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US13-01 — Integration (AC01–02)
- Given: u1 có số dư khả dụng 1tr, goal Laptop 5tr.
- When: Góp 400k và reload.
- Then: Deposit 400k, tổng góp400k, số dư khả dụng còn600k.
- Kết quả: Not Run.

### TC-US13-02 — Negative/Sec (AC03)
- Given: Góp 0/-1/1.1tr, goal u2; submit lặp cùng mã.
- When: Thử từng request.
- Then: Không ghi sai; request lặp không nhân đôi bản ghi.
- Kết quả: Not Run.

## Ngoài phạm vi
Không ghi depósito thành Expense; không triển khai khi công thức còn mở.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
