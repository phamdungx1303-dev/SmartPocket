# Kiến trúc hệ thống SmartPocket

Baseline: ASP.NET Core MVC .NET 10 một Web project; EF Core SQLite, Identity, Razor, Bootstrap, Chart.js theo Sprint. Không chuyển sang hexagonal nhiều project hoặc SPA khi chưa duyệt.

```mermaid
flowchart TD
    U["Sinh viên / trình duyệt"] --> W["MVC Controller + Razor"]
    W --> A["Identity / authorization"]
    W --> S["Service + DTO + validation"]
    S --> D["EF Core DbContext"]
    D --> Q["SQLite"]
    A --> D
```

| Vùng logic | Trách nhiệm |
| --- | --- |
| Controller/ViewModel | Binding trường cho phép, xác thực AC, antiforgery, PRG |
| Services | Quy tắc amount, ownership, budget, aggregate, savings, CSV |
| Data | DbContext, migrations, unique/FK, truy vấn scoped, atomic save |
| UI | Razor, Bootstrap, CSS design tokens, Chart.js khi cần |
| Test | xUnit unit, SQLite integration, UAT 375px, ownership và regression |

Luồng POST: xác định user server → validate input và category/goal cùng owner → ghi atomic → redirect + feedback. Không nhận UserId/Type quyền từ client. Luồng đọc/filter/export luôn scope UserId. Không log thông tin đăng nhập/dữ liệu tài chính; cookie Identity, HTTPS khi deploy, antiforgery và encode.

CI restore/build/test, publish smoke và CD artifact theo [ci-cd.md](../ci-cd.md). Docker là đóng gói hướng local/CI; hosting chưa chọn; volume SQLite + data protection keys cần lưu bền vững, backup/restore và quyền phù hợp trước triển khai. `/health` hiện chỉ liveness.

Các quyết định mở: công thức available balance (US13), time zone/date policy, decimal mapping/precision, preset, môi trường hosting. Ghi quyết định vào ADR trước thay đổi ảnh hưởng nhiều module; không sinh setup ngoài phạm vi.
