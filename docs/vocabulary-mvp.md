# MVP học từ vựng — thiết kế đã triển khai

Tài liệu cho người review / phát triển tiếp. Kế hoạch gốc: 4 sprint × ~10 giờ, người dùng là vài người được mời,
mỗi người có kho từ riêng, dev chạy local, production trên VPS Windows Server.

## Phạm vi

| Có trong MVP | Để sau |
|---|---|
| Thêm / sửa / xoá từ (nghĩa tiếng Việt, IPA, loại từ, câu ví dụ, ghi chú, tag) | Nhắc ôn hằng ngày (v1.1 — `UserSettings.ReminderTime` đã có cột) |
| Tìm kiếm không dấu, lọc theo tag / ngày thêm / mức độ nhớ, phân trang | Tự điền IPA/định nghĩa từ từ điển (v1.1), AI điền nghĩa (v1.2) |
| Lặp lại ngắt quãng SM-2, giới hạn từ mới & lượt ôn mỗi ngày | Export/Import CSV, tương thích Anki (v1.1/v1.2) |
| 4 kiểu ôn: lật thẻ, trắc nghiệm, gõ lại từ, nghe rồi viết (TTS trên máy) | Thẻ chiều ngược Việt → Anh (`CardType` đã có) |
| Streak, số từ theo mức độ nhớ, biểu đồ 30 ngày | Học offline (đã chuẩn bị: UUIDv7, `clientReviewId` idempotent) |
| Đăng ký bằng mã mời, admin đầu tiên qua cấu hình | FSRS (log đã đủ dữ liệu), kho từ chung, iOS, web |

## Kiến trúc

- **Backend** `D:\AppEngApi`: .NET 10, Clean Architecture (Domain / Application / Infrastructure / Web), Mediator + FluentValidation + Mapperly, EF Core 10 + PostgreSQL 18, JWT + Role/Permission.
- **App** `D:\AppEng`: Flutter, Clean Architecture theo feature + BLoC/Cubit, get_it, go_router, dio.
- **Hosting**: IIS + PostgreSQL trên Windows Server — xem [deploy/windows/README.md](../deploy/windows/README.md).

### Dữ liệu riêng từng người

- Mọi entity từ vựng implement `IUserOwned` (cột `UserId`).
- `ApplicationDbContext` có **global query filter** `UserId == user đang đăng nhập` cho Words, Tags, WordTags, ReviewCards, ReviewLogs, UserSettings — handler không tự viết `Where(UserId)`, quên cũng không lộ dữ liệu. Không có request (job nền) ⇒ không thấy dữ liệu nào.
- `UserOwnedEntityInterceptor` gán `UserId` khi thêm mới và chặn sửa/xoá bản ghi của người khác.
- Administrator vượt qua kiểm tra *permission* nhưng **vẫn chỉ thấy từ của chính mình** (phân quyền ≠ phạm vi dữ liệu).

### Bảng

| Bảng | Vai trò | Index đáng chú ý |
|---|---|---|
| `Words` | Từ + nghĩa + IPA + ví dụ (jsonb) + `SearchText` (viết thường, bỏ dấu) | unique `(UserId, TermNormalized, PartOfSpeech)`; GIN trigram trên `SearchText` |
| `Tags`, `WordTags` | Tag theo user, nhiều-nhiều với từ | unique `(UserId, NameNormalized)` |
| `ReviewCards` | Trạng thái SM-2 của một từ theo một chiều học | partial `(UserId, Due) WHERE State <> 0`; partial `(UserId, Created) WHERE State = 0` |
| `ReviewLogs` | Mỗi lượt ôn: mức chấm, kiểu ôn, thời gian, trạng thái trước/sau, `StudyDate` | unique `ClientReviewId`; `(UserId, StudyDate)` |
| `UserSettings` | Múi giờ, giờ bắt đầu ngày học, giới hạn mỗi ngày | PK `UserId` |

## Thuật toán ôn (SM-2, biến thể 4 nút của Anki)

Code: `src/Domain/Scheduling/Sm2Scheduler.cs` (+ 15 unit test). Trạng thái thẻ: EF (ease, bắt đầu 2.5, tối thiểu 1.3), I (ngày), n (số lần nhớ liên tiếp).

| Nút | Khoảng cách mới | EF (chỉ đổi khi thẻ đang ở trạng thái Review) |
|---|---|---|
| Quên | ôn lại sau **10 phút**, n = 0 (thẻ đã thuộc ⇒ lapses +1) | −0.20 |
| Khó | n=0 → 1 ngày; n=1 → 3; sau đó max(I+1, I×1.2) | −0.15 |
| Được | n=0 → 1 ngày; n=1 → 6; sau đó I×EF | giữ nguyên |
| Dễ | n=0 → 4 ngày; n=1 → 8; sau đó I×EF×1.3 | +0.15 |

- Khoảng ≥ 7 ngày được xê dịch ±5% (seed cố định theo thẻ ⇒ khoảng hiện trên nút = kết quả thật).
- Hạn ôn làm tròn về **đầu ngày học**; ngày học bắt đầu lúc 04:00 theo múi giờ của user (`StudyCalendar`).
- "Đã thuộc" = trạng thái Review và khoảng ≥ 21 ngày.
- Tự chấm ở các kiểu ôn khác (app, `AnswerGrader`): gõ đúng ⇒ Được, sai 1 ký tự (từ ≥ 4 chữ) ⇒ Khó, còn lại ⇒ Quên; trắc nghiệm đúng ≤ 8 giây ⇒ Được, chậm hơn ⇒ Khó, sai ⇒ Quên.

Đổi sang FSRS: viết class mới implement `ISchedulingAlgorithm` và đổi một dòng đăng ký trong `Application/DependencyInjection.cs`. Cột `Stability`/`Difficulty` đã có.

## API chính

Tài liệu đầy đủ: `/scalar`. Enum trong JSON và query string dạng camelCase (`"good"`, `?status=mature`).

| Method | Route | Ghi chú |
|---|---|---|
| GET | `/api/Words?search=&tag=&from=&to=&status=&sort=&page=&pageSize=` | `status`: new / learning / review / mature |
| GET/POST/PUT/DELETE | `/api/Words`, `/api/Words/{id}` | Trùng từ + loại từ ⇒ 409 |
| POST | `/api/Words/{id}/reset` | Học lại từ đầu |
| GET/POST/PUT/DELETE | `/api/Tags` | |
| GET | `/api/Reviews/queue?limit=20&mode=flashcard` | Thẻ đến hạn trước, rồi từ mới trong giới hạn; `nextIntervals` (phút); `mode=choice` kèm 4 phương án |
| POST | `/api/Reviews` | `{ clientReviewId, cardId, rating, mode, durationMs, answer }` — gửi lại cùng `clientReviewId` không bị chấm hai lần |
| GET | `/api/Stats/summary`, `/api/Stats/daily?from=&to=` | Streak, số từ theo trạng thái, số liệu từng ngày |
| GET/PUT | `/api/Settings` | |
| POST | `/api/Auth/register` | Cần `inviteCode` nếu server cấu hình `Registration:InviteCode` |
| GET | `/api/Language/lookup?term=` | Từ điển + nghĩa tiếng Việt gợi ý + `existingWordId` nếu đã có trong kho |
| POST | `/api/Language/translate` | `{ text, from, to }` — chỉ `en`/`vi` |
| POST | `/api/Language/grammar` | `{ text }` ⇒ danh sách lỗi (`offset`, `length`, `message`, `replacements`, `kind`) |
| GET | `/api/Practice/exercises?type=cloze\|sentence\|translation&count=` | Bài tập tạo từ kho từ (ưu tiên từ đã bắt đầu học) |
| POST | `/api/Practice/sentence/check`, `/api/Practice/translation/check` | Chấm đặt câu / bài dịch, điểm 0–100 |

## Tra từ, ngữ pháp, bài tập (dịch vụ ngoài)

Mỗi dịch vụ là một interface ở Application, cài đặt ở `Infrastructure/Language`, chọn qua cấu hình `Language:*`
⇒ đổi nhà cung cấp không ảnh hưởng handler, API hay app.

| Interface | Nhà cung cấp | Ghi chú |
|---|---|---|
| `IDictionaryProvider` | Free Dictionary (dictionaryapi.dev) | Miễn phí. Một số từ không có IPA / ví dụ |
| `ITranslationProvider` | Google Cloud Translation (prod), MyMemory (dev) | Cache từng câu trong bảng `LookupCache` (30 ngày) |
| `IGrammarChecker` | LanguageTool | Kiểm tra theo luật: bỏ sót một số lỗi (chia động từ theo danh từ chủ ngữ, thiếu mạo từ) — app có ghi chú cho người dùng |

- Dịch vụ lỗi / hết hạn mức / chưa cấu hình ⇒ `503` (`notConfigured: true` khi thiếu cấu hình); log mức Warning.
- Tra từ vẫn trả dữ liệu từ điển nếu chỉ phần dịch lỗi (`translated: false`).
- Giới hạn mỗi user `Language:RequestsPerMinute` (mặc định 30/phút) ⇒ `429`.
- Quyền `Language.Use` (Learner, ContentEditor có sẵn).
- Chấm điểm: điền từ chấm trên app (đúng 100, sai 1 ký tự 70, đúng từ gốc sai dạng 50); đặt câu = có dùng từ (nhận cả dạng chia/số nhiều) và trừ điểm theo lỗi;
  dịch = độ trùng từ với câu gốc (F1) trừ một nửa mức phạt lỗi — **không đánh giá nghĩa**, câu diễn đạt khác vẫn có thể điểm thấp.
- Muốn chấm theo nghĩa / giải thích lỗi tốt hơn: thêm một `IGrammarChecker` / bộ chấm dùng AI, không cần đổi app.

## Kiểm thử

| | |
|---|---|
| Backend unit (Domain + Application) | SM-2, lịch ngày học, chuẩn hoá chuỗi tiếng Việt, streak, phân quyền, JWT |
| Backend E2E (API thật + PostgreSQL) | 51 case từ vựng (cách ly dữ liệu giữa 2 user, chống trùng, tìm không dấu, giới hạn từ mới, idempotent review, streak...) + 44 case auth/phân quyền |
| Flutter unit | AnswerGrader, ReviewSessionCubit (Quên quay lại phiên, retry cùng clientReviewId, chế độ trắc nghiệm thiếu phương án), WordsListCubit (bỏ kết quả tìm kiếm cũ), AuthInterceptor |
| Chạy thật trên emulator | Đăng nhập, ôn 3 kiểu, tìm không dấu, thêm từ, thống kê, cài đặt; tra từ → lưu, tự điền, kiểm tra ngữ pháp + áp gợi ý + dịch lời giải thích, 3 kiểu bài tập |
| Tra từ / bài tập | Unit: WordForms, TextSimilarity, provider (HTTP giả), chấm điểm. E2E 34 case với dịch vụ thật (MyMemory + LanguageTool + Free Dictionary), 503 khi thiếu key Google, 429 khi vượt giới hạn |

## Việc còn mở

- Nhắc ôn (local notification), export CSV — v1.1.
- Phát file audio phát âm từ từ điển (đang dùng TTS trên máy; `audioUrl` đã được lưu).
- Bảng `LookupCache` chưa có job dọn bản ghi hết hạn (bản ghi hết hạn bị bỏ qua và ghi đè khi tra lại).
- Cache quyền nằm trong RAM: chạy nhiều instance cần Redis.
- Chưa có job dọn refresh token hết hạn.
- Đổi tên app ("App Core").
