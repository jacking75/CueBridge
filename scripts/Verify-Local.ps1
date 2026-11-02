param([switch]$Tools)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
dotnet restore CueBridge.slnx
if ($LASTEXITCODE -ne 0) { throw 'Restore failed' }
dotnet build CueBridge.slnx -c Debug --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
dotnet test CueBridge.slnx -c Debug --no-build --logger 'trx;LogFilePrefix=local' --results-directory artifacts/test-results
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
git diff --check
if ($LASTEXITCODE -ne 0) { throw 'Whitespace check failed' }
if ($Tools) {
    foreach ($tool in @('yt-dlp','ffmpeg','ffprobe','node','whisper-cli')) {
        $command=Get-Command $tool -ErrorAction SilentlyContinue
        if ($command) { Write-Output "$tool : $($command.Source)" } else { Write-Output "$tool : missing (configure absolute path in Settings)" }
    }
}
