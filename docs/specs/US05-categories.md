# US05 — Danh mục tùy chỉnh

**Nguồn:** SmartPocket Project Plan v2 — Product Backlog và Test Plan. Đây là đặc tả thiết kế, chưa phải minh chứng hoàn thành.

| Sprint | SP | Priority | Owner | Phụ thuộc | Release |
| --- | ---: | --- | --- | --- | --- |
| 1 | 4 | Must | Đặng Quang Anh | TECH nền tảng | R1.0 |

Issue: [#5](https://github.com/phamdungx1303-dev/SmartPocket/issues/5)

## User Story
Là sinh viên, tôi muốn tạo danh mục có màu và biểu tượng để phân loại thu chi.

## Acceptance Criteria
- [ ] AC01. Tên bắt buộc, duy nhất theo người dùng và loại; màu/icon thuộc preset.
- [ ] AC02. Lưu danh mục và hiển thị ngay trong ô chọn giao dịch sau F5.
- [ ] AC03. Từ chối truy cập danh mục người khác và preset không hợp lệ.

## Thiết kế kỹ thuật
Category unique theo owner/type/name, preset icon/color, kiểm tra cả server và DB.

Dữ liệu và ràng buộc: [ERD](../data/erd.md), [data dictionary](../data/dictionary.md). MVC/Razor; route/action cụ thể là contract của PR thực thi, không tuyên bố endpoint đã tồn tại. Tất cả truy cập dữ liệu theo UserId xác định server; thay đổi dữ liệu có CSRF. Xem [kiến trúc](../architecture/system.md).

## UI
Form/list danh mục thu/chi; chọn icon/màu preset; category mới hiện dropdown sau reload. Áp dụng [Design System](../ux/design-system.md), kiểm tra desktop và mobile 375px nếu có UI.

## Case kiểm thử (chưa chạy)
### TC-US05-01 — Integration (AC01–02)
- Given: u1 chưa có category Food; chọn icon/color preset.
- When: Tạo Food rồi F5.
- Then: Food xuất hiện ở dropdown và 1 bản ghi sở hữu u1.
- Kết quả: Not Run.

### TC-US05-02 — Unit + Int (AC01,03)
- Given: u1 có Food; icon sai hoặc category u2.
- When: Tạo trùng hoặc tamper ID.
- Then: Từ chối, không ghi trùng hay dữ liệu ngoài quyền.
- Kết quả: Not Run.

## Ngoài phạm vi
Không thêm chức năng quản trị hoặc xóa danh mục có lịch sử nếu chưa có AC.

## Nghiệm thu
Đối chiếu từng AC, chạy test phù hợp, lưu PR/CI/TRX/demo, peer review và PO acceptance theo [DoD](../process/scrum.md). Chưa có evidence thì không đánh Done.
