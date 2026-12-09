# Ghi chú dự án AppEngApi — quyết định, bẫy kỹ thuật, môi trường

"Trí nhớ" phía backend: vì sao hệ thống như vậy và những bẫy đã gặp. Quyết định sản phẩm chung (người dùng, phạm vi, lịch sử)
nằm ở [AppEng/docs/project-notes.md](https://github.com/tuananh99a7v/AppEng/blob/main/docs/project-notes.md).
Thiết kế chi tiết: [vocabulary-mvp.md](vocabulary-mvp.md). ADR: [decisions/](decisions/README.md).

## 1. Quyết định đã chốt với chủ dự án

- Template Clean Architecture của Jason Taylor (11.0.0, Web API only, PostgreSQL) — yêu cầu "project mẫu ngon, đảm bảo Clean Architecture".
- **Chỉ thư viện miễn phí**: Mediator (martinothamar) + Riok.Mapperly thay MediatR / AutoMapper. **Không đưa lại MediatR ≥ 13 / AutoMapper ≥ 15** (license thương mại).
- EF Core **migrations** (không `EnsureCreated`). Git từ đầu.
- JWT **Bearer** + refresh token. Phân quyền **User → Role → Permission**; code chỉ kiểm tra permission.
- **Administrator là quyền cao nhất, vượt qua mọi role/policy/permission**: không sửa/xoá được role này, luôn còn ít nhất 1 admin,
  chỉ admin cấp/gỡ Administrator; người không phải admin chỉ cấp được permission mình đang có.
  Không gán permission trực tiếp cho user; chưa có phân quyền theo phạm vi dữ liệu (chủ dự án đồng ý hoãn).
- Mỗi người một kho từ riêng — admin cũng không xem được từ của người khác (global query filter theo `UserId`).
- Learner được đủ `Vocabulary.*` (tự quản lý kho của mình) và `Language.Use`.
- Production: Windows Server + IIS + PostgreSQL native, không Docker ([ADR-005](decisions/ADR-005-Windows-Native-Hosting.md)).
- Dịch vụ ngôn ngữ "Free + Google", **thay nhà cung cấp chỉ bằng cấu hình** — interface ở Application, cài đặt ở `Infrastructure/Language`.
  Dev dùng MyMemory (`appsettings.Development.json`) vì chưa có Google API key.

Khác với plan ban đầu (đã báo chủ dự án): nút "Quên" chỉ trừ hệ số dễ (EF) với thẻ đã tốt nghiệp, thẻ đang học lần đầu thì không (giống Anki).

## 2. Bẫy kỹ thuật đã gặp (đọc trước khi sửa code)

**Mediator 3**
- Phải đặt `ServiceLifetime.Scoped` (mặc định Singleton, handler dùng DbContext sẽ lỗi).
- Handler trả `ValueTask<T>`; lệnh không trả gì dùng `ValueTask<Unit>` + `return Unit.Value`.
- Pipeline behavior đăng ký qua `options.PipelineBehaviors` — thứ tự trong mảng = từ ngoài vào trong.

**Mapperly**: `RequiredMappingStrategy.Target`; projection `IQueryable` qua mapper tĩnh.

**EF Core**
- Không ignore `PendingModelChangesWarning` ⇒ quên tạo migration sẽ lỗi ngay khi khởi động (cố ý).
- Tạo migration: `dotnet tool run dotnet-ef migrations add <Ten> -p src/Infrastructure -s src/Web -o Data/Migrations`.
- Dữ liệu cấp quyền cho role **đã tồn tại** phải nằm trong migration (SQL `INSERT ... WHERE NOT EXISTS`), vì seed chỉ gán quyền mặc định khi *tạo mới* role
  (xem `AddVocabulary`, `AddLanguageTools`).
- Ghi cache `LookupCache` bằng SQL riêng (`ON CONFLICT`) để không đụng change tracker của request; cột `jsonb` cần `CAST(... AS jsonb)`.

**Phân quyền**: attribute trên record có property tên `Permissions` phải viết đầy đủ `AppEng.Domain.Constants.Permissions...`.
Request có mật khẩu / token implement `ISensitiveRequest` để không bị log. Cache quyền trong RAM (chỉ đúng khi chạy 1 instance).

**HTTP / lỗi**
- Minimal API parse enum trong query phân biệt hoa thường ⇒ dùng `QueryEnum.Parse<T>` (camelCase, không phân biệt hoa thường).
- JSON body sai kiểu ⇒ `BadHttpRequestException` được map sang 400 (trước đó là 500).
- Lỗi nghiệp vụ dự kiến (400/403/404/409) log mức Information; lỗi dịch vụ ngoài (503) mức Warning, không stack trace.
- `ServiceDefaults` gắn resilience mặc định cho **mọi** HttpClient (retry 3 lần, tôn trọng `Retry-After`, tổng 30 s). Các client gọi dịch vụ ngôn ngữ
  dùng `RemoveAllResilienceHandlers()` + cấu hình riêng (1 retry, không retry 429, tổng 12 s) — trước khi sửa, provider trả 429 làm người dùng chờ 30 s.

**Ngôn ngữ**
- `WordForms`: ưu tiên đúng dạng gốc rồi mới tới dạng biến đổi theo loại từ; từ bất quy tắc chỉ dùng bảng (tránh "be" ↔ "best", "see" ↔ "seed").
- Tra từ: khoá tra cứu viết thường, nhưng giữ chữ hoa có nghĩa ("NASA", "iPhone"); chữ hoa đầu do bàn phím tự viết hoa ("Resilient") thì đưa về thường.
- Free Dictionary thiếu IPA / ví dụ cho một số từ (ví dụ "resilient" không có IPA) — dữ liệu nguồn, không phải lỗi.
- MyMemory: dịch cụm từ đôi khi kém ("look forward to"), có HTML entity và dấu cách trước dấu câu (đã làm sạch).
- LanguageTool công khai ~20 request/phút, bỏ sót lỗi chia động từ theo danh từ và thiếu mạo từ.
- Đổi provider dịch mà dữ liệu cache cũ còn sai: `DELETE FROM "LookupCache";`.

**Deploy / script**
- `publish.ps1` build EF bundle bằng `--configuration Release` (bản Debug bị khoá file khi API đang chạy).
- Script PowerShell có tiếng Việt phải lưu **UTF-8 có BOM** (PowerShell 5.1 đọc sai file không BOM).
- Tạo khoá ngẫu nhiên bằng `RandomNumberGenerator`, không dùng `Get-Random`.

## 3. Môi trường dev (Windows, không Docker)

- .NET SDK 10.0.x; PostgreSQL 18 cài native (winget), service `postgresql-x64-18`, cổng 5432.
- Chạy thẳng `src/Web` (`dotnet run --launch-profile http`, http://localhost:5190). **Không** chạy qua `AppHost`/Aspire (cần Docker).
  Nếu build `AppHost` báo `ASPIRE009`: chạy `dnx aspire.cli setup` rồi build lại.
- Bí mật **không nằm trong Git**: user-secrets của project Web (`ConnectionStrings:AppEngDb`, `Jwt:SigningKey`, `Registration:InviteCode`).
  Máy dev gốc lưu thêm mật khẩu Postgres trong `%USERPROFILE%\.appeng\` (`postgres-dev.txt`, `appeng-db-dev.txt`). Máy mới tự tạo lại theo README.
- `psql` gọi từ PowerShell làm mất dấu ngoặc kép quanh tên DB `"AppEngDb"` ⇒ chạy từ Git Bash hoặc escape cẩn thận.
- Development tự migrate + seed `administrator@localhost` / `Administrator1!`.

## 4. Kiểm thử

- Unit: `dotnet test tests/Domain.UnitTests`, `dotnet test tests/Application.UnitTests`.
- E2E trên API đang chạy (Development) — script trong [`tests/e2e/`](../tests/e2e):

  ```powershell
  powershell -ExecutionPolicy Bypass -File tests/e2e/e2e-auth.ps1     # 44 case auth / phân quyền
  powershell -ExecutionPolicy Bypass -File tests/e2e/e2e-vocab.ps1    # 51 case từ vựng / ôn / thống kê
  python tests/e2e/e2e_language.py                                    # 34 case tra từ / ngữ pháp / bài tập (gọi dịch vụ thật)
  ```

  Biến môi trường tuỳ chọn: `APPENG_API_URL` (mặc định `http://localhost:5190`), `APPENG_INVITE_CODE` (mặc định mã mời dev `appeng-dev-invite`).
  Script tạo user ngẫu nhiên mỗi lần chạy nên chạy lặp được; các kỳ vọng về danh sách permission phải sửa khi thêm permission mới.
- `Application.FunctionalTests` / `Infrastructure.IntegrationTests` của template cần Aspire + Docker — chưa chạy.

## 5. Lịch sử backend

| Ngày | Việc |
|---|---|
| 2026-12-09 | Tạo từ template; đổi sang Mediator + Mapperly; EF migrations + git; JWT + refresh rotation; RBAC Role/Permission (admin vượt mọi quyền); domain từ vựng (Words, Tags, ReviewCards, ReviewLogs, UserSettings), SM-2, thống kê; script deploy Windows |
| 2026-12-10 | Tra từ / dịch / ngữ pháp / bài tập (`Language.Use`, bảng `LookupCache`, rate limit); review và sửa 8 lỗi; README mới; đẩy lên GitHub (private) |

## 6. Việc còn lại

- Google Cloud Translation API key cho production; deploy lên VPS theo [deploy/windows/README.md](../deploy/windows/README.md).
- Job dọn refresh token và `LookupCache` hết hạn; cache quyền phân tán nếu chạy nhiều instance.
- Bộ chấm ngữ pháp / bài dịch bằng AI (thêm `IGrammarChecker` / bộ chấm mới, không đổi API).
- Nhắc ôn, xuất / nhập CSV, FSRS.
