# Sao lưu và diễn tập phục hồi SQLite

Dùng dữ liệu giả tạo theo [hướng dẫn demo](sprint-6-demo.md). Dừng máy chủ demo trước khi sao lưu. Trong PowerShell mới, đứng ở gốc dự án. Các lệnh dưới đây dùng Node.js 26 và module `node:sqlite` để kiểm tra SQLite. Chọn đúng thư mục demo vừa tạo. Bản sao lưu và bản diễn tập phải ở ngoài repository.

## Sao lưu và kiểm tra

```powershell
$demoDir = (Resolve-Path (Read-Host "Thu muc demo")).Path
$source = Join-Path $demoDir "demo.db"
$backup = Join-Path $demoDir "backup.db"
$restore = Join-Path $demoDir "restored.db"
$rehearsal = Join-Path $demoDir "rollback.db"
node -e "const db = new (require('node:sqlite').DatabaseSync)(process.argv[1], {readOnly:true}); db.prepare('VACUUM INTO ?').run(process.argv[2]); db.close()" $source $backup
if ($LASTEXITCODE -ne 0) { throw "Backup failed" }
[IO.File]::Copy($backup, $restore, $false)
[IO.File]::Copy($backup, $rehearsal, $false)
```

`VACUUM INTO` tạo bản sao nhất quán và từ chối ghi đè file có dữ liệu. Dùng tên mới cho mỗi lượt. Khi SQLite dùng WAL, thay đổi mới có thể còn nằm trong file `-wal`. Trong diễn tập, chép riêng `demo.db` làm mất cả 3 giao dịch trên bản sao. Dùng `VACUUM INTO` từ nguồn và kiểm tra từng bản sao với truy vấn sau.

```powershell
$check = "const db = new (require('node:sqlite').DatabaseSync)(process.argv[1], {readOnly:true}); for (const sql of ['PRAGMA integrity_check', 'PRAGMA foreign_key_check', 'SELECT count(*) AS migrations FROM __EFMigrationsHistory', 'SELECT count(*) AS transactions FROM Transactions', 'SELECT count(*) AS goals FROM SavingsGoals', 'SELECT count(*) AS deposits FROM SavingsDeposits']) console.log(db.prepare(sql).all()); db.close()"
node -e $check $source
node -e $check $restore
```

Đối chiếu `integrity_check = ok`, danh sách lỗi FK rỗng và số bản ghi bằng nhau. Với seed chuẩn, có 7 migration, 3 giao dịch, 1 mục tiêu, 1 khoản góp. Kiểm tra đăng nhập và số dư trên bản phục hồi bằng cách đặt `ConnectionStrings__DefaultConnection` trỏ đến `restored.db` trước khi chạy bản publish.

## Diễn tập migration trên bản sao

Chỉ thao tác trên `rollback.db` của demo. EF Core hạ về `AddSavingsGoals` sẽ xóa bảng `SavingsDeposits` và các khoản góp. Nếu cần phục hồi dữ liệu, chọn bản sao lưu đã kiểm chứng.

```powershell
$env:ConnectionStrings__DefaultConnection = "Data Source=$rehearsal;Foreign Keys=True"
dotnet ef database update AddSavingsGoals --project src/SmartPocket.Web --startup-project src/SmartPocket.Web --configuration Release --no-build
dotnet ef database update AddSavingsDeposits --project src/SmartPocket.Web --startup-project src/SmartPocket.Web --configuration Release --no-build
node -e $check $rehearsal
```

Sau nâng cấp, bảng khoản góp rỗng. Kiểm tra 3 giao dịch và 1 mục tiêu vẫn tồn tại. Dừng ứng dụng trước khi đổi kết nối. Dùng bản phục hồi từ backup để kiểm tra khoản góp ban đầu. Đóng cửa sổ PowerShell sau diễn tập.

## Hosting

Quyết định [D-S2-05](../specs/S2-01-budget-kickoff.md) còn mở. Dũng và Quang Anh cần thống nhất nhà cung cấp, chi phí và quyền triển khai. Khi được phép, kiểm tra .NET 10, đường dẫn SQLite bền vững, quyền ghi, secrets, Data Protection và backup trước migration. Sau khi chạy ứng dụng, kiểm tra `/health`, đăng nhập, đọc dữ liệu, F5 và restart. `/health` chỉ xác nhận tiến trình đang hoạt động. Ghi log smoke và kết quả khôi phục vào hồ sơ bàn giao.
