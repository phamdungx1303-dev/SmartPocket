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
| Budget | Id, UserId, CategoryId | int, string, int / yes | Category Expense cùng owner |
| Budget | MonthStart, LimitAmount | date, decimal / yes | ngày 1 tháng; limit > 0; unique tổ hợp |
| SavingsGoal | Id, UserId | int, string / yes | PK/FK owner |
| SavingsGoal | Name, TargetAmount, Deadline | string, decimal, date / yes | tên bắt buộc, target >0, deadline không trước hôm nay |
| SavingsDeposit | Id, UserId, SavingsGoalId | int, string, int / yes | cùng owner |
| SavingsDeposit | Amount, CreatedAt, RequestKey | decimal, datetime, string / yes | >0, timestamp thống nhất, unique request key theo owner đề xuất |

Đây là kiểu logic, không khẳng định storage type SQL. PK, FK, unique, max length, delete policy, timezone và monetary representation cụ thể cần được chốt trong PR schema. SQLite chỉ một file, dùng migration và test SQLite độc lập; không commit file DB thật. Tổng thu/chi, remaining, alert, progress là giá trị tính toán; không lưu bản sao thiếu cơ chế đồng bộ. Quyết định mở: công thức Available, số dư đầu kỳ, uniqueness/collation, giới hạn length.
