# Demo SmartPocket với dữ liệu giả

Chạy từ thư mục gốc của repository với .NET 10 SDK và PowerShell. Dùng thư mục mới cho mỗi lượt demo. SQLite nằm ngoài thư mục publish.

```powershell
$demoDir = Join-Path $env:TEMP ("SmartPocket-demo-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $demoDir
$env:ConnectionStrings__DefaultConnection = "Data Source=$demoDir/demo.db;Foreign Keys=True"
dotnet restore SmartPocket.slnx
dotnet tool restore
dotnet build SmartPocket.slnx -c Release --no-restore
dotnet ef database update --project src/SmartPocket.Web --startup-project src/SmartPocket.Web --configuration Release --no-build
dotnet publish src/SmartPocket.Web -c Release --no-restore -o "$demoDir/publish"
Set-Location "$demoDir/publish"
dotnet SmartPocket.Web.dll --urls http://127.0.0.1:5166
```

Kiểm tra `http://127.0.0.1:5166/health` trả 200. Mở cửa sổ PowerShell thứ hai tại gốc repository. Nhập mật khẩu riêng cho tài khoản demo, có chữ hoa, chữ thường, số và ký tự đặc biệt. Mỗi lần chạy tạo một tài khoản mới và in tên đăng nhập.

```powershell
$demoPassword = Read-Host "Mat khau tai khoan demo" -AsSecureString
./scripts/Seed-Demo.ps1 -Port 5166 -Password $demoPassword
```

Nếu máy hạn chế chạy script, nhập `$Port = 5166` và `$Password = Read-Host "Mat khau demo" -AsSecureString` trong PowerShell. Sao chép phần từ `$ErrorActionPreference` đến cuối [script](../../scripts/Seed-Demo.ps1) vào cùng cửa sổ. Có thể tạo dữ liệu thủ công theo bảng dưới đây. Nếu gặp lỗi giữa chừng, dùng tài khoản mới khi chạy lại.

| Thao tác | Dữ liệu giả |
| --- | --- |
| Tạo danh mục | Salary (thu), Food và Rent (chi) |
| Ghi thu/chi hôm nay | Salary 1.500.000 ₫, Food 80.000 ₫, Rent 200.000 ₫ |
| Đặt hạn mức | Food 100.000 ₫ trong tháng hiện tại |
| Tạo mục tiêu | Laptop 1.000.000 ₫, hạn sau một năm |
| Góp tiền | 500.000 ₫ vào Laptop |

## Kịch bản trình diễn

1. Đăng nhập tại `/Account/Login`. Mở **Lịch sử** và lọc theo ngày hôm nay. Đối chiếu ba giao dịch. Tải CSV tháng hiện tại. File có 5 cột, 3 bản ghi, ghi chú có dấu phẩy và ngoặc kép. Chọn tháng trước để kiểm tra file chỉ có tiêu đề.
2. Mở **Chi tiêu theo danh mục** từ Lịch sử. Tổng chi 280.000 ₫ gồm Food 80.000 ₫ và Rent 200.000 ₫. **Thu chi theo tháng** hiện thu 1.500.000 ₫ và chi 280.000 ₫.
3. Mở **Ngân sách**. Food ở 80%, còn 20.000 ₫ và có cảnh báo gần ngưỡng. Sửa Food thành 100.000 ₫ trong Lịch sử, kiểm tra cảnh báo đạt hạn mức, rồi sửa lại về 80.000 ₫. Thử hủy xóa trên giao dịch thử trước khi xác nhận xóa.
4. Mở **Tài khoản → Mục tiêu tiết kiệm**. Laptop đạt 50%, còn thiếu 500.000 ₫. Số dư khả dụng là 720.000 ₫. F5 giữ nguyên số liệu. Góp thêm 500.000 ₫ để thấy trạng thái hoàn thành và số dư 220.000 ₫.
5. Đăng xuất, đăng ký tài khoản khác và kiểm tra danh sách giao dịch, mục tiêu đều rỗng. Dừng máy chủ bằng Ctrl+C. Đóng cửa sổ chạy demo để kết thúc cấu hình kết nối tạm.

[Báo cáo kết quả và minh chứng](../process/sprint-6-review.md) · [Diễn tập backup và rollback](sqlite-backup.md)
