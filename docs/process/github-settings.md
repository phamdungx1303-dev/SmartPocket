# GitHub governance

## Milestones (6 Sprint trong 14 ngày)
Tạo milestones tại Issues > Milestones. Mốc ngày là ngày tương đối kể từ ngày bắt đầu được nhóm xác nhận; không tự đặt ngày lịch khi chưa có xác nhận.

| Milestone | Ngày | US | SP |
| --- | --- | --- | ---: |
| Sprint 1 | 1–2 | US05, US01, US02 | 15 |
| Sprint 2 | 3–4 | US03, US06, US07 | 20 |
| Sprint 3 | 5–7 | US04, US08 | 17 |
| Sprint 4 | 8–9 | US09, US10 | 20 |
| Sprint 5 | 10–12 | US12, US13, US14 | 18 |
| Sprint 6 | 13–14 | US11 | 7 |

Sprint 1: gán các issue #1–#8 vào milestone; không đổi trạng thái issue nếu chưa xác minh DoD. Các Sprint sau gán theo mã US khi tạo issue. Tổng 97 SP; công việc kỹ thuật không cộng vào SP nghiệp vụ.

## Branch protection / ruleset
Chủ repository vào Settings > Rules > Rulesets (hoặc Branches > Branch protection rules), tạo quy tắc cho develop và main:
- Require pull request, tối thiểu 1 approval từ thành viên khác.
- Dismiss stale approvals; require conversation resolution.
- Restrict deletion, block force push.
- Require status checks đã xuất hiện ở Actions. Bắt đầu với CI - Restore, Build, Test; sau khi workflow Docker và secret scan chạy thành công, thêm đúng tên check tương ứng.
- Không cho phép tự merge mà không có review; kiểm soát danh sách bypass.
- CODEOWNERS gán cả hai thành viên; nếu bật Require review from Code Owners, vẫn chỉ cần một người đủ điều kiện khác tác giả.
- develop nhận PR công việc, main chỉ nhận release PR từ develop; kiểm tra thủ công nguồn PR khi ruleset không hỗ trợ ràng buộc này.

## Kiểm tra
Xác nhận rule Active, đúng hai nhánh, kiểm tra PR với check xanh nhưng thiếu approval vẫn bị chặn. Không tuyên bố đã bảo vệ nhánh chỉ vì file CODEOWNERS tồn tại.
Không thay đổi lịch sử Git; không tự approve/merge.
