# Hướng dẫn cho Claude — AppEngApi (backend .NET)

## Làm việc với chủ dự án

- Giao tiếp **bằng tiếng Việt**, ngắn gọn. Chủ dự án đóng vai product owner / lead.
- Chủ dự án thường giao việc lớn rồi review tổng thể: làm trọn vẹn, tự kiểm chứng (build, unit test, E2E trên API thật + PostgreSQL),
  báo cáo kết quả và hạn chế một cách trung thực.
- Quyết định sản phẩm / chi phí thì hỏi; chi tiết kỹ thuật có mặc định hợp lý thì tự chọn và nêu trong báo cáo.
- Chỉ commit / push khi được yêu cầu. **Không bao giờ** commit bí mật: connection string có mật khẩu, `Jwt:SigningKey`, mã mời production,
  Google API key — dev dùng `dotnet user-secrets`, production dùng biến môi trường.

## Đọc trước khi làm

1. [docs/project-notes.md](docs/project-notes.md) — quyết định đã chốt, **bẫy kỹ thuật** (Mediator, EF migration, resilience...), môi trường, kiểm thử.
2. [AGENTS.md](AGENTS.md) — quy ước Clean Architecture của template (phần nói về MediatR/AutoMapper/Todo áp dụng tương ứng cho Mediator/Mapperly và domain từ vựng).
3. [README.md](README.md), [docs/vocabulary-mvp.md](docs/vocabulary-mvp.md), [docs/decisions/](docs/decisions/README.md).
4. App Flutter ở repo `AppEng` (thường clone cạnh repo này) — quyết định sản phẩm chung ở `AppEng/docs/project-notes.md`.

## Quy tắc quan trọng

- Không đưa lại MediatR ≥ 13 / AutoMapper ≥ 15 (license thương mại) — dùng Mediator + Mapperly.
- Administrator luôn vượt qua mọi kiểm tra quyền; code chỉ kiểm tra **permission**, không kiểm tra tên role.
- Thêm permission mới: hằng số trong `Domain/Constants/Permissions.cs` + migration SQL cấp cho các role đã tồn tại
  + cập nhật permission phía app Flutter + cập nhật kỳ vọng trong `tests/e2e/`.
- Dịch vụ ngoài đi qua interface trong `Application/Common/Interfaces`, nhà cung cấp chọn bằng cấu hình `Language:*`.
- Trước khi báo xong: `dotnet build` không lỗi / cảnh báo, unit test pass, chạy E2E trong `tests/e2e/` khi đụng tới API, log server không có dòng `fail`.

## Ghi nhớ

Có quyết định mới hoặc bẫy mới thì cập nhật `docs/project-notes.md` và commit cùng thay đổi.
