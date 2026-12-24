# SmartPocket — Agent Skills

Bốn Skill bên dưới được nhập từ các file Markdown do nhóm cung cấp, so sánh với nội dung upstream và giữ nguyên nội dung gốc (bao gồm newline cuối file từ upstream). Các thư mục references và giấy phép đi kèm được bổ sung để tránh liên kết bị thiếu. Không cài dependency, chạy script, hoặc thay đổi CI/CD chỉ vì thêm tài liệu này.

## Nguồn và giấy phép

| Skill | Nguồn | Giấy phép |
| --- | --- | --- |
| [frontend-design](frontend-design/SKILL.md) | [anthropics/skills](https://github.com/anthropics/skills/tree/main/skills/frontend-design) | [Apache-2.0](frontend-design/LICENSE.txt) |
| [aspnet-core](aspnet-core/SKILL.md) | [openai/skills](https://github.com/openai/skills/tree/main/skills/.curated/aspnet-core) | [Apache-2.0](aspnet-core/LICENSE.txt) |
| [entity-framework-core](entity-framework-core/SKILL.md) | [managedcode/dotnet-skills](https://github.com/managedcode/dotnet-skills/tree/main/catalog/Frameworks/Entity-Framework-Core/skills/entity-framework-core) | [MIT](entity-framework-core/LICENSE) |
| [csharp-xunit](csharp-xunit/SKILL.md) | [github/awesome-copilot](https://github.com/github/awesome-copilot/tree/main/skills/csharp-xunit) | [MIT](csharp-xunit/LICENSE) |

Đối chiếu ngày 2026-12-24 với nguồn upstream. SHA blob của 4 file SKILL.md theo GitHub:

- frontend-design: a5333457c414d20d625f307df945842c0952ecc3
- aspnet-core: c71ed6e705c44038fbcd2e37a3e12c3a81683fdf
- entity-framework-core: f5d3bda71e7ee04ca7914154359cd381982c35b2
- csharp-xunit: 4347c5aa5aceb5b7f2704660aafa62837046c357

## Chọn Skill cho task

| Task | Skill |
| --- | --- |
| Razor UI, responsive layout, design consistency, dashboard | frontend-design; aspnet-core (UI MVC) |
| Controller, DI, Identity, authorization, middleware | aspnet-core |
| DbContext, entity, migration, LINQ và isolation | entity-framework-core; aspnet-core (data) |
| Unit test, AC, xUnit | csharp-xunit; aspnet-core (testing) |

Đọc [AGENTS.md](../../AGENTS.md) trước, chọn đúng Skill và chỉ mở reference liên quan. Các Skill là tài liệu kỹ thuật upstream, không thay thế đặc tả/AC hoặc quy tắc repository. Trong Codex, đặt tại `.agents/skills/<name>/SKILL.md`; bắt đầu phiên làm việc trong repository sau khi PR được merge và local checkout cập nhật. Công cụ khác có thể dùng quy ước thư mục khác.

## Điều chỉnh khi áp dụng vào SmartPocket

- Stack cố định theo AGENTS.md: .NET 10, ASP.NET Core MVC + Razor/Bootstrap, EF Core SQLite, Identity, xUnit; không tự đổi framework, DB provider hoặc kiến trúc. Chart.js chỉ khi story yêu cầu.
- Skill EF Core có một số ví dụ SQL Server, idempotent migration, concurrency token/row version và sensitive-data logging. Đây không phải cấu hình dành cho SmartPocket: không sao chép UseSqlServer, không enable sensitive logging, không áp dụng đặc tính SQL Server/EF version cũ cho SQLite. Đối chiếu provider SQLite thực tế, target framework và version package; kiểm thử migrations/decimal/transaction trên database test cô lập. Xem [SQLite limitations](https://learn.microsoft.com/en-us/ef/core/providers/sqlite/limitations).
- Skill xUnit có đề cập Skip. Không skip/disable/weaken test nhằm đạt CI xanh; không tự thêm Moq/NSubstitute/FluentAssertions nếu chưa cần và chưa thống nhất. Test ownership, antiforgery, validation, VND, SQLite và AC theo AGENTS.md.
- Skill frontend-design định hướng visual chung. UI vẫn phải tuân thủ scope User Story, ngôn ngữ tiếng Việt, responsive 375px, layout/component chung và trạng thái form; không tự thiết kế lại hoặc đưa thêm framework/UI library ngoài phạm vi.
- Không tự chạy migration trên dữ liệu thật, thay đổi production/host, mua/cài tool global, upload secrets hoặc thay quyền GitHub; không tự merge hoặc đóng Issue ngoài DoD.

Chỉ nhập bốn Skill được gửi kèm các reference cần thiết; các metadata/asset tùy chọn và manifest của upstream không được yêu cầu để chạy hướng dẫn Markdown trong Codex. DevOps và Scrum tiếp tục theo AGENTS.md và docs/ci-cd.md; chưa thêm Skill riêng cho hai phần này.
