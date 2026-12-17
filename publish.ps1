<#
.SYNOPSIS
    LLM Kıyas'ı .NET kurulumu gerektirmeyen tek bir .exe olarak paketler.

.DESCRIPTION
    Çıktı: artifacts\LLMKiyas-<sürüm>-<rid>\LLMKiyas.exe ve aynı adlı .zip dosyası.
    Bu exe'yi .NET yüklü olmayan herhangi bir Windows 10/11 bilgisayarda çalıştırabilirsiniz.

.EXAMPLE
    .\publish.ps1
    .\publish.ps1 -Runtime win-arm64
#>
param(
    [ValidateSet("win-x64", "win-arm64", "win-x86")]
    [string]$Runtime = "win-x64",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

[xml]$proj = Get-Content "src\LLMKiyas\LLMKiyas.csproj"
$version = ($proj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
$name = "LLMKiyas-$version-$Runtime"
$out = Join-Path $PSScriptRoot "artifacts\$name"

Write-Host "Testler çalıştırılıyor..." -ForegroundColor Cyan
dotnet test tests\LLMKiyas.Tests -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "Testler başarısız oldu, paketleme durduruldu." }

Write-Host "Yayınlanıyor: $name" -ForegroundColor Cyan
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
dotnet publish src\LLMKiyas\LLMKiyas.csproj -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=true -p:DebugType=none -o $out
if ($LASTEXITCODE -ne 0) { throw "dotnet publish başarısız oldu." }

$zip = Join-Path $PSScriptRoot "artifacts\$name.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path "$out\*" -DestinationPath $zip

$size = [math]::Round((Get-Item "$out\LLMKiyas.exe").Length / 1MB, 1)
Write-Host ""
Write-Host "Hazır!" -ForegroundColor Green
Write-Host "  Exe : $out\LLMKiyas.exe ($size MB)"
Write-Host "  Zip : $zip"
