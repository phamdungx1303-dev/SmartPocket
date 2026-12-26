# US03 — Lịch sử có bộ lọc

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 2 | 6 | Must | Phạm Anh Dũng | US01, US02, US05 | R1.0 |

Issue [#24](https://github.com/phamdungx1303-dev/SmartPocket/issues/24) · T017–T020

## User Story
Là sinh viên, tôi muốn lọc lịch sử theo khoảng ngày và danh mục để xem lại thu chi.

## Acceptance Criteria
- [ ] AC01. Chỉ giao dịch của mình, mới nhất trước.
- [ ] AC02. Lọc khoảng ngày bao gồm biên và danh mục, kết hợp đúng.
- [ ] AC03. Ngày đảo ngược báo lỗi, kết quả rỗng có thông báo.

## Thiết kế kỹ thuật
GET `/Transactions/History` yêu cầu đăng nhập. Các tham số `FromDate`, `ToDate` (yyyy-MM-dd) và `CategoryId` đều tùy chọn. Khi có nhiều điều kiện, giao dịch phải thỏa tất cả. Cả hai ngày biên đều được tính. Ngày không hợp lệ, khoảng đảo ngược hoặc danh mục ngoài quyền hiển thị lỗi tại trường tương ứng.

Truy vấn chỉ đọc theo UserId từ principal, dùng `AsNoTracking` và lấy ngày, loại, tên danh mục, số tiền và ghi chú. Sắp xếp ngày giảm dần, rồi ID giảm dần cho các giao dịch cùng ngày. Không thay đổi schema.

Dữ liệu và ràng buộc trong [ERD](../data/erd.md), [data dictionary](../data/dictionary.md) và [kiến trúc](../architecture/system.md).

## UI
Chọn **Lịch sử** sau khi đăng nhập. Lọc theo một hoặc cả hai mốc ngày và danh mục. **Xóa bộ lọc** trở về danh sách đầy đủ. Mỗi dòng hiển thị ngày, danh mục, ghi chú nếu có, loại thu/chi và số tiền VND. Giao diện áp dụng [Design System](../ux/design-system.md).

## Kết quả kiểm thử local

Ngày 26/12/2026, `dotnet test SmartPocket.slnx -c Release --no-restore --logger "trx;LogFileName=US03-local.trx"` đạt 70/70, gồm 9 trường hợp trong `HistoryTests`. SQLite riêng, bản publish Release và Chrome ở 375px, 1280px. Lưu TRX và 8 ảnh `US03-*.png` trong `tests/SmartPocket.Tests/TestResults/`.

### TC-US03-01 — Integration (AC01–02)
- Given: u1 có giao dịch 01/12, 15/12, 31/12; u2 có giao dịch tương tự.
- When: Filter 01–31/12 + Food.
- Then: Đúng biên bao gồm, đúng category, không có u2; mới nhất trước.
- Kết quả đạt. Hai tài khoản có danh mục cùng tên. Lọc đúng hai biên, loại giao dịch ngoài khoảng và ngoài danh mục, không lộ dữ liệu u2. Các giao dịch cùng ngày giữ thứ tự ID giảm dần. Chrome hiển thị đúng 31, 15, 01/12 sau F5.

### TC-US03-02 — Negative (AC03)
- Given: Từ 31/12 đến 01/12; tháng rỗng.
- When: Lọc hai trường hợp.
- Then: Báo khoảng ngày sai; tháng rỗng hiển thị empty state.
- Kết quả đạt. Hiển thị lỗi khi đảo ngày, thông báo khi tháng trống. Kiểm tra thêm lọc một biên, ngày sai, ID danh mục không hợp lệ, khách chưa đăng nhập và mã hóa HTML. Chrome kiểm tra xóa bộ lọc, không có lỗi console hoặc tràn ngang.

## Ngoài phạm vi
Không sửa/xóa, không xuất CSV.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
