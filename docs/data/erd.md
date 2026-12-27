# ERD — thiết kế đề xuất SmartPocket

Nguồn Project Plan v2 Technical Design. Chưa có EF model/migration nào được tạo từ sơ đồ này. Dùng SQLite, ASP.NET Core Identity. Quan hệ ownership bắt buộc; cấu hình FK/index thực tế được review khi thực hiện T002 và các US.

```mermaid
erDiagram
    APPLICATION_USER ||--o{ CATEGORY : owns
    APPLICATION_USER ||--o{ TRANSACTION : owns
    APPLICATION_USER ||--o{ BUDGET : owns
    APPLICATION_USER ||--o{ SAVINGS_GOAL : owns
    APPLICATION_USER ||--o{ SAVINGS_DEPOSIT : owns
    CATEGORY ||--o{ TRANSACTION : classifies
    CATEGORY ||--o{ BUDGET : limits
    SAVINGS_GOAL ||--o{ SAVINGS_DEPOSIT : receives
    APPLICATION_USER {
        string Id PK
        string UserName
        string PasswordHash
    }
    CATEGORY {
        int Id PK
        string UserId FK
        string Name
        string Type
        string Icon
        string Color
    }
    TRANSACTION {
        int Id PK
        string UserId FK
        int CategoryId FK
        string Type
        decimal Amount
        date OccurredOn
        string Note
    }
    BUDGET {
        int Id PK
        string UserId FK
        int CategoryId FK
        string CategoryType "Expense"
        date MonthStart
        decimal LimitAmount
    }
    SAVINGS_GOAL {
        int Id PK
        string UserId FK
        string Name
        decimal TargetAmount
        date Deadline
    }
    SAVINGS_DEPOSIT {
        int Id PK
        string UserId FK
        int SavingsGoalId FK
        decimal Amount
        datetime CreatedAt
        string RequestKey
    }
```

Ràng buộc:
- Category unique (UserId, Type, Name); chuẩn hóa tên/collation và preset chốt trước US05.
- Transaction tham chiếu Category qua (CategoryId, UserId, Type) → (Id, UserId, Type), Amount >0, index (UserId, OccurredOn).
- Budget (triển khai ở US06 / migration `AddBudgets`): `CategoryType` cố định `'Expense'` (CHECK `CK_Budgets_CategoryType`: `CategoryType = 'Expense'`), composite FK `(CategoryId, UserId, CategoryType)` → `Categories(Id, UserId, Type)` (`ON DELETE RESTRICT`, tái sử dụng `AK_Categories_Id_UserId_Type`), `MonthStart` chuẩn hóa ngày 1 (`CK_Budgets_MonthStart`: `substr(MonthStart, 9, 2) = '01'`), `LimitAmount > 0` (`CK_Budgets_LimitAmount`: `CAST(LimitAmount AS NUMERIC) > 0`), unique index `IX_Budgets_UserId_CategoryId_MonthStart` trên `(UserId, CategoryId, MonthStart)`.
- US12 dùng `SavingsGoals` với PK Id, FK UserId → AspNetUsers.Id (Restrict), khóa thay thế (Id, UserId), index (UserId, Deadline). Tổng góp được tính từ dữ liệu góp tiền.
- US13 (migration `AddSavingsDeposits`) dùng `SavingsDeposits` với PK `Id`, FK `UserId` → `AspNetUsers.Id` (`Restrict`), composite FK `(SavingsGoalId, UserId)` → `SavingsGoals(Id, UserId)` (`Restrict`, tái sử dụng `AK_SavingsGoals_Id_UserId`), CHECK `CK_SavingsDeposits_Amount` (`CAST(Amount AS NUMERIC) > 0`), CHECK `CK_SavingsDeposits_RequestKey` (`length(trim(RequestKey)) > 0`), unique index `IX_SavingsDeposits_UserId_RequestKey` trên `(UserId, RequestKey)`, index `IX_SavingsDeposits_UserId_SavingsGoalId` trên `(UserId, SavingsGoalId)`. Kiểm tra trùng `RequestKey`, quyền sở hữu goal, kiểm tra `Amount <= Available` và ghi bản ghi trong SQLite transaction `BEGIN IMMEDIATE` nguyên tử. Công thức PO chốt (`T050`, review PR #51): `Available = Tổng Thu - Tổng Chi (từ đầu lịch sử đến hết ngày hiện tại theo lịch máy chủ, OccurredOn <= today) - Tổng Góp (SavingsDeposits)`, số dư đầu kỳ `0 ₫`, tính bằng `ExactDecimal`; cả khoản Thu và Chi có ngày tương lai (`OccurredOn > today`) chưa tính vào số dư khả dụng cho tới ngày phát sinh. Đầu vào VND kiểm tra biểu diễn chính xác qua `VndAmountParser.ParsePositive` + `ExactDecimal.TryToDecimal` (từ chối vượt độ chính xác, không làm tròn lặng lẽ).
- Không cascade xóa Category/Goal có dữ liệu nếu chưa có đặc tả. Dùng restriction hoặc quyết định có review.
- Chọn mapping decimal phù hợp EF Core SQLite; kiểm thử số tiền VND và tổng hợp thực tế. Không chuyển float/double.
- Schema Identity chi tiết do Identity quản lý; PasswordHash không đi vào DTO/log.
