# Deploy AppEngApi lên Windows Server (IIS + PostgreSQL)

Mô hình: **một VPS Windows Server** chạy IIS (ASP.NET Core in-process) và PostgreSQL 18 (chỉ nghe localhost).
App điện thoại gọi API qua HTTPS (chứng chỉ Let's Encrypt bằng win-acme).

```
Điện thoại ── HTTPS 443 ──▶ IIS (win-acme TLS) ──▶ AppEngApi (.NET 10) ──▶ PostgreSQL 18 (localhost:5432)
                                                            Task Scheduler: pg_dump hằng ngày
```

## 0. Chuẩn bị (một lần)

| Việc | Ghi chú |
|---|---|
| Tên miền | Trỏ một subdomain (ví dụ `api.example.com`) về IP của VPS — win-acme cần tên miền để cấp chứng chỉ |
| IIS | Server Manager → Add Roles → Web Server (IIS) |
| ASP.NET Core 10 **Hosting Bundle** | Tải tại trang .NET 10 của Microsoft (mục "Hosting Bundle"). Cài xong chạy `iisreset` |
| PostgreSQL 18 | `winget install PostgreSQL.PostgreSQL.18` (hoặc bộ cài EDB). Giữ cổng 5432, **không mở cổng này ra Internet** |
| win-acme | https://www.win-acme.com — dùng để lấy và tự gia hạn chứng chỉ HTTPS cho site IIS |
| Firewall | Chỉ mở 80 (win-acme xác thực) và 443 |

## 1. Database

Chạy bằng tài khoản `postgres`:

```sql
CREATE ROLE appeng LOGIN CREATEDB PASSWORD '<mật-khẩu-mạnh>';
CREATE DATABASE "AppEngDb" OWNER appeng;
```

Kiểm tra `postgresql.conf` có `listen_addresses = 'localhost'`.

## 2. Đóng gói (trên máy dev)

```powershell
cd D:\AppEngApi
.\deploy\windows\publish.ps1
```

Kết quả nằm trong `out\`: `publish\` (API) và `efbundle.exe` (áp migration). Copy cả thư mục `out` lên server.

## 3. Cấu hình bí mật (trên server)

**Không** ghi mật khẩu/khoá vào `appsettings.json`. Đặt bằng biến môi trường của app pool
(IIS Manager → Configuration Editor → `system.applicationHost/applicationPools` → app pool → `environmentVariables`)
hoặc thêm vào `web.config` của site (file này chỉ nằm trên server, không commit):

| Biến môi trường | Giá trị |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__AppEngDb` | `Host=localhost;Port=5432;Database=AppEngDb;Username=appeng;Password=<mật-khẩu>` |
| `Jwt__SigningKey` | Chuỗi ngẫu nhiên ≥ 32 byte. Tạo bằng PowerShell: `$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)` |
| `Registration__InviteCode` | Mã mời gửi cho người dùng. Để trống ⇒ **đóng đăng ký** |
| `Bootstrap__AdminEmail` | Email sẽ được cấp quyền Administrator (xem bước 6) |
| `Language__Translation__GoogleApiKey` | API key Google Cloud Translation (xem dưới). Thiếu key ⇒ chức năng dịch báo 503, tra từ vẫn có dữ liệu từ điển |

**Google Cloud Translation:** Google Cloud Console → tạo project → bật *Cloud Translation API* → gắn billing
(có hạn mức miễn phí hằng tháng) → *APIs & Services → Credentials → Create API key* → **Restrict key**:
chỉ cho *Cloud Translation API* và chỉ IP public của VPS. Nên đặt thêm cảnh báo ngân sách (Budget alert) cho project.

Đổi nhà cung cấp không cần sửa code, chỉ đổi biến môi trường:

| Biến | Giá trị |
|---|---|
| `Language__Translation__Provider` | `Google` (mặc định) · `MyMemory` (miễn phí, không cần key, hạn mức thấp) · `None` (tắt) |
| `Language__Grammar__BaseUrl` | Mặc định API công khai LanguageTool (~20 request/phút). Tự host LanguageTool trên server (Java) rồi trỏ tới `http://localhost:8081/v2/` để bỏ giới hạn |
| `Language__RequestsPerMinute` | Giới hạn mỗi user cho các API tra từ / dịch / ngữ pháp / bài tập (mặc định 30) |

Đổi `Jwt__SigningKey` sẽ đăng xuất mọi người (access token cũ hết hiệu lực; refresh token vẫn dùng được để lấy token mới).

## 4. Áp migration

```powershell
cd <thư-mục-out>
.\efbundle.exe --connection "Host=localhost;Port=5432;Database=AppEngDb;Username=appeng;Password=<mật-khẩu>"
```

Chạy lại lệnh này **mỗi lần deploy phiên bản mới** (chỉ áp migration còn thiếu, không xoá dữ liệu).
Ở Production, API **không** tự chạy migration khi khởi động; nó chỉ đồng bộ role/permission.

## 5. Site IIS

1. Copy `out\publish\*` vào `C:\inetpub\appeng-api`.
2. IIS Manager → Application Pools → Add: tên `AppEngApi`, **.NET CLR version: No Managed Code**.
3. Sites → Add Website: physical path `C:\inetpub\appeng-api`, app pool `AppEngApi`, binding `http` cổng 80 với host name là tên miền.
4. Chạy win-acme → chọn site vừa tạo → tạo binding HTTPS 443 và tác vụ tự gia hạn.
5. Mở `https://<tên-miền>/scalar` để kiểm tra (tài liệu API).

Cập nhật phiên bản: dừng app pool → copy đè `publish\` → chạy `efbundle.exe` → bật lại app pool.

## 6. Tài khoản admin đầu tiên

Production không tạo sẵn tài khoản admin. Cách tạo:

1. Đặt `Registration__InviteCode` và `Bootstrap__AdminEmail=<email-của-bạn>`, khởi động lại app pool.
2. Đăng ký tài khoản bằng email đó trên app (nhập mã mời).
3. Khởi động lại app pool: lúc khởi động, nếu hệ thống **chưa có Administrator** thì user có email trên được cấp role Administrator.
4. Có thể xoá `Bootstrap__AdminEmail` sau khi xong (đã có admin thì biến này bị bỏ qua).

## 7. Sao lưu

- Tạo file `%APPDATA%\postgresql\pgpass.conf` cho tài khoản chạy task: `localhost:5432:AppEngDb:appeng:<mật-khẩu>`.
- Task Scheduler → Create Task → chạy hằng ngày lúc 02:00:
  `powershell.exe -ExecutionPolicy Bypass -File C:\inetpub\appeng-deploy\backup-db.ps1 -BackupDir D:\Backups\AppEng -KeepDays 14`
- **Copy thư mục backup ra ngoài VPS** (OneDrive / máy khác) — backup nằm cùng ổ với DB thì không cứu được khi hỏng máy.
- Thử khôi phục định kỳ: `restore-db.ps1 -File <file.dump>` (dừng site trước).

## 8. Build app điện thoại trỏ tới server

```powershell
cd D:\AppEng
flutter build apk --release -t lib/main_prod.dart --dart-define=API_BASE_URL=https://<tên-miền>
```

Bản release bắt buộc HTTPS (HTTP thường chỉ được phép ở bản debug).

## Kiểm tra nhanh sau deploy

- [ ] `https://<tên-miền>/scalar` mở được, chứng chỉ hợp lệ
- [ ] Đăng ký không có mã mời → bị từ chối; có mã mời → thành công
- [ ] Đăng nhập trên app, thêm từ, ôn một thẻ
- [ ] Cổng 5432 **không** truy cập được từ ngoài (`Test-NetConnection <ip> -Port 5432` từ máy khác ⇒ False)
- [ ] Task backup chạy được và file `.dump` xuất hiện
