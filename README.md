# AppEngApi — Backend app học từ vựng tiếng Anh

Web API cho app [AppEng](https://github.com/tuananh99a7v/AppEng) (Flutter): kho từ riêng từng người, lịch ôn SM-2,
thống kê / streak, tra từ điển, dịch, kiểm tra ngữ pháp và bài tập thực hành. Đăng nhập JWT Bearer, phân quyền Role/Permission.

Khởi tạo từ [Clean.Architecture.Solution.Template](https://github.com/jasontaylordev/CleanArchitecture) 11.0.0 (Web API only, PostgreSQL),
đã thay MediatR/AutoMapper bằng thư viện miễn phí và bỏ phần Todo mẫu.

> Quyết định đã chốt, bẫy kỹ thuật và môi trường: [docs/project-notes.md](docs/project-notes.md). Hướng dẫn cho Claude / agent: [CLAUDE.md](CLAUDE.md), [AGENTS.md](AGENTS.md).

## Tech stack

- **.NET 10**, ASP.NET Core minimal API (endpoint groups), OpenAPI + Scalar (`/scalar`)
- **PostgreSQL 18** (cài native, không cần Docker) + **EF Core 10** / Npgsql, migrations (`dotnet-ef` trong tool manifest), extension `pg_trgm`
- **Mediator** 3 (martinothamar, source generator) — pipeline: logging, validation, authorization, xử lý lỗi, đo hiệu năng
- **Riok.Mapperly** (mapping sinh code lúc build), **FluentValidation**
- **ASP.NET Core Identity** + JWT HS256 (`JsonWebTokenHandler`)
- **Microsoft.Extensions.Http.Resilience** cho các HttpClient gọi dịch vụ ngoài; rate limiter có sẵn của ASP.NET Core
- Test: NUnit, Shouldly, Moq

## Kiến trúc

```
src/
├── Domain/           # Entity (Word, ReviewCard, ReviewLog, Tag, UserSettings...), enum, hằng số Roles/Permissions,
│                     # Scheduling (SM-2, StudyCalendar), Language (WordForms, TextSimilarity), TextNormalizer
├── Application/      # Use case theo feature (command/query + validator + handler), interface do Application sở hữu
│   ├── Auth/ RoleManagement/ UserManagement/
│   ├── Words/ Tags/ Reviews/ Stats/ Settings/ Study/
│   ├── Language/     # tra từ, dịch, ngữ pháp
│   └── Practice/     # bài tập + chấm điểm
├── Infrastructure/   # EF Core (DbContext, cấu hình, migrations, interceptor), Identity/JWT/quyền,
│                     # Language/ (Free Dictionary, Google, MyMemory, LanguageTool, cache)
├── Web/              # Endpoints/, ProblemDetails, rate limit, composition root
├── ServiceDefaults/  # OpenTelemetry, health check, resilience mặc định
└── AppHost/          # Aspire (không dùng khi chạy native — xem bên dưới)
tests/                # Domain.UnitTests, Application.UnitTests, Application.FunctionalTests, Infrastructure.IntegrationTests
deploy/windows/       # script đóng gói / sao lưu + hướng dẫn deploy Windows Server
docs/                 # vocabulary-mvp.md (thiết kế chi tiết), decisions/ (ADR)
```

Phụ thuộc chỉ hướng vào trong: Web → Infrastructure → Application → Domain. Quy ước chi tiết cho người / agent sửa code: [AGENTS.md](AGENTS.md).

## Các điểm thiết kế chính

- **Dữ liệu riêng từng người**: mọi bảng từ vựng có `UserId`, global query filter theo user đang đăng nhập (kể cả admin chỉ thấy từ của mình);
  interceptor tự gán `UserId` khi thêm.
- **Lịch ôn SM-2** (biến thể 4 nút của Anki) trong `Domain/Scheduling`; "ngày học" bắt đầu lúc 04:00 giờ Việt Nam (chỉnh trong cài đặt).
  Lượt ôn idempotent theo `clientReviewId`. Lý do chọn SM-2: [ADR-004](docs/decisions/ADR-004-SM2-For-MVP-Scheduling.md).
- **Tìm kiếm không dấu**: cột `SearchText` đã bỏ dấu + index GIN `pg_trgm`.
- **Auth**: access token JWT ngắn hạn + refresh token xoay vòng (lưu hash SHA-256, phát hiện dùng lại token cũ ⇒ thu hồi cả họ token).
  Đăng ký bằng mã mời; admin đầu tiên trên production cấp qua `Bootstrap:AdminEmail`.
- **Phân quyền Role/Permission**: permission lưu trong `AspNetRoleClaims`, cache trong bộ nhớ; code chỉ kiểm tra permission.
  **Administrator vượt qua mọi kiểm tra.**

  | Role | Permission mặc định |
  |---|---|
  | Administrator | tất cả |
  | ContentEditor, Learner | `Vocabulary.View/Create/Update/Delete`, `Language.Use` |

  Danh mục đầy đủ (11): `Users.View`, `Users.ManageRoles`, `Roles.View/Create/Update/Delete`, `Vocabulary.*`, `Language.Use` —
  nguồn duy nhất là `Domain/Constants/Permissions.cs`, tự đồng bộ khi khởi động.
- **Dịch vụ ngoài thay được qua cấu hình** (interface ở Application, cài đặt ở Infrastructure):

  | Interface | Nhà cung cấp |
  |---|---|
  | `IDictionaryProvider` | Free Dictionary (dictionaryapi.dev, miễn phí) |
  | `ITranslationProvider` | Google Cloud Translation (production), MyMemory (dev, miễn phí) |
  | `IGrammarChecker` | LanguageTool (API công khai hoặc tự host) |

  Kết quả tra từ / dịch được cache trong bảng `LookupCache` (30 ngày). Dịch vụ lỗi / hết hạn mức / chưa cấu hình ⇒ 503 (không retry khi bị 429,
  tối đa 12 giây); mỗi user tối đa 30 request/phút cho nhóm API này ⇒ 429.
- **Lỗi** trả ProblemDetails: 400 (validation / JSON sai), 401, 403, 404, 409 (trùng từ), 429, 503. Lỗi nghiệp vụ dự kiến log mức Information,
  lỗi dịch vụ ngoài mức Warning, chỉ lỗi bất ngờ mới là Error.

## API

Tài liệu tương tác: `http://localhost:5190/scalar`. Enum trong JSON / query string dạng camelCase. Ví dụ request: `src/Web/Web.http`.

| Nhóm | Endpoint |
|---|---|
| Auth | `POST /api/Auth/register` · `login` · `refresh` · `logout` · `logout-all`, `GET /api/Auth/me` |
| Quản trị | `/api/Users`, `/api/Roles`, `/api/Permissions` |
| Từ vựng | `/api/Words` (CRUD, tìm kiếm, lọc, phân trang, `POST {id}/reset`), `/api/Tags` |
| Ôn tập | `GET /api/Reviews/queue`, `POST /api/Reviews` |
| Tiến độ | `GET /api/Stats/summary`, `GET /api/Stats/daily`, `GET/PUT /api/Settings` |
| Ngôn ngữ | `GET /api/Language/lookup?term=`, `POST /api/Language/translate`, `POST /api/Language/grammar` |
| Bài tập | `GET /api/Practice/exercises?type=cloze\|sentence\|translation`, `POST /api/Practice/sentence/check`, `POST /api/Practice/translation/check` |

Chi tiết tham số, thuật toán và cách chấm điểm: [docs/vocabulary-mvp.md](docs/vocabulary-mvp.md).

## Chạy trên máy dev

Yêu cầu: .NET SDK 10, PostgreSQL 18 đang chạy ở `localhost:5432`.

```powershell
# 1. Database + user (một lần)
psql -U postgres -c "CREATE ROLE appeng LOGIN PASSWORD '<mật-khẩu>';" -c "CREATE DATABASE \"AppEngDb\" OWNER appeng;"

# 2. Bí mật (không bao giờ ghi vào appsettings / commit)
cd src/Web
dotnet user-secrets set "ConnectionStrings:AppEngDb" "Host=localhost;Port=5432;Database=AppEngDb;Username=appeng;Password=<mật-khẩu>"
dotnet user-secrets set "Jwt:SigningKey" "<chuỗi ngẫu nhiên ≥ 32 byte>"
dotnet user-secrets set "Registration:InviteCode" "<mã mời>"
# tuỳ chọn: dotnet user-secrets set "Language:Translation:GoogleApiKey" "<key>"   (dev mặc định dùng MyMemory)

# 3. Chạy (Development tự áp migration + seed)
dotnet run --launch-profile http          # http://localhost:5190
```

Môi trường Development seed tài khoản `administrator@localhost` / `Administrator1!` (role Administrator).
Dự án chạy trực tiếp project `Web`, không qua Aspire / Docker (`AppHost` giữ lại từ template nhưng không dùng).

### Migration

```powershell
dotnet tool restore
dotnet ef migrations add <Ten> --project src/Infrastructure --startup-project src/Web --output-dir Data/Migrations
```

Development tự áp migration khi khởi động; production áp bằng EF bundle (xem phần deploy).

## Cấu hình

| Khoá | Ý nghĩa |
|---|---|
| `ConnectionStrings:AppEngDb` | Chuỗi kết nối PostgreSQL (bí mật) |
| `Jwt:SigningKey` | Khoá ký JWT ≥ 32 byte (bí mật); `Jwt:Issuer`, `Jwt:Audience`, `Jwt:AccessTokenMinutes` (15), `Jwt:RefreshTokenDays` (30) |
| `Registration:InviteCode` | Mã mời đăng ký; để trống ⇒ đóng đăng ký |
| `Bootstrap:AdminEmail` | Production: cấp Administrator cho email này nếu chưa có admin nào |
| `Language:Translation:Provider` | `Google` (mặc định) · `MyMemory` · `None`; `Language:Translation:GoogleApiKey` |
| `Language:Dictionary:Provider` | `FreeDictionary` · `None` |
| `Language:Grammar:Provider` / `BaseUrl` | `LanguageTool` · `None`; trỏ tới server LanguageTool tự host để bỏ giới hạn |
| `Language:RequestsPerMinute`, `Language:CacheDays` | Giới hạn mỗi user (30), số ngày cache (30) |

Production đặt bằng biến môi trường, dấu `:` thay bằng `__` (ví dụ `Language__Translation__GoogleApiKey`).

## Kiểm thử

```powershell
dotnet test tests/Domain.UnitTests        # 62 test: SM-2, lịch ngày học, chuẩn hoá tiếng Việt, WordForms, TextSimilarity, permission
dotnet test tests/Application.UnitTests   # 40 test: streak, phân quyền, JWT, log che dữ liệu nhạy cảm, provider (HTTP giả), chấm điểm
```

Script E2E trên API thật + PostgreSQL nằm ở `tests/e2e/` (cách chạy: [docs/project-notes.md](docs/project-notes.md#4-kiểm-thử)): 51 case từ vựng (cách ly dữ liệu giữa user, chống trùng, tìm không dấu,
giới hạn từ mới, review idempotent, streak), 44 case auth / phân quyền, 34 case tra từ / ngữ pháp / bài tập với dịch vụ thật.
`Application.FunctionalTests` và `Infrastructure.IntegrationTests` của template cần Aspire + Docker nên hiện chưa chạy trong quy trình này.

## Deploy

Production: Windows Server + IIS + PostgreSQL native. Hướng dẫn từng bước, script đóng gói (`publish.ps1` tạo EF bundle),
sao lưu / khôi phục DB, cấu hình HTTPS và Google API key: [deploy/windows/README.md](deploy/windows/README.md).
Lý do chọn hosting native: [ADR-005](docs/decisions/ADR-005-Windows-Native-Hosting.md).

## Việc còn mở

- Cache quyền nằm trong RAM — chạy nhiều instance cần cache phân tán.
- Chưa có job dọn refresh token hết hạn và bản ghi `LookupCache` hết hạn.
- Chấm ngữ pháp / bài dịch theo nghĩa (cần bộ chấm dùng AI); LanguageTool bỏ sót một số lỗi (chia động từ theo danh từ chủ ngữ, thiếu mạo từ).
- Nhắc ôn, xuất / nhập CSV, FSRS.
