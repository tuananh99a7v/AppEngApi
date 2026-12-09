# ADR-004: SM-2 (biến thể Anki) cho lịch ôn của MVP

## Status

Accepted

## Date

2026-12-09

## Context

App cần tự tính ngày ôn tiếp theo cho từng từ. Các lựa chọn: Leitner (đơn giản nhưng thô), SM-2 (Anki dùng nhiều năm),
FSRS (hiệu quả hơn theo benchmark của open-spaced-repetition nhưng phức tạp và chưa có thư viện .NET được kiểm chứng),
Half-Life Regression (cần dữ liệu huấn luyện). Ngân sách MVP ~40 giờ, một người phát triển.

## Decision

Dùng SM-2 theo biến thể 4 nút của Anki (`Sm2Scheduler`), đặt sau interface `ISchedulingAlgorithm` ở tầng Domain.
Mỗi lượt ôn ghi đầy đủ vào `ReviewLogs` (mức chấm, thời điểm, trạng thái trước/sau) để có thể chuyển sang FSRS sau.

## Rationale

SM-2 dễ hiểu, dễ test (logic thuần), đủ tốt cho người dùng cá nhân. Interface + log đầy đủ giữ đường lui sang FSRS
mà không phải đổi schema hay API.

## Consequences

- Hiệu quả ôn thấp hơn FSRS một chút (nhiều lượt ôn hơn cho cùng tỉ lệ nhớ).
- Chuyển FSRS: viết class mới implement `ISchedulingAlgorithm`, đổi đăng ký DI; cột `Stability`/`Difficulty` đã có sẵn.
