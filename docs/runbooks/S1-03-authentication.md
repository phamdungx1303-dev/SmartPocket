# S1-03 — Kiểm thử xác thực với hai tài khoản

Các bước dưới đây dựa trên [thiết kế đề xuất](../specs/S1-03-authentication.md). Cập nhật đường dẫn theo hợp đồng đã chốt trước khi chạy.

## Chuẩn bị

1. Dùng SQLite riêng cho lần kiểm thử. Kiểm tra đường dẫn kết nối trước khi áp dụng migration. Chạy một lần với DB mới và một lần với bản sao DB thử nghiệm đã có migration của #2.
2. Chạy ứng dụng theo [README](../../README.md). Mở hai hồ sơ trình duyệt độc lập A và B cùng trỏ tới ứng dụng. Dùng tên giả khác nhau và mật khẩu thử nghiệm riêng cho từng tài khoản.
3. Trong công cụ Network, bật giữ lịch sử để xem mã phản hồi trước khi trình duyệt chuyển hướng. Kiểm tra giao diện trên desktop và ở chiều rộng 375px.

## Các trường hợp cần kiểm tra

| Mã | Thao tác | Kết quả mong đợi |
| --- | --- | --- |
| TC-T003-01 · AC02 | Từ A chưa đăng nhập, mở `/Account/Profile`. | Chuyển tới đăng nhập. Phản hồi cho khách không chứa dữ liệu tài khoản. |
| TC-T003-02 · AC01 | Đăng ký A và B trong hai hồ sơ. Tải lại trang tài khoản và thử đăng ký lại tên A trong phiên mới. | Mỗi phiên hiển thị đúng tên. Tên trùng bị từ chối. Hai bản ghi có ID khác nhau và chỉ lưu hash mật khẩu. |
| TC-T003-03 · AC01, AC02 | Đăng xuất A bằng form. Tải lại trang tài khoản ở cả hai hồ sơ. | A phải đăng nhập lại. B vẫn đăng nhập. |
| TC-T003-04 · AC01 | Đăng nhập A với mật khẩu sai rồi đúng. Khởi động lại ứng dụng và đăng nhập lại. | Lần sai có thông báo và không tạo phiên. Lần đúng mở được trang tài khoản. Tài khoản vẫn tồn tại sau khởi động lại. |
| TC-T003-05 · AC03 | Trong test tích hợp, gửi form đăng nhập A có token hợp lệ và thêm trường `UserId` chứa ID của B. Đọc ID từ principal sau đăng nhập. | ID thuộc A. B vẫn giữ phiên riêng. |
| TC-T003-06 · AC03 | Trong phiên A, xóa trường token ẩn khỏi form đăng xuất bằng công cụ Elements rồi gửi form. Lặp lại với token sai. | HTTP 400 cho cả hai lần. Tải lại trang tài khoản vẫn thấy A. |
| TC-T003-07 · AC03 | Gửi POST đăng ký và đăng nhập từ phiên khách thiếu token. | HTTP 400, không tạo tài khoản hoặc phiên. |

## Minh chứng

Ghi mã test, môi trường, kết quả, lỗi và link log vào Project Plan. Kiểm tra ảnh và log trước khi đính kèm để loại mật khẩu, hash, cookie, token và dữ liệu cá nhân. Chỉ đánh dấu Pass sau khi chạy từng trường hợp.
