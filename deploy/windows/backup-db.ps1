<#
.SYNOPSIS
  Sao lưu database AppEngDb (pg_dump, định dạng custom) và xoá bản cũ hơn N ngày.
.EXAMPLE
  .\backup-db.ps1 -BackupDir D:\Backups\AppEng -KeepDays 14
  Đặt lịch hằng ngày bằng Task Scheduler (xem README.md). Mật khẩu lấy từ biến môi trường PGPASSWORD
  hoặc file %APPDATA%\postgresql\pgpass.conf của tài khoản chạy task — không ghi mật khẩu vào script.
#>
param(
    [string]$BackupDir = 'D:\Backups\AppEng',
    [int]$KeepDays = 14,
    [string]$Database = 'AppEngDb',
    [string]$User = 'appeng',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\18\bin'
)
$ErrorActionPreference = 'Stop'

New-Item -ItemType Directory -Force $BackupDir | Out-Null
$file = Join-Path $BackupDir ("{0}_{1:yyyyMMdd_HHmmss}.dump" -f $Database, (Get-Date))

& "$PgBin\pg_dump.exe" -h localhost -U $User -d $Database -Fc -f $file
if ($LASTEXITCODE -ne 0) { throw "pg_dump failed ($LASTEXITCODE)" }

Get-ChildItem $BackupDir -Filter "$Database*.dump" |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$KeepDays) } |
    Remove-Item -Force

Write-Host "Backup OK: $file ($([math]::Round((Get-Item $file).Length / 1KB)) KB)"
