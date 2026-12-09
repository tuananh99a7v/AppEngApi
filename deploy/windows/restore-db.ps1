<#
.SYNOPSIS
  Khôi phục AppEngDb từ một file .dump (GHI ĐÈ dữ liệu hiện tại). Dừng site IIS trước khi chạy.
.EXAMPLE
  .\restore-db.ps1 -File D:\Backups\AppEng\AppEngDb_20261210_020000.dump
#>
param(
    [Parameter(Mandatory)][string]$File,
    [string]$Database = 'AppEngDb',
    [string]$User = 'appeng',
    [string]$PgBin = 'C:\Program Files\PostgreSQL\18\bin'
)
$ErrorActionPreference = 'Stop'

if (-not (Test-Path $File)) { throw "Không thấy file $File" }
$answer = Read-Host "Khôi phục '$File' vào '$Database' sẽ GHI ĐÈ dữ liệu hiện tại. Gõ YES để tiếp tục"
if ($answer -ne 'YES') { Write-Host 'Đã huỷ.'; return }

& "$PgBin\pg_restore.exe" -h localhost -U $User -d $Database --clean --if-exists --no-owner $File
if ($LASTEXITCODE -ne 0) { throw "pg_restore failed ($LASTEXITCODE)" }
Write-Host 'Restore OK'
