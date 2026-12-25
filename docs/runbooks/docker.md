# Container & secret scanning

## Docker local (Docker Desktop / Compose v2)
Từ thư mục gốc, chạy:

    docker compose -f ci-cd/docker/docker-compose.yml up --build -d
    docker compose -f ci-cd/docker/docker-compose.yml ps
    curl.exe -f http://localhost:5080/health

Linux/macOS dùng curl thay curl.exe. Mở http://localhost:5080/ để xem ứng dụng. 
Dừng với:

    docker compose -f ci-cd/docker/docker-compose.yml down

Không thêm -v nếu cần giữ dữ liệu. Container chạy non-root, dùng .NET 10 multi-stage và volume /data. ConnectionStrings__DefaultConnection là hợp đồng được đề xuất cho S1-02; hiện chưa khẳng định DbContext hay migration SQLite đã triển khai. Smoke test kiểm tra volume ghi được và tồn tại sau recreate, không phải test lưu giao dịch thực.

## CI/CD
PR vào develop/main chạy CI cũ, Docker smoke và Gitleaks. Workflow download Gitleaks bản cố định, kiểm checksum, redact kết quả. PR quét commit trong khoảng từ merge-base đến HEAD; push/tag/manual quét lịch sử có sẵn. Secret thật phải thu hồi/rotate ngay; không chỉ xoá dòng code. Không dùng secret giả trên nhánh thật để thử.

Delivery chỉ tạo publish artifact trên main hoặc tag v* khi cả ba job pass; chưa có registry / hosting / production deployment. Compose chỉ bind localhost; triển khai thật cần TLS, backup, persistent storage và Data Protection keys cho Identity khi auth được thực hiện.

## Minh chứng
Lấy link Actions, log smoke và kết quả Gitleaks; không đánh dấu Done khi chưa có run xanh.
