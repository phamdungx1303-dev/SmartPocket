# Design System — SmartPocket (đề xuất duyệt)

Mục tiêu: sinh viên nhập thu/chi nhanh, đọc tiền và tình trạng ngân sách dễ hiểu. Thiết kế original với nền sáng, emerald cho hành động, màu semantic có chữ/icon, số tiền dễ quét. Không clone giao diện StudyFlow.

## Foundation
- Tokens định nghĩa trong [tokens.json](../../design-system/smartpocket/tokens.json) và [tokens.css](../../design-system/smartpocket/tokens.css). Font system ưu tiên hỗ trợ tiếng Việt, tabular numerals cho VND.
- Lưới spacing 4/8/12/16/24/32, radius 8–16, focus 3px, contrast chữ/controls dễ đọc; không chỉ dựa màu cho status.
- Desktop ≥1024: sidebar, main content tối đa 1200px; 375px: nav gọn, một cột và bảng chuyển list/scroll có chủ đích. Không ẩn hành động quan trọng. Thiết kế responsive Razor/Bootstrap.
- Số tiền VND format nhất quán, không làm tròn gây sai nghiệp vụ. Form có label, input mode số phù hợp, summary và field errors, thông báo thành công/lỗi; button có disabled/loading khi xử lý, keyboard focus, empty states.

## Thành phần
| Component | Áp dụng |
| --- | --- |
| Navigation | Dashboard, Giao dịch, Danh mục, Ngân sách, Tiết kiệm |
| Money summary | Tổng thu/chi, số còn lại chỉ khi định nghĩa đủ |
| Transaction form/list | Income/Expense text, category, date, note, amount, action |
| Category selector | Preset icon + màu, loại thu/chi |
| Budget progress | đã chi/hạn mức/còn lại/%; cảnh báo near/exceeded có text |
| Chart | pie, bar; legend, VND, empty state, bảng/tóm tắt phụ |
| Savings goal | target, deadline, contribution, actual %, progress giới hạn 100 |
| Feedback | alert, field errors, confirmation, empty/loading |

[Preview HTML](../../design-system/smartpocket/preview.html) là prototype tĩnh với số liệu giả, không phải ứng dụng chạy hoặc evidence AC. Nhóm chốt design trước khi sửa shared layout. Không thêm CSS/JS framework hoặc chức năng ngoài User Story; kiểm tra browser desktop 1024+ và 375px.
