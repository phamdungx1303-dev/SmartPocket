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
- Budget unique (UserId, CategoryId, MonthStart); category Expense; limit >0.
- Deposit cùng owner với goal, unique request key theo owner (đề xuất); atomic validate/insert.
- Không cascade xóa Category/Goal có dữ liệu nếu chưa có đặc tả. Dùng restriction hoặc quyết định có review.
- Chọn mapping decimal phù hợp EF Core SQLite; kiểm thử số tiền VND và tổng hợp thực tế. Không chuyển float/double.
- Schema Identity chi tiết do Identity quản lý; PasswordHash không đi vào DTO/log. Không tự chọn công thức Available trước PO.
