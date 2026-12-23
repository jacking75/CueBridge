param([ValidateSet('win-x64','osx-arm64','linux-x64')][string]$Rid='win-x64')
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath (Split-Path $PSScriptRoot -Parent)).Path
Set-Location -LiteralPath $repo
$artifactRoot=[IO.Path]::GetFullPath((Join-Path $repo 'artifacts'))
$packageRoot=[IO.Path]::GetFullPath((Join-Path $artifactRoot ("package/CueBridge-{0}-{1}" -f $Rid,(Get-Date -Format 'yyyyMMdd-HHmmss'))))
if (-not $packageRoot.StartsWith($artifactRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw 'Package path escaped artifacts' }
New-Item -ItemType Directory -Path $packageRoot -Force | Out-Null
dotnet publish src/CueBridge.Desktop/CueBridge.Desktop.csproj -c Release -r $Rid --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=embedded -p:PublishTrimmed=false -o $packageRoot
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
dotnet publish src/CueBridge.Cli/CueBridge.Cli.csproj -c Release -r $Rid --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=embedded -p:PublishTrimmed=false -o (Join-Path $packageRoot 'cli')
if ($LASTEXITCODE -ne 0) { throw 'CLI publish failed' }
Copy-Item -LiteralPath (Join-Path $repo 'LICENSE') -Destination $packageRoot
Copy-Item -LiteralPath (Join-Path $repo 'THIRD-PARTY-NOTICES.txt') -Destination $packageRoot
Copy-Item -LiteralPath (Join-Path $repo 'build-run.md') -Destination $packageRoot
Copy-Item -LiteralPath (Join-Path $repo 'licenses') -Destination $packageRoot -Recurse
Copy-Item -LiteralPath (Join-Path $repo 'docs') -Destination $packageRoot -Recurse
Copy-Item -LiteralPath (Join-Path $repo 'tools/manifests') -Destination (Join-Path $packageRoot 'manifests') -Recurse
$hashLines=@(Get-ChildItem -LiteralPath $packageRoot -Recurse -File | Where-Object Name -ne 'SHA256SUMS.txt' | ForEach-Object {
    $relative=$_.FullName.Substring($packageRoot.Length+1)
    '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash,$relative
})
$hashLines | Set-Content -LiteralPath (Join-Path $packageRoot 'SHA256SUMS.txt') -Encoding UTF8
$zip=$packageRoot+'.zip'
Compress-Archive -Path (Join-Path $packageRoot '*') -DestinationPath $zip
Get-FileHash -LiteralPath $zip -Algorithm SHA256
Write-Output "Local package: $packageRoot"
