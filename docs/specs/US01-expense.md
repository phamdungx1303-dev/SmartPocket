# US01 — Ghi khoản chi

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 1 | 6 | Must | Phạm Anh Dũng | US05, TECH | R1.0 |

Issue: [#6](https://github.com/phamdungx1303-dev/SmartPocket/issues/6)

## User Story
Là sinh viên, tôi muốn nhập chi tiêu hằng ngày để theo dõi tiền đã tiêu.

## Acceptance Criteria
- [ ] AC01. Số tiền VND >0, ngày hợp lệ, danh mục chi thuộc người dùng; ghi chú tùy chọn.
- [ ] AC02. Lưu đúng một Expense, thông báo thành công, dữ liệu còn sau F5.
- [ ] AC03. Từ chối 0/âm, giá trị sai, danh mục người khác; không ghi DB.
- [ ] AC04. Ghi chú tiếng Việt/HTML hiển thị an toàn; form responsive 375px.

## Thiết kế kỹ thuật
POST form thu chi chỉ Expense; category thuộc user loại Expense, Amount >0, ngày hợp lệ, note không bắt buộc.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Form chi: số tiền, ngày, danh mục, ghi chú; giữ dữ liệu khi lỗi; feedback, reload, 375px. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US01-01 — UAT + Int (AC01–04)
- Given: User u1, Food owned by u1, Expense count 0, 45.000 VND, 24/12/2026, Lunch.
- When: POST CreateExpense với antiforgery token.
- Then: HTTP 302 về list; 1 Expense 45000, Category Food, UserId u1; alert thành công, còn sau F5. Đo <15s desktop/mobile 375px.
- Kết quả: Not Run.

### TC-US01-02 — Unit + Int (AC03)
- Given: Amount 0 rồi -15000, Food hợp lệ.
- When: Gửi form từng trường hợp.
- Then: HTTP 200 form có lỗi Amount >0; 0 dòng mới, ngày và danh mục giữ nguyên.
- Kết quả: Not Run.

### TC-US01-03 — Unit + Int (AC03)
- Given: Amount abc/blank hoặc bỏ Category.
- When: Gửi form và bypass JS.
- Then: Lỗi field rõ, không HTTP 500, 0 dòng mới.
- Kết quả: Not Run.

### TC-US01-04 — Int + UAT (AC02,04)
- Given: 35.000 ghi chú <script>alert(1)</script> Bún chả, 20.000 ghi chú rỗng.
- When: Lưu lần lượt và reload.
- Then: Hai bản ghi hợp lệ; HTML encode, tiếng Việt đúng, ghi chú rỗng được phép.
- Kết quả: Not Run.

### TC-US01-05 — Integration/Sec (AC03)
- Given: u1 chọn CategoryId=99 của u2 rồi 99999 không tồn tại.
- When: Tamper POST CreateExpense.
- Then: HTTP 400/403 hoặc validation, 0 dòng mới, không lộ dữ liệu u2.
- Kết quả: Not Run.

## Ngoài phạm vi
Không bao gồm sửa/xóa (US04), lịch sử (US03), hoặc thu (US02).

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
