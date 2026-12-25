# Quy trình Scrum & Git — SmartPocket

| Sprint | Ngày tương đối | Goal | SP |
| --- | --- | --- | ---: |
| 1 | 1–3 | Foundation, danh mục, thu/chi | 15 |
| 2 | 4–6 | Lịch sử và ngân sách | 20 |
| 3 | 7–8 | Sửa/xóa, cảnh báo | 17 |
| 4 | 9–10 | Dashboard biểu đồ | 20 |
| 5 | 11–12 | Tiết kiệm, R1.0 nếu đạt | 18 |
| 6 | 13–14 | CSV, regression, R1.1 nếu đạt | 7 |

14 US = 97 SP. Không tính SP cho TECH. Ngày lịch chưa chốt. PO Phạm Anh Dũng (@phamdungx1303-dev), SM Đặng Quang Anh (@dangquanganh-0909); cả hai trực tiếp code và review chéo. Daily async 21:00 Done/Next/Blocker, commit có ý nghĩa trước 22:00 nếu đã chốt lịch. Planning 20 phút; Review demo 20 phút, Retro 10 phút với owner/due.

## DoR
- Có ID, AC testable, priority, owner, SP, task ≤4 giờ nếu US >5 SP, dependency/capacity/risk đã chốt.
- Đọc spec và Issue, không code khi còn mâu thuẫn hoặc dependency thiếu.
## DoD
- 100% AC áp dụng có minh chứng, build/test/smoke thật, no console errors / HTTP 500.
- Test logic và SQLite cách ly, ownership/CSRF/validation; UAT desktop + 375px nếu UI; ghi lỗi còn lại, không Critical/High vượt ngưỡng.
- PR có mã task, review chéo ≥1, CI xanh, merge theo luồng develop và nghiệm thu PO; cập nhật docs và kế hoạch.
- Chỉ đóng theo evidence, không coi merge là acceptance. Ghi AI hỗ trợ, actual hours và day thực tế, không tự bịa.
## Git
Work branch từ develop mới nhất → PR tới develop → peer review + green → merge bởi thành viên → Sprint Review → PR develop tới main. Không push trực tiếp main/develop, force push hoặc tự approve. Dùng Refs #n ở PR develop, Closes #n với PR main chỉ nếu đủ DoD. Status label một trong to do, in progress, blocked, in review, done; In Review tính Doing.
## Minh chứng
PR, Actions/TRX, test case ID/AC, ảnh demo, PO quyết định, Sprint Review/Retro và defect log. Workbook Task Board / Product Backlog / Sprint Tracking / Evidence / RAID Retro là bảng kế hoạch/actual; chỉ cập nhật dữ liệu thật.
