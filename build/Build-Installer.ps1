#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the Simmer installer: dist\Simmer-Setup-<version>.exe

.DESCRIPTION
    Needs only the .NET 10 SDK. The speech models and the Inno Setup compiler are downloaded the first time.
    The version comes from <Version> in Simmer.UI.Wpf.csproj.
#>

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$ProjectPath = Join-Path $RepoRoot "src\Simmer.UI.Wpf\Simmer.UI.Wpf.csproj"
$PublishDir = Join-Path $RepoRoot "publish\win-x64"
$DistDir = Join-Path $RepoRoot "dist"
$ToolsDir = Join-Path $RepoRoot "build\tools"
$InnoVersion = "7.1.1"

$Version = ([xml](Get-Content $ProjectPath)).SelectSingleNode("//Version").InnerText

function Invoke-Step([string]$Message, [scriptblock]$Action) {
    Write-Host "`n=== $Message ===" -ForegroundColor Cyan
    $global:LASTEXITCODE = 0
    & $Action
    if ($LASTEXITCODE -ne 0) { throw "$Message failed (exit code $LASTEXITCODE)" }
}

Invoke-Step "Getting speech models" { & (Join-Path $PSScriptRoot "Get-SpeechModels.ps1") }

Invoke-Step "Publishing Simmer $Version" {
    if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
    dotnet publish $ProjectPath -c Release -r win-x64 --self-contained true -o $PublishDir --nologo -v quiet
}

$InnoDir = Join-Path $ToolsDir "innosetup-$InnoVersion"
Invoke-Step "Getting Inno Setup $InnoVersion" {
    if (-not (Test-Path $InnoDir)) {
        New-Item -ItemType Directory -Force $ToolsDir | Out-Null
        $package = Join-Path $ToolsDir "innosetup.zip"
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/tools.innosetup/$InnoVersion/tools.innosetup.$InnoVersion.nupkg" -OutFile $package -UseBasicParsing
        Expand-Archive $package $InnoDir
        Remove-Item $package
    }
}

Invoke-Step "Building the installer (this takes a few minutes)" {
    $iscc = Get-ChildItem $InnoDir -Recurse -Filter ISCC.exe | Select-Object -First 1
    & $iscc.FullName /Qp "/DAppVersion=$Version" "/DSourceDir=$PublishDir" "/DOutputDir=$DistDir" (Join-Path $PSScriptRoot "Simmer.iss")
}

$Setup = Get-Item (Join-Path $DistDir "Simmer-Setup-$Version.exe")
$Hash = (Get-FileHash $Setup -Algorithm SHA256).Hash.ToLower()
[IO.File]::WriteAllText("$($Setup.FullName).sha256", "$Hash  $($Setup.Name)`n")

Write-Host "`nBuilt $($Setup.FullName)" -ForegroundColor Green
Write-Host ("{0:N0} MB, SHA-256 {1}" -f ($Setup.Length / 1MB), $Hash)
