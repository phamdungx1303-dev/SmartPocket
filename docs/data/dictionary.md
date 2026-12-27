# Data Dictionary (đề xuất)

| Entity | Trường | Kiểu logic / required | Ràng buộc |
| --- | --- | --- | --- |
| ApplicationUser | Id | string / yes | Identity PK |
| ApplicationUser | UserName | string / yes | Identity quản lý chuẩn hóa, unique |
| ApplicationUser | PasswordHash | string / Identity | Không plaintext, không expose |
| Category | Id, UserId | int, string / yes | PK, FK owner |
| Category | Name, Type | string, enum / yes | tên không rỗng, Income/Expense, unique tổ hợp |
| Category | Icon, Color | string / yes | preset whitelist |
| Transaction | Id, UserId, CategoryId | int, string, int / yes | PK, FK owner và Category cùng owner |
| Transaction | Type | enum / yes | Income hoặc Expense, server-set |
| Transaction | Amount | decimal / yes | VND > 0, validate server |
| Transaction | OccurredOn | date / yes | ngày lịch, phạm vi hợp lệ |
| Transaction | Note | string / no | encode HTML, escape CSV |
| Budget | Id, UserId, CategoryId | int, string, int / yes | PK, FK `AspNetUsers.Id` (`Restrict`); composite FK `(CategoryId, UserId, CategoryType)` → `Categories(Id, UserId, Type)` (`Restrict`) |
| Budget | CategoryType | enum / yes | lưu `TEXT` max 16, cố định `'Expense'` (`CK_Budgets_CategoryType`) |
| Budget | MonthStart, LimitAmount | date, decimal / yes | SQLite `TEXT`; `MonthStart` ngày 1 (`CK_Budgets_MonthStart`: `substr(MonthStart, 9, 2) = '01'`); `LimitAmount > 0` (`CK_Budgets_LimitAmount`); unique `IX_Budgets_UserId_CategoryId_MonthStart` |
| SavingsGoal | Id, UserId | int, string / yes | Id là PK, UserId tham chiếu `AspNetUsers.Id` (Restrict), khóa thay thế (Id, UserId) cho US13 |
| SavingsGoal | Name, TargetAmount, Deadline | string, decimal, date / yes | SQLite TEXT, tên bắt buộc, target >0, deadline không trước ngày tạo theo lịch máy chủ |
| SavingsDeposit | Id, UserId, SavingsGoalId | int, string, int / yes | Id là PK; UserId (`TEXT` max 450) tham chiếu `AspNetUsers.Id` (`Restrict`); composite FK `(SavingsGoalId, UserId)` → `SavingsGoals(Id, UserId)` (`Restrict`); index `IX_SavingsDeposits_UserId_SavingsGoalId` |
| SavingsDeposit | Amount, CreatedAt, RequestKey | decimal, datetime, string / yes | SQLite `TEXT`; `Amount > 0` (`CK_SavingsDeposits_Amount`); `CreatedAt` UTC do server gán; `RequestKey` max 64 không rỗng (`CK_SavingsDeposits_RequestKey`), unique `IX_SavingsDeposits_UserId_RequestKey` trên `(UserId, RequestKey)` |

Đây là kiểu logic, không khẳng định storage type SQL. PK, FK, unique, max length, delete policy, timezone và monetary representation cụ thể cần được chốt trong PR schema. SQLite chỉ một file, dùng migration và test SQLite độc lập; không commit file DB thật. Tổng thu/chi, remaining, alert, progress, số dư khả dụng (`Available = Tổng Thu - Tổng Chi (đến hết ngày hiện tại theo lịch máy chủ, OccurredOn <= today) - Tổng Góp`, số dư đầu kỳ `0 ₫`, chốt ở `T050` / review PR #51; giao dịch Thu/Chi ngày tương lai chưa tính) là giá trị tính toán; không lưu bản sao thiếu cơ chế đồng bộ. Quyết định còn mở: uniqueness/collation, giới hạn length cho một số trường cũ.
