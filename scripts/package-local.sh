#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
rid="${1:-linux-x64}"
case "$rid" in linux-x64|osx-arm64|win-x64) ;; *) echo 'Unsupported RID' >&2; exit 2 ;; esac
root="$(pwd)/artifacts/package/CueBridge-$rid-$(date +%Y%m%d-%H%M%S)"
case "$root" in "$(pwd)/artifacts/"*) ;; *) exit 3 ;; esac
mkdir -p "$root"
dotnet publish src/CueBridge.Desktop/CueBridge.Desktop.csproj -c Release -r "$rid" --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=embedded -p:PublishTrimmed=false -o "$root"
cp LICENSE THIRD-PARTY-NOTICES.txt "$root/"
cp -R licenses "$root/"
cp -R docs "$root/"
cp -R tools/manifests "$root/manifests"
if command -v sha256sum >/dev/null; then (cd "$root" && find . -type f ! -name SHA256SUMS.txt -exec sha256sum '{}' \; > SHA256SUMS.txt); else (cd "$root" && find . -type f ! -name SHA256SUMS.txt -exec shasum -a 256 '{}' \; > SHA256SUMS.txt); fi
tar -czf "$root.tar.gz" -C "$root" .
printf 'Local package: %s\n' "$root"
