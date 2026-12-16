#Requires -Version 5.1
<#
.SYNOPSIS
    Downloads the speech recognition (Parakeet) and voice (Kokoro) models into src\Simmer.UI.Wpf\Models.

.DESCRIPTION
    The models are about 1 GB, so they are not kept in git. Models already present are skipped.
#>

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue" # the progress bar makes Invoke-WebRequest very slow

$ModelsDir = Join-Path (Split-Path -Parent $PSScriptRoot) "src\Simmer.UI.Wpf\Models"
$Release = "https://github.com/k2-fsa/sherpa-onnx/releases/download"

$Models = @(
    @{
        Folder = "sherpa-onnx-nemo-parakeet-tdt-0.6b-v2-int8"
        Url    = "$Release/asr-models/sherpa-onnx-nemo-parakeet-tdt-0.6b-v2-int8.tar.bz2"
        Sha256 = "6fc4426b54aa549a0019b8a75b8dea59164e71790a37ac56a045ad57f915f714"
    },
    @{
        Folder = "kokoro-en-v0_19"
        Url    = "$Release/tts-models/kokoro-en-v0_19.tar.bz2"
        Sha256 = "912804855a04745fa77a30be545b3f9a5d15c4d66db00b88cbcd4921df605ac7"
    }
)

New-Item -ItemType Directory -Force $ModelsDir | Out-Null

foreach ($model in $Models) {
    $target = Join-Path $ModelsDir $model.Folder
    if (Test-Path $target) {
        Write-Host "Already present: $($model.Folder)"
        continue
    }

    # Work in a temporary folder so an interrupted run never leaves a partial model behind.
    $temp = Join-Path $ModelsDir ("download-" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory $temp | Out-Null
    try {
        Write-Host "Downloading $($model.Folder)..."
        $archive = Join-Path $temp "model.tar.bz2"
        Invoke-WebRequest $model.Url -OutFile $archive -UseBasicParsing

        $hash = (Get-FileHash $archive -Algorithm SHA256).Hash
        if ($hash -ne $model.Sha256) {
            throw "Checksum mismatch for $($model.Url): expected $($model.Sha256), got $hash"
        }

        & "$env:SystemRoot\System32\tar.exe" -xjf $archive -C $temp
        if ($LASTEXITCODE -ne 0) { throw "Could not extract $archive" }
        Move-Item (Join-Path $temp $model.Folder) $target
        Write-Host "Installed: $target"
    }
    finally {
        Remove-Item $temp -Recurse -Force
    }
}
