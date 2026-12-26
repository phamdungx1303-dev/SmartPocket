# S1-03 / T003 — Xác thực tài khoản

[Issue #3](https://github.com/phamdungx1303-dev/SmartPocket/issues/3) · Sprint 1 · Phạm Anh Dũng · Review Đặng Quang Anh

## Điều kiện triển khai

Sau khi [#2](https://github.com/phamdungx1303-dev/SmartPocket/issues/2) tích hợp vào `develop`, kiểm tra phiên bản EF Core, cấu hình SQLite, `ApplicationDbContext`, migration ban đầu và cách tạo DB kiểm thử. Thống nhất với người phụ trách #2 cách mở rộng context và thứ tự migration trước khi sửa schema.

## Tiêu chí chấp nhận

- **AC01** — Đăng ký và đăng nhập hợp lệ tạo phiên. Đăng xuất kết thúc phiên hiện tại. Sai mật khẩu thì báo lỗi và giữ trạng thái chưa đăng nhập.
- **AC02** — Khách truy cập trang nghiệp vụ được chuyển tới đăng nhập. Sau khi xác thực, chỉ chuyển về đường dẫn nội bộ hợp lệ.
- **AC03** — Máy chủ xác định UserId từ tài khoản hiện tại. POST thiếu hoặc sai antiforgery token bị từ chối trước khi thay đổi dữ liệu hoặc phiên.

## Thiết kế triển khai

| Thao tác | Đầu vào | Kết quả |
| --- | --- | --- |
| GET và POST `/Account/Register` | Tên đăng nhập, mật khẩu, xác nhận mật khẩu | Tạo tài khoản qua Identity, đăng nhập và chuyển hướng. Nếu lỗi, hiển thị thông báo cạnh trường liên quan. |
| GET và POST `/Account/Login` | Tên đăng nhập, mật khẩu, đường dẫn quay lại tùy chọn | Tạo cookie Identity khi hợp lệ. Khi sai thông tin, báo lỗi chung. |
| POST `/Account/Logout` | Phiên đã xác thực và token | Xóa cookie đăng nhập rồi chuyển về trang chủ. |
| GET `/Account/Profile` | Phiên đã xác thực | Hiển thị tên tài khoản hiện tại để kiểm tra phân quyền trước khi có trang nghiệp vụ. |

Dùng `ApplicationUser` với khóa chuỗi theo [ERD](../data/erd.md). Dùng Identity EF stores trên context của #2. Identity quản lý hash mật khẩu, cookie và tên đăng nhập chuẩn hóa. Tạo migration riêng cho Identity, kiểm tra trên DB trống và DB đã áp dụng migration của #2.

Mở rộng `ApplicationDbContext` từ `IdentityDbContext<ApplicationUser>`. Migration `AddIdentity` tiếp nối `InitialCreate`, bổ sung các bảng Identity. Nhóm cần kiểm tra thứ tự migration và schema trước khi merge.

Đặt authentication trước authorization. Chính sách mặc định yêu cầu đăng nhập. Cho phép khách vào đăng ký, đăng nhập, trang chủ, trang lỗi, `/health` và tài nguyên tĩnh. Dùng `UserManager.GetUserId(User)` để xác định chủ sở hữu. ViewModel chỉ nhận các trường của từng form.

Áp dụng kiểm tra antiforgery cho các phương thức thay đổi trạng thái, dùng Razor Form Tag Helper để phát token. Giao diện tiếng Việt, hỗ trợ bàn phím, hiển thị lỗi rõ ràng và kiểm tra ở 375px.

Ngoài phạm vi gồm OTP, xác minh email, OAuth và quyền trên từng danh mục hoặc giao dịch.

## Kiểm thử

Chạy [hướng dẫn kiểm thử hai tài khoản](../runbooks/S1-03-authentication.md) sau khi triển khai.
