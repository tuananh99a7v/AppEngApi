<#
.SYNOPSIS
  Đóng gói AppEngApi để deploy lên Windows Server (IIS).
.DESCRIPTION
  Tạo:
    out\publish\      — API (Release, framework-dependent, có web.config cho IIS)
    out\efbundle.exe  — chương trình áp migration EF Core (chạy trên server, không cần cài .NET SDK)
  Chạy từ thư mục gốc repo:  .\deploy\windows\publish.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
$out = Join-Path $root 'out'

Push-Location $root
try {
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }

    dotnet publish src\Web\Web.csproj -c Release -o "$out\publish" --nologo
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

    dotnet tool restore
    dotnet tool run dotnet-ef migrations bundle -p src\Infrastructure -s src\Web -o "$out\efbundle.exe" -r win-x64 --self-contained --configuration Release --force
    if ($LASTEXITCODE -ne 0) { throw 'EF migrations bundle failed' }

    Write-Host "`nDone. Copy the 'out' folder to the server, then follow deploy\windows\README.md" -ForegroundColor Green
}
finally {
    Pop-Location
}
