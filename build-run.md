# CueBridge 빌드·실행 방법

Windows x64 기준이며, 모든 명령은 저장소 루트의 PowerShell에서 실행한다. macOS는 [아래](#macos-apple-silicon)를 참고한다.

## 준비

- .NET 11 이상을 빌드할 수 있는 SDK
- 앱 기능에 필요한 외부 도구(yt-dlp, FFmpeg, Ollama, whisper.cpp)는 [사용자 매뉴얼](docs/사용자-매뉴얼-3.md#설치와-첫-실행)을 참고해 별도로 설치한다.

## 개발 버전

### 빌드

```powershell
dotnet build CueBridge.slnx -c Debug
```

결과는 `bins\<프로젝트명>\Debug\`에 생긴다.

복원·빌드·테스트·공백 검사를 한 번에 하려면 다음을 실행한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Verify-Local.ps1
```

### 실행

`dotnet run`은 필요하면 빌드한 뒤 실행한다.

```powershell
# 데스크톱 앱
dotnet run --project src/CueBridge.Desktop

# CLI
dotnet run --project src/CueBridge.Cli -- help
```

앱 데이터는 기본적으로 `%LOCALAPPDATA%\CueBridge`에 저장되며 개발 버전과 배포 버전이 함께 쓴다. 개발용 데이터를 분리하려면 절대 경로를 지정한다.

```powershell
dotnet run --project src/CueBridge.Desktop -- --data-dir C:\Temp\CueBridge-Test
```

## 배포 버전

### 빌드

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Package-Local.ps1
```

Release, 싱글 파일, .NET 런타임 미포함 방식으로 게시하며 실행할 때마다 새 결과를 만든다.

| 결과 | 내용 |
|---|---|
| `artifacts\package\CueBridge-win-x64-<날짜-시각>\` | 데스크톱 앱, `libvlc\`, `cli\`, 문서, 라이선스, `SHA256SUMS.txt` |
| `artifacts\package\CueBridge-win-x64-<날짜-시각>.zip` | 위 폴더를 압축한 배포 파일 |

### 실행

받는 PC에 [.NET 11 런타임(x64)](https://dotnet.microsoft.com/download/dotnet/11.0)이 설치되어 있어야 한다. ZIP을 원하는 폴더에 풀고 그 폴더에서 실행한다.

```powershell
# 데스크톱 앱 (탐색기에서 더블클릭해도 된다)
.\CueBridgeDesktop.exe

# CLI
.\cli\CueBridgeCli.exe help
```

내장 미리보기용 VLC는 `libvlc\` 폴더로 들어 있어 따로 설치하지 않는다. 이 폴더는 실행 파일 옆에 그대로 둔다. 외부 도구·모델은 배포 ZIP에 들어 있지 않다.

CLI 명령은 [CLI 매뉴얼](docs/코딩-에이전트-매뉴얼.md)을 참고한다.

## macOS (Apple Silicon)

명령은 저장소 루트의 터미널(zsh·bash)에서 실행한다. CLI는 실제 동작을 확인했고, 데스크톱 앱은 빌드와 자동 테스트까지만 확인했다.

### 준비

- .NET 11 SDK(arm64)
- 외부 도구: `brew install yt-dlp ffmpeg`

### 빌드·테스트·실행

```bash
# 복원·빌드·테스트·공백 검사
bash scripts/Verify-Local.sh

# CLI
dotnet run --project src/CueBridge.Cli -- help

# 데스크톱 앱 (개발용 데이터를 분리해 실행)
dotnet run --project src/CueBridge.Desktop -- --data-dir "$HOME/CueBridge-Test"
```

앱 데이터는 기본적으로 `~/Library/Application Support/CueBridge`에, CLI 데이터는 `~/Library/Application Support/CueBridge.Agent`에 저장된다.

### 배포 버전

```bash
bash scripts/package-local.sh
```

Mac에서는 `osx-arm64`용을 만든다. 다른 대상은 `bash scripts/package-local.sh linux-x64`처럼 지정한다.

| 결과 | 내용 |
|---|---|
| `artifacts/package/CueBridge-osx-arm64-<날짜-시각>/` | `CueBridgeDesktop`, `cli/CueBridgeCli`, 문서, 라이선스, `SHA256SUMS.txt` |
| `artifacts/package/CueBridge-osx-arm64-<날짜-시각>.tar.gz` | 위 폴더를 압축한 배포 파일 |

받는 Mac에는 .NET 11 런타임(arm64)이 필요하다. VLC는 패키지에 들어 있지 않으며, 내장 미리보기를 쓰려면 따로 설치한다. Apple 공증을 받지 않아 다른 Mac에서는 실행이 차단될 수 있다. 해결 방법은 [사용자 매뉴얼](docs/사용자-매뉴얼-3.md#macos에서-설치와-실행)을 참고한다.
