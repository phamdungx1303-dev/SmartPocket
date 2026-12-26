# Sprint 1 — Kết quả kiểm thử và nội dung Review

[Issue #8](https://github.com/phamdungx1303-dev/SmartPocket/issues/8) · S1-05 / T016 · Phạm Anh Dũng · Review Đặng Quang Anh

## Bản tích hợp

Kiểm tra ngày 26/12/2026 trên [develop tại 98a131d](https://github.com/phamdungx1303-dev/SmartPocket/commit/98a131d). Ba PR đã có phê duyệt chéo và đã merge. Các lượt Actions dưới đây chạy trên commit của từng PR.

| Phạm vi | PR | GitHub Actions |
| --- | --- | --- |
| US05 · Danh mục | [#19](https://github.com/phamdungx1303-dev/SmartPocket/pull/19) | [Run 51880993983](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51880993983) |
| US01 · Ghi chi | [#20](https://github.com/phamdungx1303-dev/SmartPocket/pull/20) | [Run 51882454817](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51882454817) |
| US02 · Ghi thu | [#21](https://github.com/phamdungx1303-dev/SmartPocket/pull/21) | [Run 51884720454](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51884720454) · [TRX và smoke](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51884720454/artifacts/17887665450) |

Cả ba lượt đều đạt build/test, Docker smoke và Gitleaks. Trên bản tích hợp local, restore và publish Release thành công. Build có 0 lỗi, 0 cảnh báo. SQLite mới áp dụng lần lượt InitialCreate, AddIdentity, AddCategories và AddTransactions. US02 dùng chung bảng Transactions.

## Hồi quy

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx -c Release --no-restore
dotnet test SmartPocket.slnx -c Release --no-build --no-restore --logger "trx;LogFileName=T016-regression.trx"
```

Kết quả local 61/61 đạt, 0 lỗi, 0 bỏ qua. Gồm 3 test trang chủ, 7 test SQLite, 9 test tài khoản, 16 test danh mục, 13 test ghi chi và 13 test ghi thu. Bộ test dùng database riêng. AI hỗ trợ chạy test, kiểm tra Chrome và tổng hợp kết quả.

| Tiêu chí | Case | Kết quả kiểm tra kỹ thuật |
| --- | --- | --- |
| [US05](../specs/US05-categories.md) AC01–02 | TC-US05-01 | Đạt. Lưu Food với preset hợp lệ, tải lại thấy đúng danh mục trong ô chọn khoản chi. |
| US05 AC01, AC03 | TC-US05-02 | Đạt. Từ chối tên trùng, preset sai và truy cập danh mục của tài khoản khác. |
| [US01](../specs/US01-expense.md) AC01–04 | TC-US01-01 | Đạt phần tự động. Lưu đúng một khoản 45.000 VND, còn sau F5. Chờ đo thao tác thủ công. |
| US01 AC03 | TC-US01-02, TC-US01-03 | Đạt. Từ chối số 0, số âm, chữ, trường trống, ngày sai và thiếu danh mục. |
| US01 AC02, AC04 | TC-US01-04 | Đạt. Ghi chú tiếng Việt hiển thị đúng, HTML được mã hóa, ghi chú trống hợp lệ. |
| US01 AC03 | TC-US01-05 | Đạt. Từ chối ID không tồn tại, danh mục khác chủ và danh mục thu. |
| [US02](../specs/US02-income.md) AC01–03 | TC-US02-01 | Đạt. Salary tăng tổng thu 2.000.000 VND, tổng chi giữ nguyên. F5 không ghi thêm. |
| US02 AC01 | TC-US02-02 | Đạt. Dữ liệu sai và danh mục ngoài quyền bị từ chối. |

## Demo hai tài khoản

Chrome tự động trên bản publish, hai phiên độc lập. Đăng ký, đăng xuất, đăng nhập lại, tạo danh mục thu và chi, ghi giao dịch ngày 24/12/2026 rồi tải lại từng trang.

| Màn hình | Danh mục chi / thu | Tổng chi | Tổng thu | Thời gian ghi chi tự động |
| --- | --- | ---: | ---: | ---: |
| 375px | Food / Salary | 45.000 ₫ | 2.000.000 ₫ | 0,263 giây |
| 1280px | Đi lại / Học bổng | 80.000 ₫ | 500.000 ₫ | 0,268 giây |

Mỗi tài khoản chỉ thấy danh mục của mình. Bốn lần mở trang xác nhận của tài khoản kia đều trả HTTP 404. Không phát hiện tràn ngang, lỗi console hoặc HTTP 500 trong các luồng demo. Test hồi quy ngày 31/12/9999 của US02 cũng đạt.

Minh chứng local trong `tests/SmartPocket.Tests/TestResults/` gồm `T016-regression.trx`, `T016-smoke.json` và sáu ảnh `T016-{categories,Expense,Income}-{375,1280}.png`.

## Sprint Review và Retro

- PO cần đo thủ công TC-US01-01 trên desktop và 375px, xác nhận mục tiêu ≤15 giây và ghi quyết định riêng cho US05, US01, US02. Chưa ghi Accepted SP hoặc ngày nghiệm thu.
- T016 cần PR và review chéo. Sau Review, ghi giờ thực tế, ngày hoàn thành và minh chứng vào Task Board, Product Backlog, Sprint 1 Tracking, Evidence và Release Plan. Chưa tìm thấy workbook của nhóm trên Drive.
- Đề xuất Retro để nhóm chốt. Giữ kiểm thử hai tài khoản. Bổ sung kiểm tra biên ngày cuối tháng vào checklist review truy vấn theo tháng. Đề xuất Dũng phụ trách trước Day 4, khi bắt đầu Sprint 2.
