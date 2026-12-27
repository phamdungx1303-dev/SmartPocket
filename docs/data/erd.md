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
- US13 tham chiếu `SavingsGoals(Id, UserId)` qua `(SavingsGoalId, UserId)`. Unique request key theo owner (đề xuất), kiểm tra và ghi nguyên tử.
- Không cascade xóa Category/Goal có dữ liệu nếu chưa có đặc tả. Dùng restriction hoặc quyết định có review.
- Chọn mapping decimal phù hợp EF Core SQLite; kiểm thử số tiền VND và tổng hợp thực tế. Không chuyển float/double.
- Schema Identity chi tiết do Identity quản lý; PasswordHash không đi vào DTO/log. Không tự chọn công thức Available trước PO.
