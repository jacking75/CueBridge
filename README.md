# CueBridge

.NET 10·Avalonia 로컬 데스크톱 앱이다. 자막 만들기, 영상 다운로드, 오디오 저장을 독립 화면에서 실행한다.

- 기존 자막은 영상 다운로드 없이 처리한다. 같은 언어는 AI 호출 없이 SRT/VTT를 만든다.
- 새 자막은 영상 다운로드·검증 → 음성 추출 → 로컬 whisper.cpp 또는 OpenAI API STT → 선택 번역 순서다.
- 영상·오디오 저장은 API 키가 필요 없다. 공급사 고정, 전송 동의, 예산 예약, 중단 복구를 제공한다.
- 자막 교정·Undo/Redo·오프셋·재번역·내장 미리보기·완료 내역·도구 진단을 제공한다.

[사용자 매뉴얼](docs/사용자-매뉴얼-3.md) · [검증 결과와 남은 gate](docs/구현-검증-보고서-2.md) · [구현 계획](docs_working/CueBridge-상세-구현계획-1.md)

```powershell
./scripts/Verify-Local.ps1
dotnet run --project src/CueBridge.Desktop
./scripts/Package-Local.ps1 -Rid win-x64
```

Windows에서 FFmpeg·ffprobe·yt-dlp와 JS runtime을 별도로 설치한다. 로컬 STT는 whisper.cpp와 검증된 모델이 필요하다. `tools/manifests`의 고정 출처·크기·SHA-256을 참고한다. 키는 OS 저장소 또는 세션 메모리만 사용한다.

현재 검증 환경은 Windows x64다. 실제 YouTube·유료 API·macOS/Linux 실기·사람의 동기/의미 수용은 별도 gate다. CI·운영 배포·스토어 게시를 수행하지 않는다.

소스는 MIT다. native 라이브러리와 외부 도구는 [별도 고지](THIRD-PARTY-NOTICES.txt)를 따른다.
