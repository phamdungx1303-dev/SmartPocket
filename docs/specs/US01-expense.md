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

### Điều kiện bắt đầu T009–T012

- [#2](https://github.com/phamdungx1303-dev/SmartPocket/issues/2), [#3](https://github.com/phamdungx1303-dev/SmartPocket/issues/3) và [#5](https://github.com/phamdungx1303-dev/SmartPocket/issues/5) đã tích hợp qua PR #17, #18 và #19.
- `AddTransactions` nối sau `AddCategories`. Dùng `TransactionType` của US05, khóa ngoại `(CategoryId, UserId, Type)` và chỉ mục `(UserId, OccurredOn)`. Lưu tiền bằng `decimal` theo mapping SQLite của EF Core, ngày bằng `DateOnly`. Nhóm review schema và migration trong PR.
- T009 chia sẻ model và validator với US02. T010 dùng danh mục chi của tài khoản hiện tại. T011 dùng danh sách danh mục từ US05. T012 kiểm tra cả hai tài khoản trên SQLite độc lập.

### Luồng nhập khoản chi

| Thao tác | Kết quả dự kiến |
| --- | --- |
| GET `/Transactions/CreateExpense` | Yêu cầu đăng nhập. Chỉ tải danh mục chi của người dùng. Khi chưa có danh mục, hướng dẫn tạo danh mục trước khi lưu. |
| POST `/Transactions/CreateExpense` | Nhận `Amount`, `OccurredOn`, `CategoryId`, `Note` và token. Xác định `UserId` từ principal, đặt `Type = Expense` trên máy chủ. Kiểm tra lại danh mục theo ID, chủ sở hữu và loại. |
| Lưu thất bại | Hiển thị lỗi cạnh trường, giữ dữ liệu đã nhập và tải lại danh mục hợp lệ. Với ID sai hoặc ngoài quyền, dùng cùng thông báo “Danh mục chi không hợp lệ”. |
| Lưu thành công | Ghi một giao dịch, chuyển hướng GET `/Transactions/Expense/{id}` và báo thành công. Truy vấn theo ID, tài khoản và loại Expense. Hiển thị khoản vừa lưu để xác minh sau F5. Lịch sử giao dịch thuộc US03. |

Dữ liệu và ràng buộc trong [ERD](../data/erd.md) và [data dictionary](../data/dictionary.md). Tất cả truy cập dữ liệu theo UserId xác định server. POST dùng antiforgery. Xem [kiến trúc](../architecture/system.md).

## UI
Form chi: số tiền, ngày, danh mục, ghi chú; giữ dữ liệu khi lỗi; feedback, reload, 375px. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử và kết quả local

Ngày 26/12/2026, chạy `dotnet test SmartPocket.slnx -c Release --no-restore --logger "trx;LogFileName=US01-local.trx"`. Kết quả 48/48 pass, gồm 13 test US01. Log và ảnh nằm trong `tests/SmartPocket.Tests/TestResults/`. Migration đã chạy trên SQLite mới và bản thử nghiệm có dữ liệu danh mục từ `AddCategories`.

Trước khi chạy, tạo hai tài khoản thử nghiệm và danh mục chi riêng, thêm một danh mục thu cho u1. Dùng ID thực từ dữ liệu thử nghiệm. Kiểm tra số bản ghi trước và sau mỗi POST bằng context mới. Khi thử F5, xác nhận trình duyệt chỉ gửi GET và số bản ghi giữ nguyên. Bổ sung trường hợp khách, POST thiếu token, ngày sai và danh mục thu của chính u1.

Đo TC-US01-01 trên desktop và 375px từ lúc bắt đầu nhập đến khi thấy thông báo lưu thành công. Ghi thời gian thực tế từng lần, tách khỏi thời gian kiểm tra F5. Mục tiêu theo Issue #6 là ≤15 giây.

### TC-US01-01 — UAT + Int (AC01–04)
- Given: User u1, Food owned by u1, Expense count 0, 45.000 VND, 24/12/2026, Lunch.
- When: POST CreateExpense với antiforgery token.
- Then: HTTP 302 về trang hiển thị khoản vừa ghi. Có đúng 1 Expense 45000, Category Food, UserId u1. Thông báo thành công, dữ liệu còn sau F5. Đo ≤15 giây trên desktop và mobile 375px.
- Kết quả local đạt với `CreateExpense_ValidEntry_SavesOnceAndSurvivesReload`. Chrome tự động trên bản publish đo 0,571 giây ở 375px và 0,487 giây ở 1280px, gồm thời gian chụp ảnh form. Cả hai lượt đều kiểm tra F5, không tràn ngang và không có lỗi console. Cần đo thao tác thủ công khi UAT.

### TC-US01-02 — Unit + Int (AC03)
- Given: Amount 0 rồi -15000, Food hợp lệ.
- When: Gửi form từng trường hợp.
- Then: HTTP 200 form có lỗi Amount >0; 0 dòng mới, ngày và danh mục giữ nguyên.
- Kết quả local đạt với `CreateExpense_InvalidInput_ShowsFieldErrorWithoutWriting` cho 0 và -15000.

### TC-US01-03 — Unit + Int (AC03)
- Given: Amount abc/blank hoặc bỏ Category.
- When: Gửi form và bypass JS.
- Then: Lỗi field rõ, không HTTP 500, 0 dòng mới.
- Kết quả local đạt với `CreateExpense_InvalidInput_ShowsFieldErrorWithoutWriting` cho chữ, trường trống, thiếu danh mục và ngày sai.

### TC-US01-04 — Int + UAT (AC02,04)
- Given: 35.000 ghi chú <script>alert(1)</script> Bún chả, 20.000 ghi chú rỗng.
- When: Lưu lần lượt và reload.
- Then: Hai bản ghi hợp lệ; HTML encode, tiếng Việt đúng, ghi chú rỗng được phép.
- Kết quả local đạt với `CreateExpense_NoteIsEncodedAndOptional`.

### TC-US01-05 — Integration/Sec (AC03)
- Given: u1 chọn CategoryId=99 của u2 rồi 99999 không tồn tại.
- When: Tamper POST CreateExpense.
- Then: HTTP 400/403 hoặc validation, 0 dòng mới, không lộ dữ liệu u2.
- Kết quả local đạt với `CreateExpense_RejectsForeignMissingAndIncomeCategoriesAndHidesOtherUsersReceipt`.

## Ngoài phạm vi
Không bao gồm sửa/xóa (US04), lịch sử (US03), hoặc thu (US02).

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
