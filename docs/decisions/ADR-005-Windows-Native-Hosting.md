# ADR-005: Chạy native trên Windows Server (IIS + PostgreSQL), không dùng Docker cho MVP

## Status

Accepted

## Date

2026-12-09

## Context

Máy chủ có sẵn là VPS Windows Server; máy dev không có Docker. Template ban đầu dùng Aspire để chạy PostgreSQL trong
container. Docker chạy container Linux trên Windows Server cần thêm Hyper-V/WSL và khó vận hành cho một người.

## Decision

Production: API chạy trong IIS (ASP.NET Core Hosting Bundle, in-process), PostgreSQL 18 cài native làm Windows Service
chỉ nghe localhost, HTTPS bằng win-acme, migration áp bằng `efbundle.exe`, sao lưu bằng `pg_dump` + Task Scheduler.
Dev: chạy thẳng `src/Web` (không qua AppHost), PostgreSQL native trên máy.

## Rationale

Ít thành phần nhất trên hạ tầng đang có, 0đ chi phí thêm, công cụ quen thuộc với Windows.

## Consequences

- Không dùng được Aspire AppHost và functional test (cần Docker) trên máy hiện tại.
- Nếu sau này chuyển Linux/cloud: thêm Dockerfile + docker-compose; code không phụ thuộc IIS.
- Hướng dẫn: `deploy/windows/README.md`.
