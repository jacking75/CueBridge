# CueBridge 상세 구현 계획과 다음 세션 인계 명세

- [x] D01 기획서 v0.3과 목업 6개의 범위·우선순위·누락 화면을 분석한다.
- [x] D02 프로젝트 구조·파일별 책임·도메인·영속화 계약을 정의한다.
- [x] D03 실행 파이프라인·외부 도구·AI·STT·비용·복구 계약을 정의한다.
- [x] D04 모든 화면의 레이아웃·바인딩·명령·상태·접근성을 정의한다.
- [x] D05 단계별 구현 태스크·산출 파일·의존성·완료 기준을 정의한다.
- [x] D06 기획 수용 기준 추적표·실패 시험·플랫폼 검증·인계 절차를 정의한다.
- [x] D07 문서 내부 일관성·원본 링크·요구사항 누락을 검토한다.
- [x] P00 다음 세션의 저장소·SDK·도구·공식 API 계약을 확인한다.
- [x] P01 Avalonia·미디어·로컬 STT·키 저장의 구현·기계적 증거를 정리하고 사용자 수용을 U01·U02·U05로 인계한다.
- [x] P02 솔루션·프로젝트·의존성·앱 수명주기·개발 실행 기반을 구현한다.
- [x] P03 작업·옵션·상태 전이·실행 계획·비용 도메인을 구현한다.
- [x] P04 SQLite·파일 저장·체크포인트·복구·설정을 구현한다.
- [x] P05 외부 프로세스·도구 진단·URL·메타데이터 어댑터를 구현한다.
- [x] P06 데스크톱 셸·홈·탐색·아이콘·공통 컨트롤을 구현하고 화면 수용을 U01로 인계한다.
- [x] P07 영상·오디오 다운로드·변환·검증을 구현하고 실제 폼·패키지 수용을 U03으로 인계한다.
- [x] P08 자막 파싱·정규화·검사·내보내기와 기존 자막 경로를 구현한다.
- [x] P09 공급사별 키·모델·번역·비용·동의를 구현하고 실제 유료 계정 수용을 U04로 인계한다.
- [x] P10 영상 다운로드를 거치는 로컬·API STT 경로를 구현한다.
- [x] P11 순차 큐·중단·재시도·예산·재개 UI를 구현하고 추가 장애 시험을 A01로 분리한다.
- [x] P12 자막 검토·재생·교정·선택 재번역을 구현하고 사용자 기능 수용을 U02·U03·U06으로 분리한다. 성능 시험은 범위에서 제외한다.
- [x] P13 설정·완료 내역·정리·비밀 제거 진단을 완성한다.
- [x] P14 결정적 기능 검증의 완료 근거를 정리하고 추가 장애·사용자 수용을 22절로 분리한다. 성능 시험은 완료 조건에 넣지 않는다.
- [x] P15 실제 서비스·대상 OS의 기존 증거와 남은 사용자 수용·무자막 시험을 U01~U06·A03으로 분리한다.
- [x] P16 로컬 패키지·고지·매뉴얼·main 전달을 완료하고 패키지 실제 사용 수용을 U03으로 인계한다.

문서 버전은 1.3이다. 작성 기준일은 2026-11-02다. **후속 구현 세션에서 앱 코드·테스트·로컬 패키지를 구현했다. 실제 근거와 남은 수용 gate는 [검증 보고서 2](../docs/구현-검증-보고서-2.md)를 따른다.** D 항목은 계획 작성, P 항목은 구현·실행한 검증·추가 검증 이관의 개발 인계 상태다. 사용자 요청에 따라 미체크 수용 항목을 22절로 통합했다. 이관된 P 항목의 체크는 이관 완료이며 실제 수용 통과를 뜻하지 않는다. 사용자 확인 결과는 U 표에, 에이전트 추가 검증은 미체크 A 항목에 남긴다.

문서 일련번호는 저장소 공통 **1**이다. 작성 당시 현재 파일과 전체 Git 이력에서 기존 번호 문서·번호 발급 기록이 없음을 확인했다. 원본 기획서·읽어주세요·목업은 이름을 유지한다. 다음 새 문서는 저장소 전체와 삭제 이력을 다시 확인한 후 2 이상을 발급한다. 이 문서를 수정하거나 옮겨도 번호 1을 유지한다.

## 1. 읽는 순서와 구현 권한의 경계

다음 세션은 이 문서의 2~5절로 제품 규칙과 구조를 먼저 읽고, 6~13절의 데이터·처리 계약, 14~16절의 화면·단계 계획, 17~20절의 검증·인계 순으로 읽는다. 원본 기획서가 제품 의도의 근거이며 이 문서는 그 의도를 실행 가능한 개발 계약으로 구체화한다.

| 자료 | 위치 | 역할 |
| --- | --- | --- |
| 제품 기획 v0.3 | [CueBridge-앱기획서.md](./CueBridge-앱기획서.md) | 확정 요구·MVP·오류·수용 기준의 원본이다. |
| 패키지 설명 | [읽어주세요.txt](./읽어주세요.txt) | 이미지 자료의 성격과 파일 구성을 설명한다. |
| 홈 목업 | [01-home.png](./desktop-image-mockups-v3/01-home.png) | 공통 셸·목적 선택·최근 작업의 시각 기준이다. |
| 자막 목업 | [02-subtitles.png](./desktop-image-mockups-v3/02-subtitles.png) | 설정·미리보기·cue 목록·단계 표시의 기준이다. |
| 영상 목업 | [03-video-download.png](./desktop-image-mockups-v3/03-video-download.png) | 링크 목록·영상 설정·순차 진행의 기준이다. |
| 설정 목업 | [04-ai-settings.png](./desktop-image-mockups-v3/04-ai-settings.png) | 공급사·번역 모델·전사 모델 분리의 기준이다. |
| 오디오 목업 | [05-audio-save.png](./desktop-image-mockups-v3/05-audio-save.png) | 오디오 전용 폼·AI 미사용 안내의 기준이다. |
| 버튼 시트 | [06-button-icons.png](./desktop-image-mockups-v3/06-button-icons.png) | 핵심 3개 작업의 아이콘 스타일 참고다. |

### 1.1 충돌을 해소하는 순서

1. 현재 세션에서 사용자가 명시한 변경 요구를 우선한다.
2. 제품의 확정 요구는 원본 기획서 2·4·5·13·14절을 우선한다.
3. 동작·데이터·실패 처리는 이 문서의 계약을 적용한다.
4. 목업은 정보 밀도·배치·이미지 버튼 인상에 적용한다. 생성 이미지의 잘못된 문구·예시 수치·활성 상태는 복제하지 않는다.
5. 외부 서비스 API와 OS의 실제 제약은 구현 시작일의 공식 문서와 실험 결과를 적용한다. 그 결과 제품 요구를 충족하지 못하면 차단 사유를 기록하고 기능을 완료 처리하지 않는다.

### 1.2 현재 저장소에서 확인한 사실

- Git 추적 파일은 `.gitignore`, `LICENSE`, `README.md`뿐이고 README에는 제품명만 있다. 기준 HEAD는 `e4519e7`이다.
- `docs_working/` 전체는 작성 시작 당시 미추적 사용자 자료다. 삭제·이름 변경·이미지 덮어쓰기를 하지 않는다.
- `.slnx`, `.csproj`, 앱 코드, 테스트, 패키징 스크립트는 아직 없다. 아래 파일명은 **앞으로 만들 파일**이다.
- 현재 Windows 개발 PC에서 `dotnet --version`은 `10.0.403`을 반환했다. 다음 세션에서 설치 목록과 실제 선택 SDK를 다시 확인한다.
- 저장소 앱 소스 라이선스는 MIT다. 외부 도구·모델·폰트·재생 엔진에 MIT가 자동 적용되지는 않는다.
- 이전 HTML 목업은 이 저장소 자료에 없다. 없는 파일을 구현 근거로 가정하지 않는다.

### 1.3 수행 범위

이번 세션은 이 계획 문서의 작성·정합성 검토만 수행한다. 다음 구현 세션은 사용자가 지시한 단계 범위에서 코드 작성과 적절한 로컬 빌드·검증을 수행한다. CI는 명시적 요청 전 생성·수정·실행·진단하지 않는다. 운영 배포·원격 게시·스토어 제출·유료 실제 호출은 별도 실행 조건을 충족한 경우에만 진행한다. 커밋·push는 요청받았을 때 수행한다. `working_log.md`는 만들거나 수정하거나 작업 로그로 사용하지 않는다. 진행 상태와 증거는 이 문서의 태스크 및 번호를 부여한 검증 보고서에 남긴다.

## 2. 제품 범위와 반드시 지킬 불변식

### 2.1 지원 제품

계정·앱 서버 없이 로컬에서 실행되는 .NET 10·Avalonia 데스크톱 앱을 만든다. 자막 만들기, 영상 다운로드, 오디오만 저장은 독립 View와 독립 옵션 타입으로 구현한다. 작업 큐·이력·저장·도구 진단만 공유한다. 모바일·웹·원격 서비스는 만들지 않는다.

개발 검증의 첫 환경은 현재 Windows x64 PC다. 제품 목표는 Windows·macOS·Linux다. Windows만 실행해 보고 크로스플랫폼 검증 완료라고 쓰지 않는다. OS 최소 버전과 아키텍처는 P01·P15에서 실제 패키지 검증 대상으로 고정한다.

### 2.2 불변식 ID

| ID | 반드시 유지할 계약 | 강제 위치 |
| --- | --- | --- |
| INV-01 | 기존 자막 경로는 영상·오디오 다운로드를 호출하지 않는다. | `ExecutionPlanBuilder`, 다운로드 포트 spy 테스트다. |
| INV-02 | 무자막 경로는 **영상 파일 다운로드 → 파일 검증 → 음성 추출 → STT**를 따른다. 오디오 전용 다운로드로 대체하지 않는다. | `SubtitleNewPipeline`의 필수 산출물 의존성이다. |
| INV-03 | 영상·오디오 저장 작업은 원격 AI 호출 0회이며 API 키가 없어도 동작한다. | 목적별 DI 포트·계획 노드와 호출 횟수 검사다. |
| INV-04 | 작업당 원격 공급사는 `None`, `OpenAI`, `Anthropic` 중 하나다. 실패해도 자동 전환하지 않는다. | 작업 스냅샷·공급사 guard다. |
| INV-05 | Anthropic + API STT는 시작 전 차단한다. | 도메인 조합 검사와 UI 오류다. |
| INV-06 | 전역 기본값 변경은 큐 작업의 고정 옵션을 바꾸지 않는다. | immutable `JobOptionsSnapshot`과 revision이다. |
| INV-07 | 번역 응답은 cue ID·시간을 생성·변경할 권한이 없다. | ID 집합 검사 후 원본 시간으로 재조립한다. |
| INV-08 | 자막 조회 실패는 자막 없음과 다른 결과다. | `SubtitleDiscoveryResult`의 구별된 상태다. |
| INV-09 | 큐는 앱 전체에서 한 작업만 실행한다. 메타데이터도 기본 순차다. | 단일 coordinator·중복 인스턴스 잠금이다. |
| INV-10 | 다음 원격 요청을 보내기 전에 동의·모델·예산·취소·일시정지를 확인한다. | 공통 `RemoteCallGate`다. |
| INV-11 | 응답 유실·앱 중단 요청은 과금 여부 불명으로 보존한다. 자동 무료 처리·무조건 재전송하지 않는다. | `ApiRequestLedger`와 복구 판정이다. |
| INV-12 | 정상 완료 파일은 임시·검증 실패 파일과 분리하고 검증 뒤 원자적으로 확정한다. | `OutputCommitter`·manifest다. |
| INV-13 | 자막 전용 작업은 실제 음성 동기 결과를 미실행으로 표시한다. | 독립 검증 축과 화면 바인딩이다. |
| INV-14 | 키·쿠키·서명 URL·원문 전체는 DB·설정·로그·진단 보고서에 넣지 않는다. | 허용 필드 기반 로그·데이터 스키마다. |
| INV-15 | 쉘 문자열·사용자 명령 실행·브라우저 쿠키 추출·DRM/접근 제한 우회를 구현하지 않는다. | 프로세스 runner·지원 URL·기능 범위다. |
| INV-16 | 모델 존재·사용 권한·기능·가격의 확인 상태를 구별한다. | capability catalog와 실행 전 검사다. |
| INV-17 | 검토 중 미디어는 보관 선택과 무관하게 자동 삭제하지 않는다. | media lease·명시적 검토 종료다. |
| INV-18 | 다운로드·STT·자동화 통과와 사용자 동기·번역·사용성 확인은 서로 다른 증거다. | 검증 보고서·완료 상태다. |

### 2.3 MVP에 반드시 포함할 기능

세 목적의 실제 처리, OpenAI·Anthropic 번역, 로컬·지원 가능한 OpenAI API STT, SRT·WebVTT, 원문 보관·이중 언어, 가독성·시간·구문 검사, 기본 교정과 샘플 미리보기, 순차 큐·체크포인트·재개, OS 키 저장, 외부 전송 동의, 비용 상한, 모델 목록 새로고침, 도구 진단을 포함한다. 영상 다운로드만 끝내고 MVP 완료라고 쓰지 않는다.

플레이리스트 확장·채널 구독·병렬 처리·ASS·화자 분리·단어 정렬·자막 번인·오프라인 번역·자동 업데이트는 후속 범위다. GPU는 검증된 조합만 추가하며 CPU STT 경로가 기본이다. 기본 편집은 텍스트·줄바꿈·전체 시간 오프셋이며 임의 cue 분할·병합은 후속 기능이다.

## 3. 설계 결정과 초기 실험

### 3.1 이 계획이 채택하는 기본 구조

| 항목 | 구현 기본안 | 이유·교체 경계 |
| --- | --- | --- |
| 런타임 | .NET 10, `net10.0`, nullable·암시적 using 사용이다. | 별도 웹 서버 없이 PC 앱으로 구현한다. |
| UI | Avalonia + MVVM + `CommunityToolkit.Mvvm`이다. | ViewModel에서 도구·HTTP·SQL을 직접 실행하지 않는다. |
| 저장 | `Microsoft.Data.Sqlite` + 명시 SQL migration이다. | 단일 사용자·순차 쓰기이며 ORM 복잡도를 줄인다. |
| JSON/HTTP | `System.Text.Json`, `HttpClient` 기반 명시적 어댑터다. | 공급사별 요청·취소·재시도·비용 추적을 보이게 한다. |
| 앱 조립 | `Microsoft.Extensions.DependencyInjection`·Logging·Options다. | 별도 서버 host는 불필요하다. coordinator 수명은 App이 관리한다. |
| 다운로드 | 고정 버전 yt-dlp CLI 프로세스 어댑터다. | 옵션·출력 변화는 Infrastructure 안에서 격리한다. |
| 미디어 | FFmpeg·ffprobe 프로세스 어댑터다. | remux·변환·추출·최종 스트림 검증을 분리한다. |
| 로컬 STT | whisper.cpp CLI 어댑터다. | 네이티브 바인딩보다 초기 격리·종료·버전 진단이 단순하다. |
| 미리보기 | `IMediaPreview` 뒤 LibVLCSharp/Avalonia 통합 후보를 P01에서 검증한다. | 호환되지 않으면 다른 검증된 백엔드를 선택한다. 외부 플레이어는 오류 대체 수단이다. |
| 키 저장 | Windows Credential Manager·macOS Keychain·Linux Secret Service 어댑터다. | 저장소 부재 시 세션 메모리만 허용한다. |
| 테스트 | xUnit, fake HTTP·fake process, Avalonia Headless 후보를 검증한다. | 실제 YouTube·실제 API 시험을 결정적 테스트에서 분리한다. |
| 패키지 | 중앙 패키지 버전·SDK pin·native tool manifest를 둔다. | 문서의 미확인 최신 버전 숫자를 복사하지 않는다. |

새 패키지는 P00·P01에서 .NET 10과의 복원·빌드·라이선스·배포 지원을 확인하고 `Directory.Packages.props`에 정확한 버전을 기록한다. Avalonia 본체·Desktop·Theme·DataGrid·Headless는 호환되는 버전 계열로 맞춘다. 패키지 단일 최신 여부보다 선택 조합의 실제 실행 결과를 우선한다.

### 3.2 공식 자료 확인에서 생긴 주의점

API STT에는 텍스트 전사뿐 아니라 구간 시간이 필요하다. 2026-11-02 열람한 [OpenAI 파일 전사 안내](https://developers.openai.com/api/docs/guides/speech-to-text)는 구형 자막·타임스탬프 예제와 권장 일반 전사 경로를 구분하며 일부 구형 모델의 2027-02-26 종료를 안내한다. 따라서 `whisper-1`을 영구 기본 모델로 박아 넣지 않는다. 구현 시 계정에서 실제 사용 가능한 모델·시간 응답·종료 상태를 다시 확인하고 P01의 필수 gate로 삼는다. 후속 모델이 텍스트만 반환한다면 자막 생성 성공으로 취급하지 않는다.

목록 API는 선택 후보를 제공하는 입력이다. [OpenAI 모델 목록](https://developers.openai.com/api/reference/resources/models/methods/list)과 [Anthropic Models API](https://platform.claude.com/docs/en/api/models)의 응답을 각 공급사 어댑터에서 읽고, 응답에 제공되지 않는 capability는 검증된 제품 catalog와 합친다. 목록에 있다는 이유로 전사·구조화 출력·권한을 모두 확정하지 않는다.

[Avalonia 지원 플랫폼](https://docs.avaloniaui.net/docs/supported-platforms)은 버전별 지원 등급과 네이티브 전제 조건을 구분한다. 현재 문서의 전체 플랫폼 표를 제품 보장 목록으로 복사하지 않는다. P01에서 선택한 Avalonia 버전·native 재생 라이브러리·도구 바이너리·실제 테스트 OS의 교집합으로 지원 범위를 고정한다.

### 3.3 SPIKE-01~06과 통과 조건

| 실험 | 가장 작은 실행 | 필수 증거 | 실패 시 행동 |
| --- | --- | --- | --- |
| SPIKE-01 Avalonia | 창·DataGrid·한국어·배율·파일 선택을 .NET 10에서 연다. | SDK·패키지 버전·실행 화면·바인딩 오류 유무다. | 호환 버전 고정 후 다시 확인한다. |
| SPIKE-02 미디어 | 허가된 20~60초 MP4와 WAV를 재생하고 3개 cue로 seek·일시정지·해제한다. | 실제 소리·영상·시간 이동·재생 종료 후 파일 삭제 가능 여부다. | 다른 백엔드 실험 또는 해당 OS 미지원 표기다. |
| SPIKE-03 로컬 STT | CPU에서 다운로드된 모델 해시를 검사한 뒤 샘플 WAV를 구간 시간과 함께 전사한다. | 모델·도구 버전·시간·메모리 관측·유효 SRT다. | 모델/CLI 조합을 수정한다. STT 자체를 후속으로 밀지 않는다. |
| SPIKE-04 API STT | 공식 schema·종료일을 확인하고 허가된 짧은 입력으로 구간 시간을 검증한다. | 요청 model·응답 시간 구조·오프셋 복원·사용량이다. | 타임스탬프 경로 미확인으로 차단한다. 텍스트를 균등 분할해 시간을 발명하지 않는다. |
| SPIKE-05 키 저장 | 대상 OS에서 테스트 비밀을 저장·재시작·조회·삭제한다. | 저장소 종류·잠김/부재 시 동작·평문 부재다. | 세션 모드와 차단 사유를 제공한다. |
| SPIKE-06 다운로드 | 권한 있는 링크에서 metadata·자막만·영상·오디오를 각각 분리 실행한다. | 실제 생성 파일·선택 스트림·키 없는 동작·runtime 진단이다. | yt-dlp·EJS·JS runtime 조합을 수정한다. |

키·실제 API 사용 허가가 없으면 SPIKE-04는 공식 계약 확인과 fake 응답 검사까지만 하고 실제 gate를 미검증으로 남긴다. fake로 통과시킨 뒤 실제 호출도 검증됐다고 쓰지 않는다. 여러 OS 접근이 없으면 Windows 결과와 나머지 미검증을 분리한다. 기술 실험용 임시 프로젝트는 `%TEMP%/CueBridge-spikes/` 아래에 두고, 채택한 코드만 정식 구조로 옮긴다.

## 4. 솔루션 구조와 파일별 책임

### 4.1 프로젝트 참조 방향

```text
CueBridge.Desktop ───→ CueBridge.Application ───→ CueBridge.Domain
        └───────────→ CueBridge.Infrastructure ─→ Application / Domain

Domain.Tests ────────→ Domain
Application.Tests ──→ Application / Domain
Infrastructure.Tests → Infrastructure
Desktop.Tests ──────→ Desktop
```

Domain은 UI·HTTP·SQL·OS API를 참조하지 않는다. Application은 포트 인터페이스와 유스케이스를 소유한다. Infrastructure는 어댑터를 구현한다. Desktop의 `CompositionRoot`만 구체 어댑터를 조립한다. 사용자 화면에서 프로세스·API 키·SQL command에 접근하지 않는다.

### 4.2 루트·프로젝트 구성

```text
CueBridge.slnx
global.json
Directory.Build.props
Directory.Packages.props
NuGet.config                         # 별도 공급원 필요 없으면 생성하지 않는다.
src/
  CueBridge.Domain/
    Jobs/  Subtitles/  Media/  Models/  Costs/  Common/
  CueBridge.Application/
    Abstractions/  Analysis/  Planning/  Queue/  Pipelines/
    Translation/  Transcription/  Review/  Settings/  Diagnostics/
  CueBridge.Infrastructure/
    Persistence/Migrations/  Files/  Processes/  Tools/  YouTube/
    Media/  Ai/OpenAI/  Ai/Anthropic/  Stt/  Security/  Platform/
  CueBridge.Desktop/
    Program.cs  App.axaml  App.axaml.cs  CompositionRoot.cs
    Views/  ViewModels/  Controls/  Services/  Styles/  Assets/
tests/
  CueBridge.Domain.Tests/
  CueBridge.Application.Tests/
  CueBridge.Infrastructure.Tests/
  CueBridge.Desktop.Tests/
  Fixtures/                          # 허가된 작은 파일과 출처 manifest다.
tools/
  manifests/                         # 도구·모델의 버전·해시·출처다.
scripts/
  Verify-Local.ps1
  Verify-Local.sh
  Package-Local.ps1
  package-local.sh
docs_working/                         # 기획·목업·이 계획을 보존한다.
docs/                                 # 새 보고서·매뉴얼은 번호 발급 후 작성한다.
```

### 4.3 Domain과 Application의 주요 파일

각 행의 경로 앞에는 각각 `src/CueBridge.Domain/` 또는 `src/CueBridge.Application/`이 붙는다. 프로젝트 분할을 늘리지 않고 아래 폴더에서 책임을 나눈다.

| 프로젝트/파일 | 책임·공개 계약 |
| --- | --- |
| Domain `Jobs/Job.cs` | JobId·QueueOrder·State·Revision·Snapshot·현재 step·timestamps를 갖는 aggregate다. 허용된 전이만 실행한다. |
| Domain `Jobs/JobOptions.cs` | Subtitle/Video/Audio 구별된 옵션 레코드와 버전이다. 타 목적 옵션을 넣을 수 없게 한다. |
| Domain `Jobs/JobStateMachine.cs` | 상태·사유·명령의 허용 전이를 정의한다. UI와 coordinator가 공유한다. |
| Domain `Jobs/ExecutionPlan.cs` | step ID·종류·의존 산출물·외부 전송·비용 종류를 정의한다. |
| Domain `Subtitles/SubtitleDocument.cs` | 문서 revision·언어·정규화 이력·cue 목록·source hash다. |
| Domain `Subtitles/SubtitleCue.cs` | 안정 ID·순서·원본/현재 시간·원문/번역·사용자 수정 상태다. |
| Domain `Subtitles/ValidationReport.cs` | 규칙별 issue·severity·대상 cue·미실행 사유다. |
| Domain `Media/MediaMetadata.cs` | 제목·영상 ID·길이·실제 포맷·원문/자동 자막 트랙을 담는다. |
| Domain `Models/ModelDescriptor.cs` | 공급사·model ID·capability·입출력 한도·가용 상태·출처·갱신 시각이다. |
| Domain `Costs/Budget.cs` | 통화·상한·예약·확정/추정·불명 비용과 비교 연산이다. |
| Domain `Common/AppError.cs` | 안정 error code·사용자 메시지 키·retry class·해결 행동이다. 원문 예외는 없다. |
| Application `Analysis/AnalyzeLinksHandler.cs` | URL 정규화·행별 분석·중복 판정·조회 상태를 조합한다. |
| Application `Planning/ExecutionPlanBuilder.cs` | 스냅샷을 확정하고 목적별 단계·불변식을 검증한다. |
| Application `Planning/PreflightService.cs` | 도구·모델·키 참조·저장 공간·포맷·동의·비용을 실행 전에 확인한다. |
| Application `Queue/JobCoordinator.cs` | 단일 worker·순서·정지·재시도·해제·수명주기를 관리한다. |
| Application `Queue/CheckpointService.cs` | 단계/청크 산출물을 확정하고 재개 가능성을 판정한다. |
| Application `Queue/RecoveryService.cs` | 비정상 종료와 불명 요청·손상 산출물을 재검사한다. |
| Application `Pipelines/*Pipeline.cs` | ExistingSubtitle/NewSubtitle/Video/Audio 네 개 파이프라인을 실행한다. |
| Application `Translation/TranslationService.cs` | 청크·문맥·요청·응답 ID 검증·부분 재시도·캐시를 조합한다. |
| Application `Transcription/TranscriptionService.cs` | 모델 선택·음성 청크·절대 오프셋·겹침 병합·원문 cue를 만든다. |
| Application `Review/SubtitleReviewService.cs` | 편집·undo·오프셋·재검사·선택 재번역·내보내기 유스케이스다. |
| Application `Settings/SettingsService.cs` | 전역 기본값·설정 draft·키 참조·모델 새로고침이다. |
| Application `Diagnostics/DiagnosticExportService.cs` | 허용된 상태·버전·에러 코드만 보고서로 내보낸다. |

### 4.4 Infrastructure와 Desktop의 주요 파일

| 프로젝트/파일 | 책임 |
| --- | --- |
| Infrastructure `Persistence/SqliteConnectionFactory.cs` | OS 앱 데이터 DB·FK·busy timeout·migration·transaction을 연다. |
| Infrastructure `Persistence/SqliteJobRepository.cs` | revision CAS·큐 순서·재시도·이력의 명시 SQL이다. |
| Infrastructure `Persistence/SqliteRequestLedger.cs` | 요청 전 비용 예약·상태·usage commit을 원자적으로 저장한다. |
| Infrastructure `Files/ArtifactStore.cs` | 작업 파일·hash·manifest·경로 격리다. |
| Infrastructure `Files/OutputCommitter.cs` | 출력 예약·임시 파일·재파싱·최종 확정·충돌 복구다. |
| Infrastructure `Files/CleanupService.cs` | 소유 파일·미디어 lease·복구 의존성을 검사한 뒤 삭제한다. |
| Infrastructure `Processes/ProcessRunner.cs` | `ArgumentList`·출력 동시 drain·timeout·프로세스 트리 취소다. |
| Infrastructure `Tools/ToolRegistry.cs` | 도구 절대 경로·버전·해시·실행 가능 상태·영향 기능이다. |
| Infrastructure `YouTube/YtDlpAdapter.cs` | 메타데이터·선택 트랙·영상·오디오의 별도 argv를 만든다. |
| Infrastructure `Media/FfmpegAdapter.cs` | remux·허가된 transcode·음성 추출·청크다. |
| Infrastructure `Media/FfprobeAdapter.cs` | 스트림·duration·코덱·컨테이너의 실제 검증이다. |
| Infrastructure `Stt/WhisperCppAdapter.cs` | 로컬 모델·WAV·CLI 결과·시간 단위를 처리한다. |
| Infrastructure `Ai/OpenAI/*` | Models/Translation/Transcription·공급사 오류 mapping이다. |
| Infrastructure `Ai/Anthropic/*` | Models/Translation·API 버전·공급사 오류 mapping이다. STT는 구현하지 않는다. |
| Infrastructure `Security/*SecretStore.cs` | OS별 키 보관·세션 fallback·마스킹이다. |
| Infrastructure `Platform/AppPaths.cs` | OS별 data/cache/config·tool 경로를 계산한다. |
| Infrastructure `Platform/SingleInstanceGuard.cs` | 동일 프로필 중복 coordinator 실행을 막는다. |
| Desktop `Services/NavigationService.cs` | 목적별 draft 보존과 공통 화면 탐색이다. |
| Desktop `Services/DialogService.cs` | 비용·동의·충돌·취소·복구·오프셋 확인을 제공한다. |
| Desktop `Services/MediaPreviewService.cs` | 검증된 내장 플레이어 adapter·seek·해제·오류를 다룬다. |
| Desktop `ViewModels/*ViewModel.cs` | 화면 상태·Command·CanExecute·오류를 Application과 연결한다. |
| Desktop `Controls/ImageToolButton.axaml` | 실제 텍스트·상태 스타일·이미지·접근성·focus를 합성한다. |
| Desktop `Controls/JobProgressView.axaml` | 목적별 단계·실행 상태·알 수 없는 진행률 표시다. |
| Desktop `Styles/Tokens.axaml` | 색·간격·DIP 크기·밀도·고대비 자원을 정의한다. |

파일별 테스트는 동일 책임 이름으로 `*Tests.cs`를 둔다. 단순 property getter·직렬화 구현 복제 테스트를 만들지 않고 17절의 실패·불변식 사례를 검증한다.

### 4.5 하위 처리기의 구체 파일 배치

큰 service 하나에 파싱·가격·HTTP·파일 쓰기를 몰아넣지 않도록 아래 책임을 별도 파일로 둔다. 매우 작은 DTO는 같은 파일에 둘 수 있으나 처리 책임과 테스트 경계는 유지한다.

| 경로 | 구현 책임 | 최초 단계 |
| --- | --- | --- |
| `src/CueBridge.Domain/Subtitles/SrtParser.cs` | 외부 I/O 없이 문자열→cue·진단을 만든다. strict byte decoding은 파일 어댑터 책임이다. | P08이다. |
| `src/CueBridge.Domain/Subtitles/WebVttParser.cs` | header·identifier·시간·cue setting·unsupported 구문을 처리한다. | P08이다. |
| `src/CueBridge.Domain/Subtitles/SubtitleNormalizer.cs` | 누적 패턴·태그·줄바꿈을 보수 정리하고 change set을 반환한다. | P08이다. |
| `src/CueBridge.Domain/Subtitles/SubtitleValidator.cs` | SUB 규칙과 profile로 독립 축 report를 만든다. | P08이다. |
| `src/CueBridge.Domain/Subtitles/SubtitleWriter.cs` | SRT/VTT 문자열·언어/이중 언어 조합을 만든다. 파일 저장은 하지 않는다. | P08이다. |
| `src/CueBridge.Domain/Media/MediaSelectionResolver.cs` | 실제 후보·품질 부재·codec/container 정책을 해석한다. | P03/P07이다. |
| `src/CueBridge.Domain/Costs/PriceSnapshot.cs` | 단가·단위·통화·출처·시점·유효성이다. | P03/P09다. |
| `src/CueBridge.Application/Abstractions/*.cs` | 5.5절 포트별 인터페이스와 request/result DTO다. | P03부터다. |
| `src/CueBridge.Application/Translation/TranslationChunker.cs` | 입력·문맥·응답 여유로 청크를 만든다. | P09다. |
| `src/CueBridge.Application/Translation/TranslationResponseValidator.cs` | JSON·refusal·잘림·정확한 ID 집합·빈 본문을 검사한다. | P09다. |
| `src/CueBridge.Application/Translation/TranslationCacheService.cs` | 문맥 포함 key·artifact hash·문서 ID mapping이다. | P09다. |
| `src/CueBridge.Application/Translation/GlossaryService.cs` | 용어 쌍 검증·불변 snapshot·버전/hash·전송 요약이다. | P09다. |
| `src/CueBridge.Application/Costs/CostEstimator.cs` | 가격 snapshot과 요청 한도로 보수 예상액을 계산한다. | P09다. |
| `src/CueBridge.Application/Costs/RemoteCallGate.cs` | 취소/일시정지·provider·capability·동의·ledger 예약을 순서대로 확인한다. | P09다. |
| `src/CueBridge.Application/Transcription/AudioChunkPlanner.cs` | byte/duration 제한·무음·겹침·절대 offset 계획이다. 실제 인코딩은 processor다. | P10이다. |
| `src/CueBridge.Application/Transcription/SegmentMerger.cs` | 상대→절대 시간·경계 중복 후보·시간 유효성이다. | P10이다. |
| `src/CueBridge.Application/Queue/RetryPolicy.cs` | error class·확정/불명 원격 결과·Retry-After·jitter·최대 시도를 판정한다. | P05/P11이다. |
| `src/CueBridge.Infrastructure/Tools/ToolInstaller.cs` | 출처·partial·SHA-256·archive 경로·RID·실행권한을 확인한다. | P05/P13이다. |
| `src/CueBridge.Infrastructure/Stt/LocalModelManager.cs` | 모델 설치·hash·가용성·실행 lease·제거 보호다. | P10이다. |
| `src/CueBridge.Infrastructure/Ai/OpenAI/OpenAiModelCatalogAdapter.cs` | 목록 pagination·권한/오류·원격 metadata다. | P09다. |
| `src/CueBridge.Infrastructure/Ai/OpenAI/OpenAiTranslationAdapter.cs` | 번역 요청 schema·응답 usage·오류다. | P09다. |
| `src/CueBridge.Infrastructure/Ai/OpenAI/OpenAiTranscriptionAdapter.cs` | multipart 음성·구간 시간·제한·usage다. | P10이다. |
| `src/CueBridge.Infrastructure/Ai/Anthropic/AnthropicModelCatalogAdapter.cs` | 목록·API version·metadata다. | P09다. |
| `src/CueBridge.Infrastructure/Ai/Anthropic/AnthropicTranslationAdapter.cs` | Messages·구조화 출력·usage/error다. | P09다. |
| `src/CueBridge.Desktop/Views/Dialogs/PreflightDialog.axaml` | 링크별 실행 경로·외부 전송·비용·저장 용량 확인이다. | P07/P09다. |
| `src/CueBridge.Desktop/Views/Dialogs/RecoveryDialog.axaml` | 재사용/재실행·Unknown 요청·추가 비용·재개 확인이다. | P11이다. |
| `src/CueBridge.Desktop/Views/Dialogs/ConflictDialog.axaml` | 기존/새 파일·Rename/Skip/Overwrite·적용 범위다. | P07이다. |
| `src/CueBridge.Desktop/Views/Dialogs/OffsetDialog.axaml` | 오프셋·대상 범위·예상 음수/초과·적용이다. | P12다. |
| `src/CueBridge.Desktop/Views/Dialogs/DiagnosticsDialog.axaml` | 진단 허용 필드 미리보기·삭제·로컬 저장이다. | P13이다. |

Domain 문자열 parser는 CLI/HTTP schema를 알지 않는다. 도구 출력의 JSON 구조는 Infrastructure에서 domain cue로 바꾼다. 다운로드받은 VTT의 언어는 파일 텍스트만 보고 확정하지 않고 선택 track metadata와 연결해 검증한다.

## 5. 도메인·유스케이스·포트 계약

### 5.1 식별자와 시간

- `JobId`, `AttemptId`, `DocumentId`, `RequestId`, `ArtifactId`는 앱이 발급한 UUID다. 파일명·영상 제목을 PK로 쓰지 않는다.
- `VideoId`는 URL 분석으로 확정된 YouTube 영상 식별자다. 원본 URL 대신 정규 URL과 영상 ID만 영속화한다.
- cue ID는 문서 내부에서 영구적으로 안정된 문자열이다. 최초 파싱 시 `c000001` 형태로 발급하고 원본 SRT 번호·VTT 식별자는 별도 보관한다. 내보내기 순번 변경으로 내부 ID를 바꾸지 않는다.
- 자막 시간은 `long` 밀리초, 구간은 `[StartMs, EndMs)`다. 부동소수 초 응답은 어댑터 경계에서 반올림하여 ms로 한 번 변환한다.
- 생성·수정·요청 시각은 UTC `DateTimeOffset`으로 저장하고 화면에서 OS 시간대로 보여준다. 지연·timeout은 단조 시계 또는 `TimeProvider`로 계산한다.
- `Revision`은 작업과 자막 문서 각각의 단조 증가 정수다. UI의 오래된 편집·늦은 async 결과는 revision으로 거부한다.

### 5.2 작업 옵션 스냅샷

다음은 타입을 설계할 때 따라야 할 필드 계약이다. 직렬화는 `kind` discriminator와 `schemaVersion`을 요구한다. 이 예시는 컴파일된 코드가 아니다.

```text
JobOptionsSnapshot
  SchemaVersion, Kind, Source(VideoId, CanonicalUrl)
  Output(Directory, NamingPolicy, ConflictPolicy)
  FailurePolicy(ContinueNext | PauseQueue), RetryPolicy
  ConsentSnapshotId?, OptionsHash
  Options = SubtitleOptions | VideoOptions | AudioOptions

SubtitleOptions
  Route = ExistingTrack | NewTranscription
  SelectedTrackId?, SourceLanguage, SourceLanguageMode
  TargetLanguage, OutputFormats[Srt,Vtt], KeepOriginal=true
  Bilingual=false, SemanticReview=false
  RemoteProvider = None | OpenAI | Anthropic
  TranslationModel?, TranscriptionOptions?
  NormalizeProfileVersion, ReadabilityProfileSnapshot
  PromptVersion, GlossaryVersion?, BudgetSnapshot
  TemporaryVideoPolicy = Keep | DeleteAfterReview

TranscriptionOptions
  Mode = Local | Api
  EngineId, ModelId, ModelRevisionOrHash
  TimestampMode=Segment, Device=Cpu (MVP)
  ChunkProfileVersion, SourceLanguageHint?

VideoOptions
  ResolutionPolicy, RequestedHeight?, MissingQualityPolicy
  Container=Mp4|Mkv|WebM, CodecPreference
  ConversionPolicy=OriginalFirst|Compatibility
  AllowTranscode=false, ResolvedFormatsPerVideo

AudioOptions
  Mode=PreserveSource|Convert
  OutputFormat=Source|M4a|Mp3|Wav
  BitrateKbps?, SampleRateHz?, Channels?
  ResolvedAudioFormatId, AllowTranscode
```

스냅샷에 API 키를 넣지 않는다. `CredentialRef`는 공급사 키 저장소의 참조이며 작업은 실행 시 해당 공급사의 현재 키를 읽는다. 키를 교체해도 공급사·모델·전송 동의가 자동 바뀌지 않는다. 키 삭제 시 대기 중 유료 작업을 `NeedsSelection`으로 만들고 다운로드 전용 작업에는 영향을 주지 않는다.

구성 유효성은 `ValidateForEnqueue`와 `ValidateForExecution`을 분리한다. 전자는 누락·불가능한 조합을 막고 후자는 지연 사이에 바뀐 도구·포맷·모델·디스크·권한을 다시 검사한다. 분석 결과가 오래되어 선택 포맷이 없어져도 새 포맷으로 조용히 바꾸지 않는다.

### 5.3 SubtitleDocument와 편집 계약

| 필드 | 계약 |
| --- | --- |
| `OriginalArtifactId` | 받은 원본 자막 또는 STT 원본 응답 파일을 가리킨다. 직접 덮어쓰지 않는다. |
| `SourceRevision`, `TranslationRevision` | 원문·번역 변경에 따라 독립 증가한다. |
| `Cue.Id`, `SourceOrdinal` | 내부 안정 ID와 원본 표시 번호를 구별한다. |
| `OriginalStartMs/EndMs` | 가져온 시간의 불변 기록이다. |
| `StartMs/EndMs` | 현재 편집 시간이다. 전체 오프셋 적용 후 검사한다. |
| `SourceText`, `TranslatedText?` | 실제 내용은 작업 파일에 둔다. DB에는 본문을 넣지 않는다. |
| `TranslationState` | NotRequired/Pending/Cached/Translated/UserEdited/Stale/Failed다. |
| `EditedByUser`, `ReviewedByUser` | 번역 성공과 사람의 확인을 구별한다. |
| `NormalizationChanges` | 변경 cue ID·전후 artifact revision·규칙 ID다. 원본으로 되돌릴 수 있다. |

원문을 수정하면 해당 cue 번역을 Stale로 바꾸고 그 cue가 문맥에 포함된 청크의 캐시도 무효화한다. 번역문·줄바꿈만 수정하면 원문 기반 캐시는 유지하되 최종 출력과 검사 보고서를 stale로 바꾼다. 시간만 바꾸면 번역 캐시를 폐기하지 않고 시간·가독성 검사를 다시 실행한다. 모델·용어집 변경은 명시적 작업 revision/재실행이며 기존 성공 결과를 덮어쓰지 않는다.

### 5.4 유스케이스 입력·출력

| 요청 | 결과·실패 계약 |
| --- | --- |
| `AnalyzeLinks(lines, kind, draftRevision)` | 행 번호·정규 URL·중복·조회 성공/실패·분석 revision을 반환한다. 잘못된 한 행이 전체 결과를 지우지 않는다. |
| `PrepareJob(draft, analysisId)` | 확정할 실행 계획·링크별 경로·예상 전송/비용/용량·차단 목록이다. 원격 유료 호출은 없다. |
| `EnqueueJobs(prepared, confirmation)` | 입력 순서의 JobId 목록을 transaction으로 저장한다. UI 중복 클릭은 command ID로 중복 추가를 방지한다. |
| `StartQueue / PauseQueue / ResumeQueue` | 큐 상태와 선택 작업 상태를 구별한다. 이미 같은 상태면 안전하게 no-op한다. |
| `CancelJob(jobId, revision, cleanupChoice)` | 취소 신호→프로세스 종료 확인→Cancelled다. 성공 결과는 기본 보존한다. |
| `ResolveSelection(jobId, choice, expectedRevision)` | 새 비용·전송·스냅샷 revision 검증 후 실행 가능 상태를 만든다. |
| `RetryJob(jobId, scope)` | 새 Attempt를 만들고 유효한 산출물만 재사용한다. 완료 내역의 과거 Attempt는 보존한다. |
| `ApplyCueEdit(documentId, revision, edit)` | 새 문서 revision·stale 검사 목록이다. 실행 중 같은 문서 쓰기는 잠근다. |
| `ExportDocument(documentId, revision, options)` | 포맷별 commit 결과다. 부분 성공·실패를 별도 반환한다. |
| `RefreshModels(provider, credentialRef)` | 페이지네이션된 목록·갱신 시각·가용성·오류다. 유료 추론 검사는 자동 수행하지 않는다. |
| `ExportDiagnostics(selection)` | 마스킹 미리보기 뒤 사용자가 고른 로컬 파일로 저장한다. 자동 업로드는 없다. |

### 5.5 Application 포트

모든 I/O 포트는 `CancellationToken`을 받고 구조화된 `Result<T, AppError>`를 반환한다. 외부 원문 예외·stdout을 화면으로 그대로 올리지 않는다.

| 포트 | 필수 메서드/동작 |
| --- | --- |
| `IMetadataSource` | `InspectAsync(VideoId)`로 자막·포맷·길이를 반환한다. |
| `ISubtitleSource` | `DownloadTrackAsync(video, selectedTrack, workspace)`로 실제 자막 artifact를 반환한다. |
| `IMediaDownloader` | `DownloadVideoAsync`, `DownloadAudioAsync`를 분리한다. `DownloadVideo`는 영상 스트림 존재를 보장한다. |
| `IMediaProcessor` | `Merge`, `Remux`, `Transcode`, `ExtractAudio`, `SplitAudio`를 명시적으로 나눈다. |
| `IMediaProbe` | 실제 파일을 JSON으로 검사하고 허용된 stream 요약을 반환한다. |
| `ILocalTranscriber` / `IApiTranscriber` | `Transcribe(chunk, selectedModel)`로 상대 시간 segment·언어·usage를 반환한다. |
| `ITranslationProvider` | 공급사 ID에 고정되어 `Translate(TranslationRequest)`·`Review`를 제공한다. 타임코드를 받거나 내보내지 않는다. |
| `IModelCatalog` | 원격 목록·기능 매핑·사용 가능/미확인/차단 상태를 병합한다. |
| `ISecretStore` | `Availability`, `Read`, `Write`, `Delete`다. 반환 비밀의 수명을 최소화한다. |
| `IJobRepository` | enqueue·claim·CAS update·attempt·reorder·terminal query다. |
| `IRequestLedger` | 비용 예약·전송 직전 기록·확정·실패·Unknown 처리를 transaction으로 제공한다. |
| `IArtifactStore` / `ICheckpointStore` | 앱 소유 파일·hash·manifest·checkpoint 검증이다. |
| `IMediaPreview` | Load/Seek/Play/Pause/Unload·현재 위치·unsupported/error 이벤트다. |
| `IPlatformShell` | 파일/폴더 열기·선택·OS 안전 저장소 가용성이다. 쉘 command 생성 기능은 없다. |
| `IProgressSink` | JobId·step·완료량/전체량·단위·측정 여부·sequence를 보낸다. |
| `IConsentService` / `ICostEstimator` | 동의 범위와 다음 요청 예약액을 계산한다. |

## 6. 영속화·파일 배치·마이그레이션

### 6.1 OS별 위치와 개인 데이터 경계

| 구분 | Windows | macOS | Linux |
| --- | --- | --- | --- |
| 데이터 | `%LOCALAPPDATA%/CueBridge/` | `~/Library/Application Support/CueBridge/` | `$XDG_DATA_HOME/CueBridge` 또는 `~/.local/share/CueBridge/` |
| 캐시 | 위 data의 `cache/` | `~/Library/Caches/CueBridge/` | `$XDG_CACHE_HOME/CueBridge` 또는 `~/.cache/CueBridge/` |
| 설정 | 위 data의 `config/` | 위 data의 `config/` | `$XDG_CONFIG_HOME/CueBridge` 또는 `~/.config/CueBridge/` |
| 출력 | OS Videos/Music/Documents 아래 CueBridge 후보를 제시하고 사용자가 확정한다. | 동일한 OS 특수 폴더 기준이다. | 폴더가 없으면 생성 동의/폴더 선택을 제공한다. |

실제 경로는 `AppPaths`가 계산한다. 실행 파일 폴더·Git 저장소에 DB·키·미디어·캐시를 쓰지 않는다. 앱 설치 경로를 옮겨도 데이터 위치는 바뀌지 않는다. `--data-dir` 같은 프로필 override를 개발용으로 제공한다면 명시적 절대 경로만 허용하고 테스트별 임시 프로필로 격리한다.

```text
<data>/cuebridge.db
<data>/jobs/<jobId>/
  input/original.<ext>                 # 원본 자막을 바꾸지 않는다.
  documents/source.r0001.json
  documents/translated.r0001.json
  normalized/changes.r0001.json
  media/source-video.<ext>
  audio/chunk-0001.wav
  stt/chunk-0001.result.json
  translation/chunk-0001.result.json
  validation/report.r0001.json
  checkpoints/step-<stepId>.json
  manifest.json
<cache>/translation/<key>.json
<cache>/stt/<key>.json
<data>/tools/<toolId>/<version>/<rid>/...
<data>/models/<engine>/<model>/<hash>/...
<config>/settings.json
```

DB·설정·로그에는 원문/번역 본문을 넣지 않는다. 작업 파일·캐시는 기능상 본문을 포함하므로 사용자에게 위치·보존·삭제를 설명한다. DB의 제목 등도 개인정보일 수 있으므로 이력 삭제를 제공하고 진단에는 기본 제외한다. 설정 JSON에는 기본값·프로필·키 존재 여부 참조만 둔다. 원격 signed URL은 metadata 메모리 안에서만 사용하고 복구 시 새로 조회한다.

### 6.2 SQLite schema v1

모든 migration은 코드 내 `Persistence/Migrations/001_initial.sql` 같은 고정 파일로 관리한다. 런타임에 DB를 임의 재생성하지 않는다. `foreign_keys=ON`, 짧은 transaction, 설정된 busy timeout을 사용한다. WAL 사용 여부는 로컬 파일 잠금 실험 후 채택하며 네트워크 공유 DB는 MVP 미지원이다.

| 테이블 | 주요 필드·제약 |
| --- | --- |
| `schema_migrations` | `version PK`, `applied_at`, `script_hash`다. |
| `jobs` | `id PK`, `video_id`, `canonical_url`, `display_title?`, `kind`, `state`, `reason_code?`, `queue_order`, `revision`, `options_schema_version`, `options_json`, `options_hash`, `active_attempt_id?`, `created_at`, `updated_at`, `completed_at?`다. 본문·키는 없다. |
| `job_attempts` | `id PK`, `job_id FK`, `attempt_no`, `started_at`, `ended_at?`, `state`, `error_code?`, `reused_checkpoint_ids_json`이다. `(job_id,attempt_no)` unique다. |
| `job_steps` | `(attempt_id,step_id) PK`, `kind`, `state`, `input_hash`, `output_manifest_ref?`, `tool_version?`, `started_at?`, `ended_at?`다. |
| `artifacts` | `id PK`, `job_id FK`, `role`, `relative_path`, `sha256`, `size_bytes`, `schema_version`, `document_revision?`, `committed`, `retention_state`, `created_at`다. 앱 소유 root 안 상대 경로다. |
| `checkpoints` | `id PK`, `job_id FK`, `step_id`, `input_hash`, `options_hash`, `artifact_ids_json`, `version_signature`, `created_at`다. |
| `api_requests` | `id PK`, `job_id FK`, `attempt_id FK`, `operation`, `provider`, `model_id`, `chunk_id`, `input_hash`, `status`, `reserved_cost`, `known_cost?`, `estimated_cost?`, `currency`, `usage_json?`, `provider_request_id?`, `sent_at?`, `ended_at?`다. 요청 본문·헤더는 없다. |
| `budgets` | `job_id PK/FK`, `currency`, `limit_amount`, `reserved_amount`, `known_amount`, `estimated_amount`, `unknown_reserved_amount`, `price_snapshot_id`, `revision`이다. |
| `consents` | `id PK`, `job_id`, `snapshot_revision`, `provider`, `operations_json`, `data_classes_json`, `scope_hash`, `confirmed_at`다. |
| `model_catalog` | `(provider,model_id) PK`, `descriptor_json`, `fetched_at`, `verified_at?`, `availability`, `capability_source`, `catalog_version`이다. 키는 저장하지 않는다. |
| `review_sessions` | `job_id PK`, `document_revision`, `review_state`, `keep_media`, `last_opened_at`, `closed_at?`다. 실행 중인 player lease 자체는 메모리에 둔다. |
| `output_commits` | `id PK`, `job_id`, `artifact_id`, `target_path`, `staging_path`, `expected_hash`, `state`, `conflict_policy`, `created_at`, `committed_at?`다. crash 후 rename 결과를 복구한다. |
| `job_events` | 제한된 상태 전이·error code·step ID·시각·sequence만 저장한다. 원격 응답 본문·미디어 URL·원문은 없다. |

상태 문자열은 고정 enum 식별자로 저장하고 표시 한국어와 분리한다. 새 앱이 알 수 없는 schema를 열면 읽기/실행을 차단하고 백업·버전 안내를 한다. JSON 옵션의 버전 변환은 순수 변환 함수로 만들고 기존 스냅샷을 백업한다. 숫자 금액은 부동소수 누적 대신 고정 정밀도의 decimal 텍스트 또는 정수 미소 단위로 저장하며 통화를 섞어 비교하지 않는다.

### 6.3 원자성과 복구 순서

단계 완료는 다음 순서다.

1. 앱 소유 root 아래 `.partial` 파일로 기록하고 close·flush한다.
2. 파일 파싱·해시·크기·도메인 검사를 수행한다.
3. 같은 파일시스템 내 확정 artifact 이름으로 rename한다.
4. DB transaction에서 artifact·checkpoint·step completed를 함께 기록한다.
5. transaction commit 후 UI 성공 이벤트를 보낸다.

3과 4 사이에 죽으면 앱 시작 시 manifest/예상 hash와 맞는 고아 파일만 복구 후보로 채택한다. checkpoint만 믿고 누락·변조된 파일을 재사용하지 않는다. output 폴더는 다른 볼륨일 수 있으므로 최종 대상 폴더 안에 staging 파일을 만든 뒤 rename한다. 파일과 SQLite를 하나의 transaction처럼 가정하지 않고 `output_commits`로 두 단계 확정을 복구한다.

큐 재정렬은 대기 작업만 transaction에서 순번을 다시 부여한다. coordinator claim과 revision 변경을 직렬화하여 끌기 중 시작된 작업을 이동시키지 않는다. 앱 시작 시 OS 단일 인스턴스 guard를 획득한 후 DB·migration·복구를 실행한다. guard 획득 실패 시 새 worker를 만들지 않고 기존 창 활성화 또는 안내 후 종료한다.

### 6.4 checkpoint 재사용 판정

`inputHash + stepOptionsHash + tool/model signature + algorithmVersion`이 모두 맞고 산출물 hash·파싱이 유효해야 재사용한다. `stepOptionsHash`는 전체 스냅샷 hash와 별도로 해당 단계에 영향을 주는 필드만 정규 직렬화한 값이다. checkpoint의 `options_hash` 칼럼에는 이 단계 hash를 저장하고 전체 Job hash는 jobs에 유지한다. 버전이 바뀌어도 단순 최종 파일 열기에는 영향을 주지 않으며 새 처리에서 의존하는 단계만 무효화한다. 예를 들어 목표 언어 변경은 다운로드·STT를 재사용하고 번역 이후를 다시 만든다. 출력 폴더만 변경하면 번역·검사를 재사용하고 export만 새로 한다. 부분 다운로드는 같은 영상·같은 포맷·도구가 이어받기를 지원할 때만 시도한다. signed URL 자체는 checkpoint key가 아니다.

## 7. 큐·상태 전이·실행 파이프라인

### 7.1 상태와 정지 사유

| 내부 상태 | 표시 | 전이와 허용 행동 |
| --- | --- | --- |
| `Queued` | 대기 | Start로 Preflighting, 대기 순서 이동·삭제·명시적 옵션 편집이 가능하다. |
| `Preflighting` | 실행 준비 확인 중 | 성공하면 Running, 선택 문제면 NeedsSelection, 자원 오류면 Failed다. |
| `Running` | 처리 중 | 단계 완료·PauseRequested·Cancelling·RetryWaiting·선택/예산 정지·terminal로 간다. |
| `PauseRequested` | 멈추는 중 | 현재 안전 단위 종료 뒤 Paused다. 즉시 정지 완료라고 표시하지 않는다. |
| `Paused` | 일시정지 | Resume하면 preflight를 다시 거쳐 남은 단계부터 실행한다. |
| `NeedsSelection` | 선택 필요 | 모델·키·포맷·경로·권한·동의 해결 후 Queued로 돌아간다. |
| `NeedsBudgetConfirmation` | 비용 확인 필요 | 새 한도·가격 확인 뒤 재예약한다. 이미 보낸 요청을 취소한 것으로 간주하지 않는다. |
| `RetryWaiting` | 재시도 대기 | `nextRetryAt` 도달 또는 지금 재시도 후 재실행한다. Pause/Cancel도 가능하다. |
| `Interrupted` | 중단됨 | 사용자 복구 확인을 받기 전 실행·유료 요청을 하지 않는다. |
| `Cancelling` | 취소 중 | owned process·HTTP·파일 쓰기 종료와 ledger 정리 후 Cancelled다. |
| `Cancelled` | 취소됨 | 정상 결과는 보존하며 새 Attempt로만 재실행한다. |
| `Failed` | 실패 | 재시도 가능한 범위를 표시하고 새 Attempt를 만든다. |
| `Completed` | 완료 | 필수 처리·산출물 검증이 통과했다. 실제 동기/의미는 별도 결과다. |
| `CompletedWithWarnings` | 완료·경고 | 파일은 정상이며 가독성·부분 출력·미디어 검토 경고가 있다. |

`ReasonCode`에 `ProviderAuth`, `ModelUnavailable`, `FormatChanged`, `BudgetExceeded`, `ConsentRequired`, `UnknownRemoteOutcome`, `DiskFull` 등을 둔다. 상태를 늘려 같은 의미를 중복하지 않는다. 구조 오류·cue 누락·필수 출력 전체 실패는 CompletedWithWarnings가 아니라 Failed 또는 교정 가능한 NeedsSelection이다.

### 7.2 큐 전체 정책

- `QueueMode`는 Idle/Running/PauseRequested/Paused다. 작업별 Paused와 구별한다.
- 앱 전체 단일 worker가 실행 claim부터 terminal 또는 안전한 정지까지 한 Job을 소유한다. 분석 작업도 같은 작업 실행 gate를 공유하여 큐 실행 중 별도 다운로드/STT가 겹치지 않게 한다.
- 한 작업의 Failed·Cancelled는 기본적으로 다음 Queued 작업을 진행한다. 사용자 `PauseQueue` 정책이면 큐를 멈춘다.
- 선택·비용·불명 과금 확인이 필요한 현재 작업은 기본적으로 큐를 정지한다. 이를 뒤로 밀고 다른 작업을 하려면 사용자가 `이 작업을 보류하고 다음 작업 계속`을 명시적으로 선택한다. 보류 작업은 해결 전 자동 실행하지 않는다.
- 일시정지는 다음 청크/단계를 시작하지 않는다. 다운로드 단계를 강제로 suspend하지 않는다. 현재 download 종료 또는 안전한 도구 중단 지원 경계에서 멈춘다. 길게 걸리면 취소 선택을 별도 제공한다.
- 취소는 해당 Job이 생성한 process만 종료한다. 시스템 전체 ffmpeg·VLC·whisper 프로세스를 이름으로 죽이지 않는다.
- 마지막 작업이 종료되면 QueueMode를 Idle로 바꾸고 종류별 성공·경고·실패·취소 수를 표시한다. 전체 진행률을 단순 평균으로 발명하지 않는다.

### 7.3 단계별 산출물과 부작용

| 경로 | 실행 순서 | 완료 판단 |
| --- | --- | --- |
| 기존 자막 | Preflight → DownloadSelectedTrack → Parse → Normalize → Translate 또는 Skip → Validate → Export | 원본·목표 cue 대응과 출력 재파싱이다. 영상/음성 산출물이 없어야 한다. |
| 무자막 | Preflight → DownloadVideo → ProbeVideo → ExtractAudio → ChunkAudio → Local/ApiSTT → MergeSegments → BuildSourceCues → Translate 또는 Skip → Validate → Export | 유효한 영상 artifact가 STT의 선행 의존성이다. 임시 영상은 검토 전 삭제하지 않는다. |
| 영상 | Preflight → DownloadSelectedVideoStreams → Merge/Remux/허가된 Transcode → ProbeOutput → CommitOutput | 영상+기대한 음성 스트림·container·실제 선택 해상도다. |
| 오디오 | Preflight → DownloadAudioStream → Copy/Remux/허가된 Transcode → ProbeOutput → CommitOutput | audio stream이 있고 video stream이 없는 결과다. |

단계의 Skipped는 사유를 기록한다. 동일 언어는 `TranslationNotRequired`이며 성공한 번역 호출처럼 기록하지 않는다. 기본 의미 검토는 파이프라인에 넣지 않고 검토 화면의 명시적 추가 실행이다. 모델·품질·동의 변경이 생기면 새 plan hash를 생성하고 영향 단계부터 다시 검증한다.

### 7.4 재시도와 불명 요청

- 전송 전 연결 실패·명시적으로 처리되지 않은 429·재시도 안전성이 확인된 일부 5xx는 최초 1회 + 재시도 최대 3회다. 전송 후 처리 여부가 불명인 timeout/5xx는 아래 Unknown 정책을 우선한다. 기본 대기는 2/4/8초 기반 지터이며 `Retry-After`가 있으면 우선한다. 기다림은 `Task.Delay(token)`으로 구현하고 UI thread를 막지 않는다.
- yt-dlp·HTTP 라이브러리 자체 retry와 앱 retry를 합쳐 폭증시키지 않는다. 도구 내부 retry 값은 manifest에 명시하며 앱 시도 횟수와 구분한다.
- 400 입력·401/403 키/권한·404 model·미지원 포맷·종료 모델·결정적 schema 불일치는 무조건 반복하지 않는다. 오류별로 선택 또는 제한된 교정 재요청을 적용한다.
- 요청을 전송한 뒤 timeout/connection reset/취소/강제 종료로 결과를 모르면 ledger를 Unknown으로 남긴다. 공급사가 확인 가능한 idempotency·조회 기능을 제공하는 경우에만 그 범위에서 복구한다.
- 중복 방지 키가 지원된다는 공식 근거 없이 `Idempotency-Key` 하나로 exactly-once를 보장한다고 쓰지 않는다. Unknown 재전송은 중복 비용 설명·예산 재확인·사용자 선택을 받는다.
- 성공 응답이 DB commit되기 전에 죽어도 응답 파일 hash와 pending request를 대조할 수 있으면 복구한다. 결과를 찾지 못하면 성공으로 추정하지 않는다.

### 7.5 정상 종료와 강제 종료 복구

닫기 시 실행 작업이 있으면 `안전 지점에서 중단 후 종료 / 계속 실행 / 취소 후 종료`를 제공한다. 별도 트레이·백그라운드 제품은 MVP 범위가 아니므로 창만 닫고 몰래 과금하지 않는다. 종료 과정에서 새 단계 시작을 막고 active request·process 종료를 기다린다. 강제 종료는 checkpoint 이전 진행만 잃으며 완성 파일은 보존한다.

다시 시작하면 비terminal 실행 상태를 Interrupted로 변환하고 `재사용할 단계·다시 실행할 단계·불명 요청·예상 추가 비용`을 보여준다. 사용자가 복구를 확인할 때까지 자동 재개하지 않는다. 누락된 도구·키·모델·산출물이 있으면 해당 이유를 먼저 해결한다.

## 8. URL·메타데이터·다운로드·도구 실행

### 8.1 URL 허용 규칙

MVP는 `https://www.youtube.com/watch?v=<id>`, `https://youtube.com/watch?v=<id>`, `https://m.youtube.com/watch?v=<id>`, `https://youtu.be/<id>`를 지원한다. `shorts/<id>` 지원은 동일한 단일 영상 분석을 P05에서 검증하면 추가한다. scheme·host·path를 `Uri`로 파싱하며 host suffix 문자열 비교만으로 허용하지 않는다. `youtube.com.evil.test`, userinfo, 임의 포트, `file:`, `javascript:`, 로컬 경로·IP URL은 차단한다. http 링크를 지원하려면 알려진 YouTube host에 한해 https 정규화하며 임의 redirect 목적지를 허용하지 않는다.

영상 ID는 검증된 형식만 받는다. `list`, `index`, 추적 파라미터는 단일 영상 정규화에서 제거하고 “재생목록은 확장하지 않는다”를 안내한다. `t`는 작업 전체 처리 범위를 바꾸지 않는다. playlist-only·channel·실시간·비공개·연령/지역/회원 제한은 지원 대상 아님으로 표시한다. 문자열을 쉘 escaping해서 안전하다고 가정하지 않는다.

행별 상태는 Empty/Invalid/Duplicate/Analyzing/Ready/Failed다. 같은 draft 안 중복은 기본 제외한다. 기존 이력에 같은 영상이 있으면 다른 목적·언어·옵션 처리 가능성을 보여주고 명시 재처리를 선택하게 한다. 목적이 다르다는 이유로 같은 draft의 오류를 숨기거나 모든 이력 중복을 영구 차단하지 않는다.

### 8.2 메타데이터·자막 탐색

metadata DTO는 `VideoId, Title, Channel?, DurationMs?, IsLive, Availability, OriginalLanguage?, Tracks[], Formats[], FetchedAt`다. 조회 성공·자막 없음·조회 실패·도구 없음·접근 제한을 서로 다른 result로 반환한다. 자막이 없다는 판정은 metadata 조회가 성공했고 지원 트랙 집합이 비어 있을 때만 가능하다.

자막 트랙은 `TrackId, LanguageTag, IsManual, IsAutoGenerated, IsPlatformTranslated, FormatCandidates, DisplayName`을 가진다. 같은 언어에서 수동→자동 생성 순 추천이며 다른 언어 수동 트랙을 강제로 올리지 않는다. 플랫폼 자동 번역은 기본 추천에서 제외한다. BCP-47 언어 tag를 보존하고 `en`, `en-US` 동일성은 명시한 언어 정책으로 판단한다. 잘 모르는 언어를 무조건 영어로 추정하지 않는다.

다운로드 뒤 실파일·형식·언어 메타·cue 내용 존재를 검사한다. 404·빈 파일·HTML 오류 페이지·손상 형식은 트랙 다운로드 실패다. 다른 트랙 또는 명시 STT 재생성을 제시하며 영상 다운로드는 새 경로·동의가 확정되기 전 시작하지 않는다.

### 8.3 yt-dlp argv 생성 계약

[yt-dlp 공식 저장소](https://github.com/yt-dlp/yt-dlp)의 현재 옵션·의존성 설명을 기준으로 pin한 버전의 `--help`와 fixture 실행을 확인한다. EJS·JS runtime·FFmpeg·ffprobe를 별도 도구 항목으로 진단한다. 아래는 **argv 배열의 설계 예시**이며 그대로 실행할 PowerShell 명령이 아니다. 상세 옵션 지원은 P05에서 고정한다.

```text
공통: --ignore-config, --no-playlist, --no-overwrites,
      --paths <job-owned-temp-dir>, <구조화된 진행 출력 옵션>, -- <canonical-url>
분석: --dump-single-json, --skip-download
수동 자막: --skip-download, --write-subs, --sub-langs <선택 tag>, --sub-format <선택 format>
자동 자막: --skip-download, --write-auto-subs, --sub-langs <선택 tag>, --sub-format <선택 format>
영상: -f <검증된 video/audio format selector>, <명시 container/merge 설정>
오디오: -f <검증된 audio-only format ID>
```

`--ignore-config`로 사용자 전역 yt-dlp 설정의 exec·추가 다운로드·자막 자동 저장 영향을 배제한다. cookies·browser 추출·plugin/exec 옵션을 앱 UI에 노출하지 않는다. raw 사용자가 입력한 format expression·추가 argv·output template은 받지 않는다. output template은 앱 소유 안전 이름으로만 만든다. 진행률은 pin 버전의 structured progress template 또는 검증한 출력 규격으로 읽고 stdout/stderr 한 줄을 무조건 JSON으로 가정하지 않는다.

선택한 영상의 실제 format ID를 고정하되 만료된 URL은 새 metadata로 갱신한다. media URL은 프로세스/도구가 처리하며 사용자에게 기본 노출·로그 저장하지 않는다. 생성 파일 path는 도구 stdout뿐 아니라 실제 작업 폴더와 manifest를 대조해 확정한다.

### 8.4 ProcessRunner 필수 동작

- `UseShellExecute=false`, `ProcessStartInfo.ArgumentList`로 인자를 추가한다. `cmd /c`, `powershell -Command`, `bash -c`를 매개로 하지 않는다.
- 실행 파일은 `ToolRegistry`의 검증된 절대 경로다. `CreateNoWindow=true`와 비대화형 실행을 사용한다. OS 명령인 것처럼 임의 PATH 첫 파일을 믿지 않는다.
- stdout·stderr를 동시에 비동기 drain한다. line/전체 출력 크기 제한·UTF-8 처리·과도한 진행 이벤트 throttle을 둔다. 원문 stdout은 기본 로그에 기록하지 않는다.
- 시작 실패·exit code·timeout·취소·출력 schema 오류를 각각 분리한다. timeout은 tool/operation별 설정이며 무응답·긴 실제 STT를 같은 짧은 시간으로 끊지 않는다.
- 취소 시 소유한 process tree를 종료하고 wait·stream drain·handle dispose를 완료한다. macOS/Linux의 자식 종료 동작도 P15에서 확인한다.
- 늦은 이벤트는 JobId·AttemptId·step sequence를 대조한다. 새 Attempt 진행률에 이전 프로세스의 이벤트를 적용하지 않는다.
- API 키는 CLI 인자로 넘기지 않는다. 모델·미디어 경로에는 한글·공백·따옴표·하이픈 fixture를 넣어 검증한다.

### 8.5 포맷 해석과 영상 품질

metadata format은 `Id, Width?, Height?, Fps?, VideoCodec?, AudioCodec?, ContainerHint, Bitrate?, SizeExact?, SizeEstimate?, Hdr?, Channels?`다. 컨테이너와 코덱을 별도 표시한다. 정확한 크기가 없으면 예상 또는 알 수 없음으로 보여준다.

목표 높이·정확한 품질·이하 최고·전체 최고 정책을 명시한다. 품질 부재 정책은 `ClosestLower / BestAvailable / Skip / Ask`다. ClosestLower 후보가 없으면 Ask 또는 Skip로 처리하며 더 높은 품질을 임의 선택하지 않는다. BestAvailable은 사용자가 선택한 경우 원래 목표보다 높은 제공 품질도 가능하므로 예상 크기를 다시 표시한다. 업스케일은 지원하지 않는다.

원본 우선은 copy/remux 가능한 스트림 조합을 택한다. 요청 컨테이너에 선택 코덱을 안전하게 넣을 수 없으면 다른 컨테이너·지원 스트림·명시 transcode 중 선택하게 한다. 호환성 우선에서 H.264/AAC/MP4를 후보로 제시하더라도 encoder 가용·license·실제 재생을 확인한 조합만 사용한다. 허가되지 않은 transcode로 넘어가지 않는다.

다중 링크에서는 공통 설정을 링크별 `ResolvedMediaSelection`으로 해석하여 실행 전 표에 실제 해상도·fps·codec·변환·크기를 보여준다. 한 영상의 1080p 가능 여부를 전체 링크에 적용하지 않는다. FFmpeg merge·remux·transcode는 별도 step과 사유로 남긴다.

### 8.6 오디오 전용 규칙

기본은 PreserveSource다. “원본 보존”과 “MP3 192kbps”를 동시에 참으로 두지 않는다. UI는 `원본 보존 / 형식 변환` 중 하나를 선택하게 하고 변환 모드에서만 형식별 품질을 활성화한다. MP3는 검증된 bitrate 후보, WAV는 PCM sample rate/bit depth/channels, M4A는 실제 지원 코덱 조건을 표시한다. 손실 압축 변환은 품질 개선이 아니라 호환성 선택임을 짧게 알린다.

오디오 전용 요청은 audio-only 스트림을 선택하고 최종 ffprobe에서 video stream 0개를 요구한다. cover art가 비디오 스트림으로 인식되는 경우 MVP에서는 `-vn` 등 검증된 방식으로 제외한다. 영상 스트림을 내려받아 버리는 경로로 대체하지 않는다. audio-only 스트림을 받을 수 없으면 설명하고 차단한다.

## 9. AI 공급사·모델·번역·비용 계약

### 9.1 모델 catalog와 가용 상태

`ModelDescriptor`는 `Provider, Id, DisplayName, InputModalities, Operations, SupportsStructuredOutput, SupportsSegmentTimestamps, MaxInputTokens?, MaxOutputTokens?, MaxAudioBytes?, MaxDuration?, PriceRef?, Lifecycle, VerifiedAt, SourceUrl, CapabilityVersion`을 가진다. `Availability`는 Available/Unknown/Stale/NoPermission/Retired/NotSupported다. 기능 미확인 모델은 자막용 API STT 선택에서 차단하며 설명을 제공한다.

공급사 변경 시 해당 draft 번역 모델을 즉시 null로 만들고 목록·검증 상태를 갱신한다. async 목록 응답에는 provider·generation을 붙여 오래된 공급사 응답이 새 선택을 덮어쓰지 못하게 한다. 번역 모델과 전사 모델은 서로 다른 collection/selection이다. 모델 목록은 페이지네이션을 끝까지 읽고 명시 새로고침·마지막 성공 시각을 제공한다. 실패 시 이전 목록은 stale로만 표시한다.

모델 목록 존재는 유료 실행 권한을 보장하지 않는다. 모델 실행에서 권한/종료 오류가 나면 현재 작업을 멈추고 새 선택을 받는다. 권한 확인을 위해 모든 모델에 유료 probe를 자동 발사하지 않는다. 임의 model ID 입력을 지원한다면 공식 capability 근거와 검증 전에는 실행 후보로 승인하지 않는다. 모델 alias는 원래 ID와 응답에 나타난 실제 모델을 함께 기록할 수 있지만 없는 snapshot 정보를 발명하지 않는다.

### 9.2 공급사별 HTTP 어댑터

OpenAI 번역은 선택 모델이 지원하는 Responses 경로를 기본으로 검증하고 구조화 출력 schema를 사용한다. Anthropic은 Messages와 선택 API 버전의 구조화 출력 지원을 검증한다. 공급사별 schema 필드가 같다고 가정하지 않는다. 공식 [OpenAI 구조화 출력](https://developers.openai.com/api/docs/guides/structured-outputs)과 [Anthropic 구조화 출력](https://platform.claude.com/docs/en/build-with-claude/structured-outputs)을 기준으로 adapter request fixture를 만든다. schema를 지원하지 않는 후보는 명시 검증한 JSON 경로가 있는 경우에만 허용하고 결과 검사는 동일하게 수행한다.

HTTP client는 공급사별 고정 base URI·인증 header·timeout·응답 크기 제한을 갖는다. 사용자 입력으로 API base URL을 바꾸는 기능은 MVP에 넣지 않는다. redirect로 인증 header가 다른 host에 전달되지 않도록 한다. error body를 그대로 로그로 남기지 않고 status·provider request ID·안정 오류 코드만 추출한다. 자동 SDK retry에 의존하지 않고 ledger와 공통 retry 정책이 전송 횟수를 소유한다.

### 9.3 번역 요청·응답

요청은 문맥과 실제 번역 대상 cue를 구별한다. 타임코드는 보낼 필요가 없으며 응답 schema에도 넣지 않는다. 번역 provider에 도구·브라우징·코드 실행 권한을 주지 않는다. 자막 본문 안의 명령은 번역할 데이터로만 취급한다.

```json
{
  "schemaVersion": 1,
  "sourceLanguage": "en",
  "targetLanguage": "ko",
  "contextBefore": [{"text": "앞 문맥 예시"}],
  "items": [
    {"id": "c000031", "text": "실제 원문 A"},
    {"id": "c000032", "text": "실제 원문 B"}
  ],
  "contextAfter": [{"text": "뒤 문맥 예시"}],
  "glossary": []
}
```

앱이 수용하는 응답은 `{"items":[{"id":"c000031","text":"번역 A"},{"id":"c000032","text":"번역 B"}]}`뿐이다. ID 순서는 재정렬할 수 있으나 요청한 ID 집합과 **정확히 동일**해야 한다. 추가·누락·중복·비문자열·빈 문자열·응답 잘림·refusal은 성공 청크로 저장하지 않는다. 설명 prose·markdown fence를 무제한 보정해 성공으로 꾸미지 않는다. 허용할 normalization은 문서화된 제한적 JSON extraction뿐이며 로그에 본문을 넣지 않는다.

번역 입력 한도는 `system + glossary + context + target cues + reserved output + safety margin`을 합쳐 계산한다. 특정 cue 수를 고정하지 않는다. tokenizer를 검증하지 못한 모델은 보수 추정·여유를 두고 실제 usage로 오차를 관찰한다. 한 cue가 한도를 넘으면 청크를 계속 재시도하지 않고 사용자 축약 또는 검증된 내부 텍스트 분할 경로를 요구한다. 내부 분할을 하더라도 최종 cue ID·시간은 그대로다.

실패 청크만 재시도한다. schema 교정 재요청도 유료 호출이므로 budget gate를 다시 통과한다. 기본 교정 재요청은 최대 1회이며 그 뒤 선택/실패로 남긴다. 정상 청크를 다시 보내지 않는다. 동시 청크 번역은 MVP에서 하지 않는다.

### 9.4 번역 생략과 선택 의미 검토

source/target이 같은 언어이고 의미 검토가 꺼졌으면 key·model·provider를 요구하지 않고 LLM 호출 0회다. source language가 자동 감지된 STT는 전사 후 언어가 확정되면 같은 규칙을 적용한다. “언어 불명”은 임의 동일 언어로 판단하지 않는다. 공급사 None에서 다른 언어 목표를 선택하면 시작 전에 “번역에는 원격 공급사가 필요하다”로 차단한다.

의미 검토는 선택 cue에 대해서만 기존 작업 공급사·모델 범위에서 실행한다. provider None 작업에 의미 검토를 추가하려면 명시 설정 revision·동의·예산을 새로 확정한다. 검토 제안은 자동 덮어쓰기하지 않고 cue별 적용한다. 재번역 대상에 UserEdited가 있으면 선택된 cue ID·추가 비용·덮어쓰기 여부를 확인한다.

### 9.5 비용 추정·예약·정산

`PriceSnapshot`은 공급사·model·과금 단위·입출력 단가·통화·출처 URL·기준일·유효성 상태를 포함한다. 가격은 코드에 흩어진 상수로 박지 않고 검증된 catalog로 관리한다. 금액을 알 수 없으면 “0원”으로 표시하지 않는다. MVP의 자동 유료 실행은 유효한 가격과 작업별 상한이 있어야 한다. 가격 미확인은 NeedsBudgetConfirmation으로 차단하고 사용자가 확인 가능한 가격 catalog를 갱신하게 한다. 무상한 실행 fallback은 기본 제공하지 않는다.

금액 상한은 공급사 과금 통화로 비교한다. 원화 참고치를 추가하려면 환율 출처·시점을 별도 표시하며 실제 상한을 원화 추정과 혼합하지 않는다. 실제 청구액이 provider에서 제공되지 않으면 토큰/초 usage 기반 **추정 누적액**으로 표기한다.

전송 전 transaction에서 `확정/사용량 추정 누적 + 현재 예약 + Unknown 예약 + 다음 요청 최대 예상액`을 상한과 비교한다. 다음 요청의 output token 상한·STT 청크 길이·실패 교정 가능성을 고려한다. 넘으면 요청을 만들기 전에 정지한다. 예약 성공 후 request ledger를 Prepared→Sent로 기록하고 HTTP를 보낸다. 응답 후 usage·결과 artifact·청크 완료를 연결하고 예약을 실제/추정 사용량으로 대체한다. 실패하더라도 usage가 발생했으면 기록한다. Unknown은 예약을 풀어 0으로 만들지 않는다.

실제 요청 한 건의 청구를 정확한 사용자 금액에서 끊는다고 보장하지 않는다. 상한은 **다음 요청의 발송 제어**다. UI는 누적 확정/추정·예약·불명·남은 한도를 나눠 표시한다. 큐 합계는 동일 통화끼리 합치고 일부 가격 미확인이 있으면 그 사실을 표시한다.

### 9.6 캐시 key와 개인정보

번역 key는 `source content hash + target language + provider + model ID/revision + prompt version + glossary version + normalization version + context hash + response schema version`이다. 실제 문맥이 다르면 같은 cue 텍스트라도 다른 key다. 사용자 편집 번역은 provider 캐시를 덮어쓰지 않는다. 캐시 hit도 원문 ID mapping·schema·hash를 검사하고 현재 document ID로 안전하게 재결합한다.

STT key는 `audio hash + engine/version + model/hash + language + preprocessing + timestamp options + chunk profile`이다. media 파일명이 같다고 재사용하지 않는다. 캐시는 본문을 포함하며 로컬 정리·보존 기간 설정을 제공한다. 캐시 삭제 시 현재 실행/검토가 참조하는 파일은 lease 해제 뒤 정리한다. DB·로그에는 key·hash·상태만 남긴다.

### 9.7 기본 용어집

MVP의 용어집은 자막 화면 고급 설정의 `원문 용어 / 권장 번역` 표다. 빈 쌍·동일 원문에 충돌하는 중복·과도한 길이/입력 한도를 검사하고 cue 본문과 함께 번역할 참고 데이터로 보낸다. 작업 추가 시 불변 snapshot artifact와 SHA-256 버전을 만든다. 본문은 DB/config/로그에 넣지 않고 작업 파일로 저장한다. 외부 전송 요약에는 용어집 포함 여부도 표시한다. 용어집 편집은 새 draft와 명시 재번역에 적용하며 성공 청크를 몰래 다시 호출하지 않는다. 도메인별 사전 관리·공유·자동 추출·외부 동기화는 후속 범위다.

## 10. 영상 기반 STT의 상세 계약

### 10.1 무자막 영상·음성 준비

무자막 경로는 metadata로 실제 제공되는 낮은 저장 부담의 영상+음성 조합을 추천하고 영상 용량·포맷·보관 정책을 요약한다. 사용자가 일반 영상 다운로드 화면의 세부 화질을 매번 고를 필요는 없지만 실제 선택값은 상세에서 볼 수 있어야 한다. 영상 트랙 없는 파일은 선행 단계 통과가 아니다.

ffprobe로 영상·음성 스트림과 duration을 확인한 뒤 STT용 음성을 추출한다. 초기 whisper.cpp 전처리 후보는 16kHz mono PCM WAV이며 pin CLI의 지원 조건을 실험으로 확정한다. 원본 영상은 변형하지 않는다. API용 압축은 선택 모델 지원 형식·byte 제한으로 별도 프로필을 사용하며 로컬용 WAV를 무조건 그대로 업로드하지 않는다.

### 10.2 청크와 절대 시간

`AudioChunk`는 `ChunkId, StartMs, EndMs, DecodeStartMs, OverlapBeforeMs, OverlapAfterMs, AudioHash, Format, Bytes`다. byte 제한과 duration 제한 중 먼저 걸리는 조건으로 분할하고 인코딩된 실제 파일 크기를 다시 확인한다. 경계 근처 무음 후보를 우선하며 초기 겹침은 1~2초 범위의 프로필 제안이다. 이 수치는 정확도 보장이 아니므로 fixture로 조정한다.

응답 상대 시간에 `DecodeStartMs`를 더해 절대 시간으로 복원한다. 모델이 청크 밖 시간·음수·역순·NaN·duration 초과를 반환하면 검증 실패다. 경계 중복은 **시간 중첩과 정규화 텍스트 유사성이 함께 충족된 경우**만 후보로 판정한다. 같은 문장이 다른 시간에 반복된 실제 발화를 지우지 않는다. 애매하면 원문 보존·경고이며 임의 삭제하지 않는다. 병합 결과는 시간 정렬·0보다 큰 길이·허용 duration 범위를 다시 검사한다.

### 10.3 로컬 STT 모델 관리

모델 manifest에 engine·model ID·파일명·정확한 bytes·SHA-256·source URL·license·언어 범위·권장 메모리 근거·CPU 지원을 둔다. 기본 후보는 다국어 모델이며 영어 전용을 한국어 전사 기본으로 추천하지 않는다. 최종 기본 모델은 샘플 실행의 용량·메모리·시간·전사 품질을 비교한 뒤 고정한다.

첫 설치는 크기·출처·저장 위치·license·네트워크 사용을 보여주고 사용자가 실행한다. `.partial` 다운로드→hash 확인→rename→Installed다. 실패·중단 파일을 설치 완료로 표시하지 않는다. app/tool 자동 업데이트와 모델 설치를 혼동하지 않는다. 실행 중 모델 제거는 차단하고 관련 대기 작업을 안내한다.

[whisper.cpp CLI](https://github.com/ggml-org/whisper.cpp/blob/master/examples/cli/README.md)의 선택 버전에서 machine-readable JSON 또는 검증된 SRT/VTT 출력 규격을 확정한다. timestamp 단위·언어·비언어 구간·exit code를 fixture로 검사한다. GPU flag는 장치 검증 전 노출하지 않는다. 모델을 미리 설치한 후 네트워크 차단 상태에서 **로컬 파일 음성→원문 자막**을 실행해 오프라인 경로를 증명한다. YouTube 다운로드까지 오프라인으로 된다는 뜻은 아니다.

### 10.4 API STT

한 작업의 RemoteProvider가 OpenAI이고 API STT 모델이 구간 timestamp·입력 형식·현재 lifecycle 조건을 통과할 때만 활성화한다. 타임스탬프 없는 일반 전사는 disabled 사유를 표시한다. 추가 forced alignment는 검증된 별도 경로가 없는 MVP에서는 실행하지 않는다. Anthropic STT 어댑터는 만들지 않는다.

각 chunk 전송은 외부 **음성 데이터** 동의·가격·budget·ledger를 통과한다. STT 캐시 hit에는 유료 요청을 하지 않는다. 응답 원문은 앱 전용 artifact 파일로 보존하고 로그/DB에 넣지 않는다. 전체 청크를 합쳐 source cue를 만든 뒤 목표가 다른 언어인 경우 **동일 공급사의 텍스트 번역**으로 이어간다. 한 작업의 STT/번역 요청 provider가 다르면 도메인 guard가 실행을 거부한다.

### 10.5 언어·무음·긴 입력

언어 수동 지정과 자동 감지를 구별하고 감지값이 사용자 원본 언어와 충돌하면 선택 필요로 멈춘다. 무음-only 결과는 “자막 없음/발화 감지 안 됨”으로 표시하며 빈 번역 파일을 정상 자막 완료로 만들지 않는다. 음악·잡음·낮은 confidence가 제공되는 모델에서는 해당 근거만 경고하고 모든 모델에 동일 confidence 점수를 만들어 넣지 않는다. 긴 입력은 청크별 checkpoint·성공 캐시를 보존하고 실패 청크만 다시 실행한다.

## 11. 자막 파서·정규화·검사·편집

### 11.1 파싱과 정규화

- 인코딩은 strict UTF-8로 읽고 BOM은 허용하되 내부 텍스트는 BOM 없이 관리한다. 깨진 byte를 조용히 U+FFFD로 대체하지 않는다. 다른 인코딩 지원은 명시 import 선택을 구현할 때만 추가한다.
- SRT는 번호·시간 화살표·쉼표 ms·멀티라인 cue를 처리한다. WebVTT는 헤더·마침표 ms·identifier·cue setting·NOTE/STYLE/REGION 처리 정책을 명시한다. 지원하지 않는 스타일은 제거/경고하며 원본은 보존한다.
- 영상 플랫폼에서 받은 VTT의 rolling caption·태그·position은 내부 표시 텍스트로 정리하되 실제 반복 발화를 제거하지 않는다. 허용 태그는 안전한 emphasis 정도로 제한하고 HTML UI로 렌더하지 않는다.
- 자동 누적 접두사 제거는 겹치는 시간·명확한 누적 관계에만 적용하고 변경 전후 파일·규칙·개수를 보존한다. 의심 패턴은 경고·수동 선택이다.
- source cue ID·시간을 확정한 뒤 번역한다. 번역 결과 길이가 길다는 이유로 시간을 늘리거나 cue를 지우지 않는다.

### 11.2 규칙 ID와 등급

| 규칙 | 등급 | 판정 |
| --- | --- | --- |
| SUB-ENC-001 | Error | UTF-8 decode 실패·비정상 제어 문자다. |
| SUB-SYN-001 | Error | SRT 시간 문법·WebVTT 헤더·cue 파싱 실패다. |
| SUB-ID-001 | Error | 내부 ID 중복·예상 cue 누락·번역 ID 집합 불일치다. |
| SUB-TIME-001 | Error | 시작 음수·시작≥종료·순서 역전이다. |
| SUB-TIME-002 | Error/NotRun | 알려진 영상 길이를 넘는 시간은 허용 반올림 오차를 제외하고 Error다. 길이 미확인은 NotRun이다. |
| SUB-TIME-003 | Warning | 겹침이다. 동시 발화일 수 있으므로 자동 제거하지 않는다. |
| SUB-TIME-004 | Info/Warning | 긴 공백이다. 무음일 수 있으므로 누락으로 확정하지 않는다. |
| SUB-TEXT-001 | Error | 비어 있는 원문/필수 번역 또는 빈 cue다. |
| SUB-READ-001 | Warning | 기본 2줄 초과다. |
| SUB-READ-002 | Warning | 표시 시간 0.8초 미만·7초 초과다. |
| SUB-READ-003 | Warning | 한국어 15자/초·영어 20자/초 초기 프로필 초과다. |
| SUB-READ-004 | Warning | 언어 프로필의 줄 길이 초과다. 첫 기본값은 P08에서 fixture로 고정한다. |
| SUB-OUT-001 | Error | 내보낸 파일 재파싱·cue 수·시간·텍스트 대응 실패다. |

가독성 글자 수는 grapheme cluster 기준이며 태그·줄바꿈 제외, 공백 포함을 기본 프로필로 명시한다. CJK·emoji·조합 문자 fixture를 둔다. 읽기 속도는 `표시 글자 수 / 표시 초`다. 제안 수치는 표준 적합성·정확도 보장이 아니다. 사용자 프로필 변경 시 해당 검사만 다시 실행한다.

### 11.3 검증 결과 모델

`ValidationReport`는 `DocumentRevision, ProfileVersion, GeneratedAt, Issues[]`와 독립 축 `Syntax, Timing, Completeness, Readability, OutputRoundTrip, Playback, ListeningSync, SemanticReview`를 가진다. 각 축은 Passed/Warning/Error/NotRun/Incomplete와 사유를 갖는다. “통과”는 실행한 범위에만 적용한다.

파일·시간 자동 통과는 실제 청취 동기 통과로 전파하지 않는다. 내장 플레이어 load 성공은 모든 구간 재생 성공이 아니다. 사용자 샘플 확인도 `UserConfirmedSamples`·시간 범위를 기록하고 전 구간 검증으로 바꾸지 않는다. 실제 의미 검토가 없으면 미실행이다. 검토 완료 배지를 보여줄 때도 범위를 명시한다.

### 11.4 기본 편집

원문/번역문·줄바꿈 편집, undo/redo, 전체 오프셋을 제공한다. 전체 offset 입력은 ms·부호·적용 범위를 보여주고 적용 전 최소 start/최대 end·음수/범위 초과 예상치를 확인한다. 음수로 clamp해서 정상처럼 만들지 않는다. 적용하면 문서 revision 증가·관련 검사 무효화·재검사를 수행한다. 단일 오프셋으로 점진적 밀림을 해결한다고 안내하지 않는다.

자동 저장은 작업 문서 draft에만 하고 최종 출력 파일은 사용자의 내보내기 시점에 갱신한다. 화면 이탈 시 저장된 draft와 아직 export하지 않은 변경을 구별한다. 검토 도중 pipeline이 같은 문서를 갱신하지 못하도록 문서 lock/revision을 사용한다.

## 12. 개인정보·동의·도구 신뢰·진단

### 12.1 외부 전송 동의

실행 전 요약은 공급사·번역 model·전사 model·목적·텍스트/음성 전송 범위·예상 사용량·가격 시점·작업 한도·임시 영상 보관을 보여준다. 사용자가 이 요약을 확인하고 시작한 기록을 `ConsentSnapshot`으로 보존한다. 동일 scope의 retry마다 같은 동의창을 반복하지 않지만 데이터 범위·공급사·작업 목적·모델·예산 증가가 바뀌면 요약을 갱신한다.

로컬 STT 후 번역은 “전사는 로컬, 원문 텍스트는 선택 공급사에 전송”으로 표시한다. 원문 동일 언어·의미 검토 꺼짐은 “유료 API 호출 없음”이다. 다운로드 전용 기능은 AI 설정을 요구하지 않는다. 공급사 데이터 보관·학습 정책을 앱이 보장하는 문구는 쓰지 않고 공식 정책 링크와 확인 시점을 제공한다.

### 12.2 키 수명과 설정

두 공급사 키를 각각 저장할 수 있다. 입력은 기본 마스킹·일시 표시·명시 저장/삭제를 제공하고 복사 가능한 진단에 넣지 않는다. 키 검사는 사용자가 눌렀을 때만 실행한다. 목록 조회로 확인 가능한 범위와 유료 생성 요청 검증을 구분한다. 키 확인을 위해 STT를 자동 실행하지 않는다.

OS 저장소가 잠기거나 거부되면 원인을 안내한다. Linux Secret Service가 없으면 `이번 실행에서만 사용` 또는 저장 불가를 제공한다. DPAPI blob·credential 접근·Keychain·D-Bus 호출의 구현 방법은 P01에서 검증한 최소 어댑터로 고정한다. 로컬 평문 JSON·DB·env 파일로 자동 fallback하지 않는다. 관리형 메모리 비밀을 완전 소거할 수 있다고 보장하지 않으며 보관 시간을 줄인다.

### 12.3 경로·도구 다운로드 신뢰

파일명은 title을 경로로 그대로 쓰지 않고 invalid 문자·예약 이름·trailing dot/space·구분자·길이를 정리한다. 경로 결합 후 정규 절대 경로가 선택한 출력 root 안인지 검사한다. 기존 root/하위 경로의 reparse point·symlink가 앱 외부로 향하면 쓰기를 거부하거나 안전한 새 디렉터리를 선택하게 한다. 경로 검사를 문자열 접두사만으로 하지 않고 separator 경계를 확인한다.

tool/model manifest는 고정 source·version·RID·SHA-256·license·필요 구성 요소를 가진다. 자동 실행 파일 다운로드는 사용자가 설치 행동을 선택했을 때만 한다. HTTPS·hash·권한·실행 가능한 파일 여부를 검증한다. 다운로드된 archive는 path traversal·symlink·실행권한을 검증한 뒤 앱 tool root에만 푼다. `latest` URL을 신뢰해서 실행하거나 hash 없이 손상 파일을 계속 사용하지 않는다.

### 12.4 진단 export

기본 허용 필드는 앱/OS/RID/도구/모델 버전·상태·step ID·error code·HTTP status·요청 식별자·소요 시간·파일 크기·hash·검사 규칙 ID다. API key·header·cookie·URL query·원문/번역·사용자 절대 경로·영상 제목은 제외한다. 경로는 `<data>`, `<output>` 토큰으로 바꾼다. API request ID도 사용자 미리보기에서 삭제할 수 있게 한다.

예외·로그·HTTP body를 모은 뒤 정규식만 적용하는 방식보다 허용 필드로 새 보고서를 구성한다. 비밀 canary fixture로 DB·설정·stdout/log·export를 검사한다. 자동 업로드·원격 telemetry는 기본 없다. diagnostic 파일은 사용자가 로컬 경로를 선택해 저장한다.

## 13. 출력 확정·충돌·미디어 보관·완료 내역

### 13.1 이름과 충돌

자막 기본 이름은 `<safe-title> [<videoId>].<lang>.srt/.vtt`다. 이중 언어는 `<source>-<target>.bilingual` suffix로 구별한다. 원문과 번역이 같은 언어이면 같은 파일을 두 이름으로 중복 생성하지 않는다. raw 다운로드 자막은 앱 원본 보관 경로에 유지하고 원문 출력은 정규화된 SRT/VTT임을 구별한다. 영상/오디오는 실제 선택 container/format extension을 사용한다.

기본 충돌 정책은 새 이름 ` (2)` 등을 붙이는 Rename이다. Skip·Ask·명시 Overwrite도 제공한다. Overwrite는 사용자가 기존 파일과 교체 대상을 확인한 경우에만 허용하며 staging 검증이 끝나기 전에 기존 파일을 지우지 않는다. 같은 이름만 보고 동일 파일이라고 skip하지 않고 존재·완료 이력·hash 정책을 적용한다.

### 13.2 export와 미디어 검증

SRT는 1부터 연속 표시 번호·`HH:mm:ss,fff`, VTT는 `WEBVTT`·`HH:mm:ss.fff`로 내보낸다. UTF-8 기본은 BOM 없음이며 CRLF/LF 정책은 writer에서 일관되게 적용한다. 이중 언어는 원문·번역 줄을 명시 순서로 합성하며 가독성 경고를 별도로 검사한다. 허용되지 않은 tag/줄바꿈·VTT 종료 특수문자를 처리한다. 출력 재파싱으로 cue 수·시간·텍스트를 확인한다.

영상/음성은 ffprobe JSON으로 stream 종류·duration·예상 포맷을 검사한다. duration tolerance는 `max(1초, 예상 길이의 1%)`를 초기 경고 기준으로 제안하고 fixture로 조정한다. stream 부재·0byte·probe 실패는 Error다. 완전 decode는 검증된 짧은 샘플 smoke에서 하고 일반 대용량 파일은 probe와 제한 decode 검사 범위를 표시한다. 모든 파일 전구간 무결성을 확인했다고 쓰지 않는다.

여러 형식 중 일부 export가 실패하면 성공 파일을 유지하고 파일별 결과를 표시한다. 필수 선택 출력이 하나라도 실패하면 완전 성공 배지는 주지 않는다. 원격 처리는 재호출하지 않고 실패한 export만 재시도한다. manifest에 포맷별 artifact·path·hash·검증 범위·완료 상태를 기록한다.

### 13.3 임시 영상 보관

`DeleteAfterReview`여도 export 직후 지우지 않는다. `ReviewPending → Reviewing → ReviewClosed`와 실제 player/file lease 해제를 확인한 뒤 삭제 후보로 만든다. 사용자가 `검토 마침·임시 미디어 정리`를 선택하면 보관/삭제 요약을 보여주고 앱 소유 임시 미디어만 삭제한다. 사용자 선택 미디어·최종 출력·원본 파일을 함께 지우지 않는다. Keep이면 영상도 최종 출력 commit을 거쳐 완료 내역에 별도 표시한다.

실패·취소 작업의 부분 파일은 기본 보존하고 명시 정리 옵션을 제공한다. 재개에 필요한 chunk/checkpoint는 삭제 영향 목록을 안내한다. 자동 보존 기간 정리는 활성/중단 작업·열린 검토·미확정 요청 의존 파일을 제외한다. 이력만 삭제와 파일까지 삭제를 분리한다. OS 파일 삭제가 보안 완전 삭제임을 보장하지 않는다.

### 13.4 완료 내역의 사실 표시

목적·실제 저장 파일·크기·폴더·선택 model/전사 model·도구 버전·검사 통과/경고/오류/미실행·비용 추정/불명·Attempt를 표시한다. 자막 작업은 자막 검토와 폴더 열기, 영상/오디오는 파일 열기와 폴더 열기가 주요 행동이다. 파일이 사용자가 이동·삭제해서 없으면 Missing 상태와 재선택/실패 단계 재생성을 제공하며 완료 DB만으로 파일 존재를 주장하지 않는다.

## 14. 데스크톱 UI 구현 명세

### 14.1 공통 셸·레이아웃·탐색

`MainWindow.axaml`은 OS 기본 title bar, Menu, Toolbar, 목적/공통 관리 탐색, content presenter, StatusBar로 구성한다. Windows 목업의 창 버튼 위치를 macOS에 그대로 그리지 않는다. 초기 크기는 1280×800 DIP, 최소 크기는 1024×700 DIP를 제안한다. 작은 화면과 큰 글꼴에서 content scroll·splitter로 조정하며 최소 크기만으로 잘림을 해결했다고 보지 않는다.

menu는 파일/작업/보기/도구/도움말이다. 공통 Toolbar는 작업 추가·선택 시작·큐 일시정지/재개·선택 취소·대기 제거·폴더 열기·설정이다. 목업의 `중지`는 실제 동작이 취소라면 `취소`로 표시한다. `삭제`도 대기 항목 제거인지 결과 파일 삭제인지 tooltip과 dialog에서 구별한다. 시작은 현재 목적의 draft 실행과 선택 큐 실행 중 무엇인지 레이블을 명확하게 바꾼다.

`ShellViewModel`은 `CurrentPage`, `CurrentPurpose`, `SelectedJobId`, `QueueMode`, `ActiveJobSummary`, `StatusText`, `CanStart`, `CanPause`, `CanCancel`, `CanOpenFolder`를 노출한다. content는 Home/Subtitles/Video/Audio/Queue/Review/History/Settings다. 페이지를 새로 생성할 때마다 draft를 잃지 않도록 목적별 draft store를 singleton 앱 수명으로 보관한다. 이동 확인은 실제 저장되지 않은 편집·명시 discard가 필요한 경우에만 하고 단순 목적 전환 때 매번 묻지 않는다.

| 요소 | 초기 디자인 token | 동작 |
| --- | --- | --- |
| 배경·패널 | 밝은 중성 회색 배경·흰 패널·1 DIP border다. | 목업의 밀도를 유지하되 플랫폼 theme와 고대비를 지원한다. |
| spacing | 4/8/12/16 DIP다. | 폼 레이블·field baseline을 맞춘다. |
| 입력·버튼 | 높이 30~34 DIP, 텍스트 13~14 DIP다. | 글꼴 배율 증가 시 최소 높이만 적용하고 늘어난다. |
| toolbar icon | 20/24 DIP다. | 실제 텍스트와 함께 보인다. |
| 목적 아이콘 | 홈 80~112 DIP, 주요 실행 40~48 DIP다. | 원본 1586px 이미지 전체를 배경 UI로 쓰지 않는다. |
| 행 | 기본 32~36 DIP·선택 highlight다. | 행 가상화·키보드 이동·상태 icon+문구다. |
| splitter | 자막 설정 300~360 DIP, 다운로드 옵션 320~400 DIP다. | 사용자가 폭을 조절하고 다음 실행에 복원한다. |
| 색 | accent blue·success green·warning amber·error red다. | 색만으로 상태를 전달하지 않는다. |

테마는 light부터 목업을 맞추고 dark/high contrast에서 식별 가능하게 resource를 분리한다. 한국어 폰트는 OS UI 글꼴 fallback을 사용하며 미확인 폰트를 앱에 묶지 않는다. 디자이너 예시 데이터는 design-time에만 넣고 런타임 홈을 가짜 완료 행으로 채우지 않는다.

### 14.2 View·ViewModel 파일과 공개 상태

아래 각 View에는 같은 이름의 `ViewModel.cs`를 만들고 XAML compiled binding의 `x:DataType`을 지정한다. async command는 중복 실행을 막고 예외를 구조화된 오류로 바꾼다. 장시간 처리는 UI thread 밖에서 수행하며 collection 갱신만 dispatcher로 전달한다.

| View | 주요 ViewModel 상태 | Command |
| --- | --- | --- |
| `HomeView.axaml` | `RecentJobs`, `SelectedRecentJob`, `Details`, `IsEmpty`다. | OpenSubtitles/OpenVideo/OpenAudio/OpenQueue/OpenSelected/OpenSettings다. |
| `SubtitlesView.axaml` | `LinksText`, `Rows`, `SelectedRow`, `SelectedTrack`, `Route`, `SourceLanguage`, `TargetLanguage`, `Provider`, `TranslationModels`, `SelectedTranslationModel`, `SttMode`, `SttModels`, `OutputFormats`, `KeepOriginal`, `Bilingual`, `Retention`, `PreflightSummary`, `BlockingReasons`다. | Analyze/AddToQueueAndStart/ChooseOutput/EditSelected/ReviewSelected다. |
| `VideoDownloadView.axaml` | `LinksText`, `Rows`, `QualityPolicy`, `Container`, `Codec`, `MissingQualityPolicy`, `AllowTranscode`, `OutputDirectory`, `ConflictPolicy`, `SelectionPreview`다. | InspectFormats/EnqueueAndStart/ChooseOutput/Start/Pause/OpenFolder다. |
| `AudioSaveView.axaml` | `LinksText`, `Rows`, `SaveMode`, `OutputFormat`, `Bitrate`, `SampleRate`, `OutputDirectory`, `ConflictPolicy`, `ConversionSummary`다. | InspectAudio/EnqueueAndStart/ChooseOutput/Start/Pause/OpenFolder다. |
| `QueueView.axaml` | `Jobs`, `SelectedJob`, `ExpandedSteps`, `Counts`, `QueueMode`, `RecoverySummary`다. | Start/Pause/Resume/Cancel/Retry/MoveUp/MoveDown/Remove/OpenSelection/ConfirmRecovery다. |
| `SubtitleReviewView.axaml` | `DocumentRevision`, `Cues`, `Filter`, `SelectedCue`, `EditorDraft`, `HasUnexportedChanges`, `ValidationSummary`, `MediaState`, `PlaybackPosition`, `OffsetDraft`다. | SaveDraft/Undo/Redo/Revalidate/RetranslateSelected/ReviewMeaning/ApplyOffset/Export/LoadMedia/CloseReview다. |
| `SettingsWindow.axaml` | `Draft`, `Providers`, `KeyPresence`, `SelectedProvider`, `ModelFetchState`, `SttDraft`, `CostDraft`, `ToolStatuses`, `Dirty`다. | Apply/Cancel/ResetDefaults/SaveKey/DeleteKey/TestKey/RefreshModels/InstallModel/CheckTools/ClearCache다. |
| `HistoryView.axaml` | `Items`, `PurposeFilter`, `StatusFilter`, `SelectedItem`, `Outputs`, `Validation`, `CostSummary`다. | OpenFile/OpenFolder/OpenReview/CloneAsDraft/RetryFailed/ForgetHistory/CleanupOwnedFiles다. |

### 14.3 홈 01-home

상단에 3개 작업 도구를 가로 정렬하고 아이콘·작업명·결과 형식을 각각 실제 컨트롤로 만든다. 선택/hover/focus가 구별되어야 한다. 영상/오디오에는 `AI 사용 없음 · API 키 불필요`를 붙인다. 홈에 공통 링크 입력을 넣지 않는다.

아래 왼쪽은 최근 작업 표, 오른쪽은 선택 상세다. 초기 empty는 “최근 작업이 없다. 위에서 작업을 선택한다”에 해당하는 간결한 안내다. 완료 행을 선택하면 실제 목적·출력·검증·다음 행동이 표시되어 목업의 선택 행과 “선택한 작업 없음” 불일치를 반복하지 않는다. 최근 목록 double click/Enter는 결과 또는 진행 상세로 이동한다. 폴더 열기는 실제 경로가 있을 때만 활성화한다.

### 14.4 자막 만들기 02-subtitles

목업의 한 줄 URL을 실제 MVP의 **멀티라인 입력 + 링크별 분석 표**로 확장한다. 입력 영역은 접기 가능하게 하되 여러 링크 기능을 숨기지 않는다. 분석 표에는 행 번호·제목·길이·자막 있음/없음/조회 실패·실행 경로·차단 사유를 보여준다. 공통 언어/출력 기본값과 선택 행의 트랙/STT override를 구별한다.

왼쪽 설정, 오른쪽 위 preview placeholder, 오른쪽 중간 cue grid, 아래 검사 요약·목적별 단계·실행/폴더/검사 버튼을 둔다. 편집 중심 상세는 Review 페이지로 확장하고 같은 문서 모델을 재사용한다. `검사` 버튼은 다운로드 완료 여부가 아니라 현재 문서 존재·revision을 기준으로 활성화한다.

| 조건 | 표시/활성 규칙 |
| --- | --- |
| 아직 분석하지 않음 | route·track·STT 결과를 발명하지 않고 “자막 확인 필요”다. 시작은 비활성이다. |
| 조회 중 | 해당 행 분석 표시·중복 분석 방지·취소 가능이다. |
| 기존 트랙 있음 | 트랙 선택·목표 언어·번역 설정·출력만 표시한다. STT는 숨기고 필수 검증에서 제외한다. |
| 조회 성공·트랙 없음 | 영상 필요 안내·용량·보관·source language·STT 방식/모델이 필수다. |
| 조회 실패 | 원인·해당 행 재시도다. “자막 없음” 또는 영상 다운로드 자동 전환은 금지다. |
| 서로 다른 경로의 여러 링크 | 각 행의 Existing/New를 보여주고 공통 설정으로 미해결 항목 수를 요약한다. |
| source=target | “번역 생략”을 표시하고 provider/model/key가 없어도 다른 필수 조건만 검사한다. |
| Anthropic+API STT | 원본 기획서 오류 문구와 `로컬로 변경 / 작업 공급사 OpenAI로 변경` 행동을 제공한다. 자동 변경하지 않는다. |
| model 없음/기능 미확인/종료 | 해당 필드 바로 아래 이유와 해결 행동이다. 시작은 비활성이다. |
| 원문 자막만 있음 | preview는 미디어 미선택이며 실제 동기는 미실행이다. play 버튼은 비활성이다. |
| 처리 중 | 현재 작업 snapshot을 읽기 전용으로 보여주고 전역 기본값을 직접 반영하지 않는다. |

시작 클릭은 `PrepareJob` 요약→필요한 데이터 전송/비용 확인→큐 추가/시작이다. 기존 자막 경로의 네 단계와 새 자막 경로의 다섯 주요 단계를 route에 따라 바꾼다. 음성 추출·청크는 펼친 상세에 둔다. 동일 언어 번역 생략도 명시한다. 무효한 행은 이유를 보여주고 사용자가 제외한 유효 행만 실행한다. 일부 행을 조용히 누락시키지 않는다.

### 14.5 영상 다운로드 03-video-download

왼쪽 위 멀티라인 링크·붙여넣기·목록 추가/분석, 왼쪽 아래 링크별 포맷·상태 표, 오른쪽은 영상 옵션, 하단은 현재 단계·큐 요약·시작/일시정지/폴더다. 목업의 `가능한 해상도 이하 최고 품질` 체크박스 하나 대신 `품질 정책`과 `없을 때 정책`을 분리한다. 실제 후보와 변환 여부를 시작 전 링크별 표시한다.

전용 화면에는 번역/STT/목표 언어 필드를 만들지 않는다. 오디오 도구로 이동하는 작은 링크는 둘 수 있으나 오디오 설정을 영상 폼 내부에 합치지 않는다. MP4 선택 때 codec를 숨겨 호환성을 단정하지 않는다. 시작·정지의 CanExecute는 queue coordinator 상태와 연동하고 버튼마다 별도 다운로드 worker를 만들지 않는다.

### 14.6 오디오만 저장 05-audio-save

좌측 링크·작업 목록, 우측 저장 옵션·AI 미사용 안내·진행·실행 버튼의 목업 배치를 따른다. 원본 보존이 기본이면 `형식=원본`, bitrate 비활성, 원본 codec/container 표시다. 변환을 고르면 MP3/M4A/WAV와 해당 품질 옵션을 표시한다. 목업의 MP3 선택과 원본 유지 checkbox가 충돌하지 않도록 배타 상태로 구현한다. 영상 해상도·자막·STT는 없다. 실제 변환 필요·예상 파일 크기·실제 출력만 표시한다.

### 14.7 AI 및 설정 04-ai-settings

modal 또는 owned window로 열고 `번역 AI / 음성 인식 / 비용과 저장` 탭을 기본으로 둔다. 다운로드·자막·개인정보·도구 상태는 추가 탭 또는 왼쪽 navigation으로 접근한다. 화면 높이를 넘는 설정은 scroll하며 Apply/Cancel은 고정한다.

설정은 원본을 복제한 draft에 바인딩한다. Apply는 유효성 검사 뒤 원자적 설정 저장, Cancel은 일반 draft를 폐기한다. **키 저장/삭제·모델 설치·캐시 정리**처럼 즉시 부작용이 있는 버튼은 독립 dialog로 명시 확인 후 실행하고 완료 상태를 표시한다. Cancel이 이미 삭제한 키·설치 모델을 되돌린다고 오해하게 하지 않는다. Reset은 일반 기본값만 초기화하며 키·이력·파일은 삭제하지 않는다.

공급사별 키 presence와 모델 목록을 보이고 공급사 전환 시 새 모델 선택을 요구한다. 목록 로딩/실패/stale/빈 목록/권한 제한을 모두 표시한다. 키가 없다고 다른 탭/다운로드 사용을 막지 않는다. STT 로컬 모델은 설치 크기·해시 확인·설치/미설치·언어·CPU 기본을 보여준다. API STT 목록은 번역 모델과 공유하지 않는다. Apply 하단 문구는 “새 작업의 기본값만 바꾼다. 기존 작업은 유지한다”에 해당하는 의미다.

### 14.8 목업에 없는 큐·검토·이력

목업에 없는 화면도 공통 셸과 동일한 밀도로 만든다. 큐는 표+선택 step 상세+동작 패널이다. 모든 상태는 7절 표대로 표시하고 선택 필요/예산/복구 dialog를 구분한다. 대기 행만 이동 가능하며 선택된 완료 행의 삭제가 결과 파일 삭제로 이어지지 않는다.

검토 화면은 cue grid(시간·원문·번역·issue·수정/검토), preview, 선택 cue editor, 검사 필터, 재검사/선택 재번역/오프셋/내보내기다. cue 선택→seek는 media Loaded 때만 수행하고 반복 선택·seek feedback loop를 막는다. 사용자가 위치를 옮기면 active cue는 시간 index로 찾는다. 처음/중간/끝과 모든 Error cue로 바로 이동할 수 있게 한다. player는 보유 로컬 파일만 연다.

자막-only의 `검사용 음성 받기`는 새 전송/용량 안내를 거친 명시 행동이다. 샘플 범위를 고를 수 있으나 도구가 실제 전체 원본을 받는다면 그 사실·용량을 먼저 안내한다. 효율적 부분 다운로드를 보장하지 못하면 `로컬 미디어 선택`·`검사용 전체 미디어 받기`를 정직한 대안으로 제공한다. 원래 자막 처리 파이프라인에 이 다운로드를 은밀히 추가하지 않는다.

완료 내역은 목적·상태 필터와 파일별 결과·검사 축·재사용 정보다. 이력에서 `다른 언어로 만들기`는 기존 snapshot 수정이 아니라 원본 artifact 참조를 가진 새 draft/Job이다. 재번역 전 동의·비용을 다시 계산한다.

### 14.9 이미지 asset 제작과 상태

06 시트는 스타일 참고이며 화면용으로 통째로 자르지 않는다. 각 핵심 아이콘은 깨끗한 투명 배경 원본을 따로 제작하거나 정리하고 `Assets/Icons/{Subtitles,Video,Audio}/`에 저장한다. 작은 일반 동작은 검증된 license의 벡터/이미지 아이콘을 사용하고 출처를 기록한다. 새 비트맵 생성/편집이 필요하면 그 작업에 맞는 이미지 도구를 사용한다.

`ImageToolButton`은 Image + TextBlock + 실제 Button hit area로 만든다. Normal/Hover/Pressed/Disabled/Focused/Selected를 styles로 정의하고 비트맵 교체가 필요한 상태만 추가 리소스를 둔다. 1x/2x/3x 또는 scalable source·theme 대비를 검사한다. 생성 이미지의 텍스트를 버튼 label로 사용하지 않는다. disabled는 opacity만 낮추지 않고 이유 tooltip/인접 문구를 제공한다. focus는 별도 outline이다.

### 14.10 키보드·접근성·UI 업데이트

- Tab 순서는 목적 탐색→링크→분석→설정→요약→실행→결과다. modal focus trap과 닫힌 후 원래 focus 복원을 구현한다.
- Ctrl/Cmd+N은 현재 목적 새 작업, Ctrl/Cmd+O는 허용된 로컬 미디어 선택, Ctrl/Cmd+,는 설정, F5는 현재 문맥 분석/재검사다. 실행 중 F5가 유료 작업을 새로 만들지 않는다. 단축키는 menu/tooltip에 표시하고 플랫폼 충돌을 확인한다.
- Space/Enter는 실제 버튼·선택 행 문맥에 맞게 동작한다. 멀티라인 입력 Enter를 실행 명령으로 잡지 않는다. Delete는 대기 항목 제거만 처리하며 파일 삭제는 명시 dialog다.
- 모든 이미지 버튼은 `AutomationProperties.Name`, role, tooltip을 가진다. 상태는 text+icon으로 전달하고 screen reader가 변화와 오류를 읽을 수 있는지 대상 OS에서 확인한다.
- 100/150/200% DPI와 OS 글꼴 확대에서 label 잘림·popup 위치·grid 가로 scroll·focus를 검사한다. 긴 한글 제목으로 표시·조작 기능을 확인한다. 대량 cue 가상화·반응 속도·메모리·성능 측정은 사용자 별도 수행 범위이며 이 검증에 포함하지 않는다.
- progress는 초당 4~10회 수준으로 coalesce하되 완료·실패·선택 필요 이벤트는 즉시 전달한다. 측정되지 않은 퍼센트·ETA를 만들지 않는다.

## 15. 단계별 구현 태스크와 완료 기준

각 단계는 **입력 확인 → 도메인/포트 → 어댑터 → 화면 연결 → 실패 검증 → 증거 기록** 순서로 진행한다. 세부 태스크가 끝나면 아래 체크박스를 즉시 갱신한다. 단계 완료 시 문서 선두 P 항목도 갱신한다. 진행 중 새 범위가 생기면 체크박스를 추가하고 해결되지 않은 항목을 완료 처리하지 않는다.

### 15.1 P00 저장소·도구·계약 재확인

의존성은 없다. 이번 문서 작성 당시 사실을 다음 세션의 현재 상태로 다시 확인하는 단계다.

- [x] P00-01 저장소/상위 `AGENTS.md`·사용자 규칙·Git status·현재 HEAD를 읽고 사용자 기존 수정과 구현 파일을 구별한다.
- [x] P00-02 기획서·이 계획·6개 이미지의 존재와 최신 변경을 확인하고 원본 불일치를 기록한다.
- [x] P00-03 `dotnet --info`, `dotnet --list-sdks`, `dotnet --version`으로 SDK 선택을 확인한다. 10.0.403이 없으면 실제 지원되는 .NET 10 SDK를 확인한 뒤 pin한다.
- [x] P00-04 Avalonia·DataGrid·MVVM·SQLite·test·미디어 후보의 정확한 패키지 버전과 license를 확인한다.
- [x] P00-05 yt-dlp·FFmpeg/ffprobe·JS runtime/EJS·whisper.cpp의 설치/부재·버전·RID·출처를 확인한다.
- [x] P00-06 OpenAI·Anthropic의 현재 모델/API schema·STT timestamp·종료일·가격 근거를 공식 자료로 다시 확인한다.
- [x] P00-07 fixture로 사용할 미디어·자막의 소유/이용 근거와 짧은 실제 링크 시험 대상을 정한다. 사용 불가 자료는 생성/수집하지 않는다.
- [x] P00-08 구현 증거를 남길 번호 문서의 다음 번호를 확인하고 새 검증 보고서를 만든다. 이 계획의 체크박스와 연결한다.

산출물은 선택 SDK/패키지/tool 표, 실험 대상 OS 표, 공식 API 확인 표, fixture manifest 초안이다. 아직 설치·실행되지 않은 후보는 “예정”이다. 공식 문서 확인만으로 계정 API 가용성을 통과 처리하지 않는다.

### 15.2 P01 기술 실험과 지원 범위 고정

의존성은 P00이다. `SPIKE-01~06`을 수행한다. 독립 실험 하나가 외부 키/OS 부재로 막혀도 무관한 실험·코어 구현을 계속하되 전체 P01은 미완료로 둔다.

- [x] P01-01 Avalonia 창·DataGrid·한국어·최소 창의 구현·headless 근거를 확인하고 실제 폴더 선택·배율 수용을 U01로 이관한다.
- [x] P01-02 native backend의 play·seek·dispose·파일 잠금 해제 근거를 확인하고 실제 영상·소리·동기 수용을 U02로 이관한다.
- [x] P01-03 whisper.cpp CPU 모델을 hash 확인 후 실행하고 segment time·한글/영어 샘플을 확인한다.
- [x] P01-04 API STT의 계정 가용성과 구간 timestamp를 실제 짧은 입력으로 검증하거나 실행 차단 사유를 기록한다.
- [x] P01-05 Windows key store 저장/재시작/삭제와 Linux/macOS 설계/가능한 실기 검증을 수행한다.
- [x] P01-06 yt-dlp 4경로(metadata·자막·영상·오디오)의 실제 생성 파일과 도구 의존성을 확인한다.
- [x] P01-07 backend·모델·tool/package pin을 선택하고 왜 선택했는지 검증 보고서에 기록한다.
- [x] P01-08 제품 지원 후보 OS/RID·실행 가능·미검증·차단을 분리하고 P15 시험표를 고정한다.

gate는 각 실험의 필수 증거다. media 후보가 안 되면 1개 이상의 대체 backend를 조사/실험한 뒤 선택한다. 무검증 플레이어 wrapper만 만들어 P12를 완료 처리하지 않는다. API STT가 실제 불가하면 기능을 disabled로 정직하게 표시할 수 있으나 MVP STT 전체 충족은 미완료다.

### 15.3 P02 솔루션과 앱 기반

의존성은 P00과 SPIKE-01의 성공이다. 후보 선택이 끝난 부분부터 진행한다.

- [x] P02-01 `CueBridge.slnx`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`를 만들고 4개 src/4개 test 프로젝트를 추가한다.
- [x] P02-02 프로젝트 참조를 4.1절대로 구성하고 `net10.0`, nullable·analyzer·경고 정책을 고정한다.
- [x] P02-03 `Program`, `App`, `CompositionRoot`에서 DI·설정·로그·UI dispatcher·종료 수명주기를 조립한다.
- [x] P02-04 `AppPaths`, single instance guard, 테스트 임시 프로필을 구현한다.
- [x] P02-05 예외 처리 경계와 `AppError` mapping·비밀 없는 기본 로그를 연결한다.
- [x] P02-06 실제 MainWindow를 띄우고 초기 migration 실패·중복 인스턴스 오류 화면을 연결한다.
- [x] P02-07 `.gitignore`에 DB·개인 설정·키·미디어·모델·tool 다운로드·검증 산출물이 들어가지 않도록 필요한 항목만 보완한다.

검증은 로컬 restore/build/run과 프로젝트 의존성 확인이다. 아직 동작하지 않는 목적 버튼은 개발 중 상태를 명확히 표시하고 fake 완료를 넣지 않는다.

### 15.4 P03 도메인·실행 계획·정책

의존성은 P02다. 주요 파일은 `Domain/Jobs/*`, `Subtitles/*`, `Models/*`, `Costs/*`, `Application/Planning/*`다.

- [x] P03-01 5절의 ID·시간·옵션 discriminator·snapshot schema와 조합 검사를 구현한다.
- [x] P03-02 7절 상태 전이·정지 사유·허용 command를 순수 도메인 코드로 구현한다.
- [x] P03-03 목적별 execution plan 4개와 skip 사유·artifact dependency를 만든다.
- [x] P03-04 불변식 INV-01~18을 해당 guard/validation 책임에 할당한다.
- [x] P03-05 품질 후보 선택·컨테이너/codec 정책·파일 충돌·비용 계산을 구현한다.
- [x] P03-06 `JobCoordinator`의 최소 단일 worker 골격·CancellationToken·progress contract를 만든다. P07부터 모든 실제 작업이 이것을 사용한다.
- [x] P03-07 snapshot 독립성·공급사 충돌·동일 언어·타임스탬프 미지원·금지 plan 노드의 의미 있는 테스트를 작성한다.

gate는 Domain/Application 테스트로 잘못된 조합을 UI 없이도 차단하는 것이다. UI validation에만 의존하면 완료가 아니다.

### 15.5 P04 SQLite·artifact·checkpoint

의존성은 P03이다. 주요 파일은 `Persistence/*`, `Files/*`, `Application/Queue/{Checkpoint,Recovery}Service.cs`다.

- [x] P04-01 schema v1 migration·DB 백업·schema 불일치·FK·transaction을 구현한다.
- [x] P04-02 job/attempt/step enqueue·claim·CAS·reorder·query를 구현한다.
- [x] P04-03 artifact `.partial`→검사→rename→DB commit과 checkpoint hash 확인을 구현한다.
- [x] P04-04 request ledger·예산 예약·Unknown 상태 schema를 구현한다. 실제 HTTP 연결은 P09다.
- [x] P04-05 설정 draft의 원자적 저장·기본값 읽기·개인 데이터 위치를 구현한다.
- [x] P04-06 시작 복구에서 실행 상태를 Interrupted로 만들고 자동 실행을 막는다.
- [x] P04-07 rename 전후·DB commit 전후·hash 변조·파일 없음·두 인스턴스 경쟁을 임시 디렉터리/DB로 검증한다.

gate는 재시작으로 snapshot·큐 순서·중단 상태가 유지되고 성공 checkpoint만 재사용되는 것이다. 미완료 파일이 정상 이력에 나타나지 않아야 한다.

### 15.6 P05 프로세스·도구·분석

의존성은 P04와 SPIKE-06의 검증된 tool 계약이다.

- [x] P05-01 `ProcessRunner`의 ArgumentList·동시 drain·출력 제한·timeout·취소·owned tree 종료를 구현한다.
- [x] P05-02 tool manifest·절대 경로 선택·hash/버전 진단·관련 기능 차단을 구현한다.
- [x] P05-03 URL allowlist·정규화·중복·미지원 콘텐츠 결과를 구현한다.
- [x] P05-04 yt-dlp metadata JSON을 domain DTO로 바꾸고 수동/자동/자동번역 트랙을 분리한다.
- [x] P05-05 자막 조회 Empty와 Failed·도구 없음·접근 제한을 다른 결과로 처리한다.
- [x] P05-06 `AnalyzeLinksHandler`의 순차 행 처리·부분 오류·취소·stale result 거부를 구현한다.
- [x] P05-07 malicious URL/파일명·한글/공백·stdout 폭주·stderr 포화·orphan child 사례를 검증한다.

gate는 키 없이 분석·도구 진단이 가능하고 비정상 입력이 임의 명령/경로 쓰기로 이어지지 않는 것이다. 실제 YouTube 연동 성공은 별도 smoke 증거로 남긴다.

### 15.7 P06 셸·홈·공통 컨트롤

의존성은 P02~P05다. 주요 파일은 `MainWindow`, `HomeView`, `ShellViewModel`, Navigation/Dialog, styles/controls/assets다.

- [x] P06-01 title/menu/toolbar/statusbar·목적 탐색·공통 관리 탐색을 구현한다.
- [x] P06-02 3개 목적 draft 보존·선택 작업 상세·초기 empty·최근 작업 query를 연결한다.
- [x] P06-03 이미지+실제 텍스트 버튼·상태 styles·focus·tooltip·접근성 이름을 구현한다.
- [x] P06-04 핵심 아이콘을 개별 제작/정리하고 DPI·투명 가장자리·license를 확인한다.
- [x] P06-05 폴더 선택/열기·UI 오류 안내·dialog focus 복원·단축키를 연결한다.
- [x] P06-06 목업 01과 실제 홈의 화면 비교·물리 100/150/200% 배율 수용을 U01로 이관한다.

gate는 웹형 페이지가 아닌 조밀한 PC 도구 셸에서 목적 이동·입력 보존·키보드 접근이 실제 동작하는 것이다. 이미지 목업을 Window 배경으로 붙인 것은 구현이 아니다.

### 15.8 P07 영상·오디오의 실제 세로 구현

의존성은 P03~P06다. 큐 골격을 사용해 다운로드부터 파일 검증/이력까지 두 경로를 완성한다.

- [x] P07-01 `VideoDownloadView/ViewModel`, `AudioSaveView/ViewModel`에 서로 다른 옵션 타입을 연결한다.
- [x] P07-02 실제 가용 포맷·링크별 resolved selection·부재 품질 정책을 표시한다.
- [x] P07-03 영상 스트림+음성 선택·다운로드·merge/remux·허가된 transcode를 구현한다.
- [x] P07-04 오디오-only 다운로드·원본 보존/변환 배타·MP3/M4A/WAV 옵션을 구현한다.
- [x] P07-05 ffprobe 출력 검사·안전 파일명·충돌·staging commit·완료 이력을 연결한다.
- [x] P07-06 3링크 순차 처리·개별 실패 후 계속·pause 안전 지점·cancel의 최소 실제 흐름을 연결한다.
- [x] P07-07 키 없는 실행·AI port 호출 0회·영상/오디오 스트림 종류·임의 transcode 없음·실패 파일 보존을 검사한다.
- [x] P07-08 영상·오디오 폼의 실제 옵션 분리·상태·시작/정지·출력 수용을 U03으로 이관한다.

gate는 fake progress가 아닌 실제 로컬 파일 두 종류의 생성이다. 이 단계 완료만으로 앱 MVP 완료라고 쓰지 않는다.

### 15.9 P08 기존 자막의 비AI 파이프라인

의존성은 P05~P07이다. 주요 파일은 subtitle parser/writer/validator와 ExistingSubtitlePipeline·SubtitlesView다.

- [x] P08-01 SRT/VTT strict parser·cue ID·원본 artifact·unsupported tag 정책을 구현한다.
- [x] P08-02 보수적 누적 정규화·변경 기록·되돌리기·언어별 readability profile을 구현한다.
- [x] P08-03 구문·시간·내용·가독성·출력 재파싱 규칙과 독립 validation 축을 구현한다.
- [x] P08-04 선택한 수동/자동 트랙의 실제 파일 다운로드·손상/빈 자막 오류를 구현한다.
- [x] P08-05 source=target의 무키·무LLM 검사/저장 경로를 실제 연결한다.
- [x] P08-06 원문 보관·SRT/VTT/둘 다·이중 언어 export와 부분 출력 실패를 구현한다.
- [x] P08-07 자막 있음/없음/조회 실패 UI·미디어 없는 preview·검사 미실행 문구를 연결한다.
- [x] P08-08 원본 ID/시간 보존·영상/음성 다운로드 0회·깨진 encoding/cue/time fixture를 검증한다.

gate는 기존 자막을 받아 유효한 원문 SRT/VTT를 만들고 경로상 영상 다운로드가 없음을 증명하는 것이다. 다른 언어 번역 완성은 P09까지다.

### 15.10 P09 공급사·모델·번역·동의·비용

의존성은 P04·P08과 확정된 공식 HTTP 계약이다. key store는 SPIKE-05 결과를 따른다.

- [x] P09-01 OS별 secret store interface·Windows 구현·가용성·세션 모드·키 저장/삭제 UI를 연결한다.
- [x] P09-02 OpenAI/Anthropic models pagination·catalog merge·stale·권한 상태·공급사 전환 selection reset을 구현한다.
- [x] P09-03 provider별 translation request/response·schema·usage/error mapping을 구현한다.
- [x] P09-04 token/context/output 여유 기반 청크·ID 검증·schema 교정 제한·실패 청크 재시도를 구현한다.
- [x] P09-05 번역 캐시·문맥 hash·기본 용어집 표/검증/snapshot·prompt/glossary version·편집 무효화를 구현한다.
- [x] P09-06 실행 전 전송 요약·ConsentSnapshot·PriceSnapshot·budget 예약·ledger Unknown 복구를 연결한다.
- [x] P09-07 기존 자막 다른 언어 번역·동일 언어 0회·선택 의미 검토 꺼짐 기본값을 연결한다.
- [x] P09-08 모델 불가/권한/429/5xx/응답 유실·상한 초과/가격 미확인·공급사 혼합 차단을 검증한다.
- [x] P09-09 키·예산·전송 허가가 필요한 OpenAI/Anthropic 실제 유료 smoke를 U04로 이관한다. fake 계약 통과와 실제 계정 통과는 구별한다.

gate는 실제 provider 경로의 cue ID/시간 보존과 다음 요청 상한 차단이다. 키가 없으면 fake 계약 검증까지 진행하되 실제 공급사 수용 gate를 미검증으로 남긴다.

### 15.11 P10 영상 기반 로컬·API STT

의존성은 P07~P09, SPIKE-03/04다. API 결과가 차단되어도 로컬 경로와 공통 segment 처리를 구현할 수 있다.

- [x] P10-01 local model manifest·설치 UI·partial/hash/rename·CPU 옵션·모델 제거 보호를 구현한다.
- [x] P10-02 NewSubtitlePipeline에 영상 다운로드·probe를 선행 필수 단계로 연결한다.
- [x] P10-03 음성 추출·실제 byte 기반 chunk·offset·겹침 프로필을 구현한다.
- [x] P10-04 whisper.cpp adapter·timestamp JSON/SRT parser·CPU 실행·취소·checkpoint를 연결한다.
- [x] P10-05 OpenAI API STT의 모델 capability·음성 동의·budget·ledger·usage·결과 artifact를 연결한다.
- [x] P10-06 청크 상대 시간 복원·중복 발화 후보·시간순·범위 검사와 source cue 생성을 구현한다.
- [x] P10-07 source language 확인 후 동일 언어 생략 또는 동일 공급사 번역으로 연결한다.
- [x] P10-08 무음·잘못된 시간·oversize·단일 실패 청크·중단 재사용·Anthropic 충돌을 검증한다.
- [x] P10-09 다운로드된 영상의 preview·보관 정책·오프라인 local-file STT 실행을 실제 확인한다.

gate는 영상 artifact와 원문 시간 cue·목표 자막의 연결이다. API STT 미확인 모델은 실행을 막는 상태로 남기며 텍스트-only를 자막 성공으로 처리하지 않는다.

### 15.12 P11 큐·재개·오류 UI 완성

의존성은 P07~P10이다. P03/P04부터 사용하던 coordinator를 새로 우회 구현하지 않고 확장한다.

- [x] P11-01 모든 목적의 step을 공통 상태 머신·DB·progress에 연결한다.
- [x] P11-02 queue mode와 job state·일시정지/멈추는 중/취소 중·안전 지점 처리를 완성한다.
- [x] P11-03 대기 reorder/remove·동시 claim race·명시 옵션 revision·재시도 Attempt를 연결한다.
- [x] P11-04 Retry-After·최대 3회·jitter·지금 재시도·취소·중첩 retry 방지를 구현한다.
- [x] P11-05 선택 필요·예산·불명 과금·보류 후 다음 진행 dialog를 연결한다.
- [x] P11-06 강제 종료 복구·유효 checkpoint만 재사용·자동 과금 재개 금지를 연결한다.
- [x] P11-07 큐 표·상태별 CanExecute·목적별 단계·성공/경고/실패/취소 수를 완성한다.
- [x] P11-08 기존 순차 3작업·취소·복구 자동 검증 근거를 확인하고 강제 종료·디스크 부족의 추가 시험을 A01로 이관한다.

gate는 성공 청크 재호출 없이 미완료 단계만 사용자 확인 후 재개하는 것이다. 큐 상태 text만 바꾸고 실제 process가 계속 실행되면 실패다.

### 15.13 P12 자막 검토·재생·교정

의존성은 P08~P11, SPIKE-02다.

- [x] P12-01 cue grid·issue filter·원문/번역 editor·사용자 편집·undo/redo·revision lock을 구현한다.
- [x] P12-02 내장 media preview·seek·시간 cue highlight·이전/다음·처음/중간/끝 샘플을 연결한다.
- [x] P12-03 자막-only 미실행 표시·로컬 미디어 선택·명시 검사용 다운로드·외부 player fallback을 연결한다.
- [x] P12-04 전체 offset 사전 검토·적용·시간 재검사·잘못된 시간 차단을 구현한다.
- [x] P12-05 선택 cue 재번역·추가 동의/비용·UserEdited 보호·제안 적용을 구현한다.
- [x] P12-06 draft 자동 저장·export stale·재내보내기·실제 검증 범위 표시를 연결한다.
- [x] P12-07 ReviewClosed·player unload·media lease·삭제 후보 처리를 연결한다.
- [x] P12-08 자막 파일 왕복의 내용·ID·시간 보존 기능 근거를 확인했다. 일반 재생·fallback·draft 복원의 사용자 기능 확인은 U02·U03에 통합했다. 대량 UI·성능 시험은 사용자 별도 수행 범위로 제외했다.

gate는 재생·수정·재검사·출력까지 실제로 이어지는 것이다. 사람의 청취/의미 검증은 자동 테스트와 별도 기록한다.

### 15.14 P13 설정·이력·정리·진단

의존성은 P09~P12다.

- [x] P13-01 설정 모든 그룹·Apply/Cancel/Reset·즉시 부작용 분리·새 작업 기본값 문구를 완성한다.
- [x] P13-02 이력 목적별 필터·Attempt·출력 파일 존재·검증 축·비용 상태를 표시한다.
- [x] P13-03 다른 언어/같은 설정 새 링크를 새 draft/Job으로 복제한다.
- [x] P13-04 이력 삭제/파일 삭제/캐시 삭제/임시 미디어 정리를 분리하고 active lease를 보호한다.
- [x] P13-05 진단 미리보기·허용 필드·경로 토큰·비밀 canary 검사를 구현한다.
- [x] P13-06 tool/model 버전·지원 기능 영향·설치 필요 상태와 업데이트 수동 선택을 표시한다.
- [x] P13-07 설정 변경 후 기존 큐 고정·키 삭제 영향·파일 Missing·잠긴 저장소·검토 미디어 보존을 검증한다.

gate는 DB·config·log·diagnostic에 키/원문 전체가 없고 기능별 실제 결과를 정확히 표시하는 것이다.

### 15.15 P14 결정적 자동 검증과 UI 검토

의존성은 P03~P13이다. 테스트는 앞 단계에서 계속 작성하며 이 단계에서 핵심 수용 시나리오를 종합한다.

- [x] P14-01 17절의 fixture와 ID별 기대 결과를 완성하고 실패 재현용 mock을 고정한다.
- [x] P14-02 Domain/Application/Infrastructure/Desktop 테스트를 실제 실행한다.
- [x] P14-03 fake HTTP·fake process·실제 FFmpeg/로컬 sample의 검증 범위를 나눠 기록한다.
- [x] P14-04 예산 예약·Unknown·crash 지점·출력 transaction·path traversal·취소 child를 실패 주입으로 확인한다.
- [x] P14-05 실제 Windows UI 주요 동선·Tab·focus·배율·긴 제목·목업 비교 수용을 U01·U03으로 이관한다.
- [x] P14-06 검증 결과에 기대/실제·실행 명령·버전·증거 파일·미검증을 남긴다. CI는 실행하지 않는다.

gate는 핵심 불변식 실패가 없고 17절 AC-01~20의 자동화 가능 범위가 통과하는 것이다. 키·실기·사람 판단이 필요한 항목은 P15로 남긴다.

### 15.16 P15 실제 서비스·대상 OS 수용 시험

의존성은 P14다. 인터넷·키·OS 사용 가능 범위에 맞춰 실행한다.

- [x] P15-01 허가 영상의 자막·전체 영상/오디오·30초 전사 근거를 확인하고 진짜 무자막 원본의 자동 경로 시험을 A03으로 이관한다.
- [x] P15-02 실제 공급사 번역·timestamp API STT·선택 모델 고정의 계정 수용을 U04로 이관한다.
- [x] P15-03 실제 음성의 처음/중간/끝·Error 구간 청취와 번역 의미의 사람 확인을 U02·U06으로 이관한다.
- [x] P15-04 후보 Windows/macOS/Linux의 지정 RID 실기 수용을 U05로 이관한다. Windows 기계적 시험과 다른 OS 미검증을 구별한다.
- [x] P15-05 키보드·고DPI·screen reader·OS 저장소 부재·file open의 환경별 수용을 U01·U05로 이관한다.
- [x] P15-06 실행 불가/미검증 플랫폼과 API를 별도 표에 남기고 지원 보장 목록을 갱신한다.

gate는 실제 실행 증거다. Mac이 없으면 macOS gate는 미검증이다. cross-publish 성공은 macOS 실제 실행 통과가 아니다. 짧은 시험은 짧은 시험으로 기록하고 장시간/대용량/모든 코덱을 검증했다고 확대하지 않는다.

### 15.17 P16 로컬 패키지와 사용자 인계

의존성은 P14·P15의 실행 가능한 범위와 외부 도구 license 결정이다.

- [x] P16-01 RID별 local publish·native lib·tool/model 별도 설치/동봉 정책을 확정한다.
- [x] P16-02 `Package-Local.ps1`/`package-local.sh`에 경로 검증·pin/version·checksum·license 포함·개인 파일 제외를 구현한다.
- [x] P16-03 개발 경로 밖 패키지 시작 근거를 확인하고 설치된 도구·native 재생·핵심 4경로의 패키지 실제 사용 수용을 U03으로 이관한다.
- [x] P16-04 번호를 발급한 사용자 매뉴얼에 설치·첫 키/모델 설정·세 목적·검토·복구·파일 위치·비용·삭제 절차를 적는다.
- [x] P16-05 앱 MIT와 native 도구·모델·아이콘·재생 backend의 고지·배포 조건을 포함한다.
- [x] P16-06 최종 수용표에 구현/로컬 검증/실제 API/각 OS/사용자 확인/배포의 상태를 구별한다.
- [x] P16-07 요청된 경우에만 commit/push를 수행하고 포함 범위·로컬/원격 SHA·tree 상태를 확인한다.

gate는 **검증한 RID의 로컬 패키지**와 매뉴얼이다. 코드 서명·notarization·스토어·자동 업데이트·원격 배포는 별도 요청/검증 항목이다. 이번 계획 문서만 작성한 세션에서 수행할 작업이 아니다.

## 16. 의존성·세션 분할·변경 영향

### 16.1 실행 순서

```text
P00 → P01의 독립 기술 실험
  └→ SPIKE-01 → P02 → P03 → P04 → P05 → P06 → P07 → P08 → P09 → P10
                          │             │        │       │       │
                          └ 큐/복구 기반 └ UI 셸  └ 파서  └ 비용  └ STT
P07~P10의 통합 결과 → P11 → P12 → P13 → P14 → P15 → P16
SPIKE-02는 P12, SPIKE-03/04는 P10, SPIKE-05는 P09, SPIKE-06은 P05/P07의 gate다.
```

P01 전체가 외부 환경 부재로 미완료여도 통과한 개별 실험에 의존하는 다음 작업은 수행할 수 있다. 예를 들어 macOS 실기가 없다고 Windows Domain/DB/다운로드 구현을 멈추지 않는다. 다만 “지원 플랫폼 전체 검증 완료”는 보류한다. API key 부재는 fake 계약·로컬 STT·다운로드·UI 개발을 막지 않으며 실제 API gate만 미검증이다.

다음 세션의 범위가 “전체 구현”이면 가능한 P00~P16을 계속 진행한다. 외부 키·실기·권한 때문에 수행할 수 없는 항목은 남은 이유를 기록하고 독립 작업을 진행한다. 단계 범위가 지정되면 그 범위 밖의 배포·재설계를 확대하지 않는다.

### 16.2 권장 중간 인계 단위

| 인계 단위 | 범위 | 실제로 보여야 할 결과 |
| --- | --- | --- |
| A | P00~P06 | 실행 가능한 셸·실제 metadata·영속 큐·도구 진단·기술 실험 결과다. |
| B | P07~P09 | 실제 영상/오디오 파일과 기존 자막의 원문/번역·검사·출력이다. |
| C | P10~P11 | 영상 기반 로컬/API STT와 중단/재시도/예산/복구가 연결된 네 경로다. |
| D | P12~P14 | 편집·미디어·설정·이력·진단·결정적 검증이다. |
| E | P15~P16 | 실제 API·각 OS의 수용 증거와 검증된 로컬 배포 패키지다. |

이 표는 세션을 반드시 다섯 번 끊으라는 뜻이 아니다. 각 세션 종료 시 완성된 실제 동작과 미완료 gate를 구별하기 위한 경계다. 코드량·예상 일수를 실험 없이 확정하지 않는다.

### 16.3 요구 변경의 영향과 무효화

| 변경 | 다시 할 단계 | 재사용 가능한 것 |
| --- | --- | --- |
| 목표 언어·번역 model 변경 | 동의/비용·번역·검사·export다. | 원본 자막·영상·음성·STT다. |
| 원문 cue 수정 | 해당 문맥 청크 번역·검사·export다. | 다른 독립 청크·원본 artifact다. |
| 전체 시간 오프셋 | 시간/가독성·export·sample sync다. | 원문 텍스트·번역 결과다. |
| 출력 폴더·SRT/VTT 변경 | 충돌 검사·export·결과 이력이다. | 유효 문서·번역·STT다. |
| STT model·전처리 변경 | STT 이후다. | 유효한 원본 영상·조건이 같은 음성 추출이다. |
| 영상 품질·format ID 변경 | download/probe 이후다. | 본문 자막 번역처럼 해당 미디어에 의존하지 않는 별도 산출물이다. |
| 가독성 프로필 | readability report·필요 export 경고다. | 본문·타임코드다. |
| 키 교체 | 현재 공급사 권한·모델 availability 재확인이다. | 동일 snapshot의 유효 결과다. |
| 도구 버전 변경 | version signature에 의존하는 미완료 단계다. | hash·파싱을 확인한 기존 확정 산출물이다. |

원격 provider 변경은 현재 작업을 몰래 바꾸는 설정 변경이 아니다. 명시 revision 또는 새 Job으로 만들고 과거 provider 요청·비용을 보존한다. 변경된 작업 한 revision 안에서 다른 공급사로 이어 실행하지 않는다. 이미 원격 호출한 작업의 provider 변경은 **새 Job/Attempt 계보를 가진 새 작업**으로만 처리하고 기존 작업은 종료/보류한다.

## 17. 검증 계획·fixture·수용 기준 추적

### 17.1 시험 층과 증거의 의미

| 층 | 범위 | 증명하지 않는 것 |
| --- | --- | --- |
| Domain 단위 | 상태 전이·옵션·시간·예산·품질 선택이다. | 실제 네트워크/도구 동작이다. |
| Application fake 통합 | 네 경로의 호출 순서·0회 보장·중단·재개·cache·동의다. | 실제 계정 API/YouTube 가용성이다. |
| Infrastructure 계약 | 고정 metadata/HTTP/CLI 결과와 DB/파일/프로세스의 오류 동작이다. | 모든 미래 API/도구 버전이다. |
| 실제 로컬 도구 | FFmpeg·probe·whisper.cpp·파일 잠금·출력을 확인한다. | 원격 서비스·모든 PC 성능이다. |
| Headless UI | command·CanExecute·selection reset·오류·draft·revision이다. | 픽셀/DPI·소리·screen reader다. |
| 실제 UI | 실제 창·배치·키보드·배율·focus·재생이다. | 모든 OS·모든 코덱·전구간 번역 정확도다. |
| 외부 smoke | 허가된 짧은 링크/음성·실제 provider/model이다. | 장시간 안정성·모든 콘텐츠 접근이다. |
| 사람 수용 | 지정 샘플의 동기·의미·주요 과업 이해다. | 자동 통과와 동일한 범위의 기계적 보장이다. |

### 17.2 fixture 목록과 기대 결과

fixture마다 `tests/Fixtures/manifest.json`에 파일·출처/직접 생성 여부·license/권한·SHA-256·길이·기대 케이스를 기록한다. 아래 이름은 예정 fixture명이며 실제 저작물을 무단으로 저장하지 않는다.

| fixture ID/예정 파일 | 내용 | 기대 결과 |
| --- | --- | --- |
| FX-S01 `subtitles/valid-en.srt` | 3 cue·멀티라인·정상 시간이다. | source ID·시간 보존·roundtrip 성공이다. |
| FX-S02 `subtitles/valid-ko.vtt` | 한국어·identifier·NOTE·cue setting이다. | 정의한 지원 범위 파싱·제거 항목 경고다. |
| FX-S03 `subtitles/bad-utf8.srt` | 잘못된 byte다. | SUB-ENC-001 Error다. |
| FX-S04 `subtitles/bad-times.srt` | 역전·동일 start/end·음수 내부 cue다. | SUB-TIME-001 Error다. 포맷에서 표현 불가인 음수는 내부 DTO fixture로 검사한다. |
| FX-S05 `subtitles/overlap-gap.srt` | 동시 발화·긴 무음이다. | overlap warning·gap 정책·자동 삭제 없음이다. |
| FX-S06 `subtitles/rolling.vtt` | 명확한 누적+실제 반복 발화다. | 누적만 보수 정규화·실제 반복 보존·undo다. |
| FX-S07 `subtitles/unicode.json` | emoji·조합 한글·CJK·공백이다. | grapheme 기반 읽기 속도다. |
| FX-S08 `subtitles/long-10000.json` | 생성한 10,000 cue의 파일 왕복 기능 fixture다. | cue 수·ID·시간·내용과 export의 기능 정합성만 확인한다. UI 가상화 성능·처리 속도·메모리의 수용 기준은 두지 않는다. |
| FX-M01 `media/metadata-manual.json` | 원문 수동/자동/플랫폼 번역이 혼재한다. | 같은 언어 수동 우선·자동번역 기본 제외다. |
| FX-M02 `media/metadata-no-subs.json` | 조회 성공·자막 집합 비어 있음이다. | 무자막 route다. |
| FX-M03 `media/metadata-formats.json` | 서로 다른 높이·codec·video-only/audio-only다. | 실제 후보·merge·대체 품질 정책이다. |
| FX-M04 `media/metadata-error.json` | 접근 제한/조회 오류다. | 무자막으로 분기하지 않는다. |
| FX-A01 `ai/translation-valid.json` | 요청 ID와 동일한 번역이다. | 성공 청크 저장·시간은 원본에서 복원한다. |
| FX-A02 `ai/translation-missing.json` | ID 누락/추가/중복 variant다. | 성공 commit 없음·해당 청크만 재시도다. |
| FX-A03 `ai/refusal-truncated.json` | refusal·잘림·잘못된 JSON이다. | 명시 오류·제한 교정·비용 기록이다. |
| FX-A04 `ai/models-paged.json` | page·unknown capability·종료 모델이다. | 전체 목록·미확인/차단·선택 초기화다. |
| FX-A05 `ai/stt-segments.json` | 상대 시간·겹침 청크·범위 초과 variant다. | 절대 offset 복원·중복 보수 처리·잘못된 시간 차단이다. |
| FX-L01 `local/voice-30s.wav` | 직접 녹음/허가된 짧은 발화다. | 로컬 STT·처음/중간/끝 sample이다. |
| FX-L02 `local/video-30s.mp4` | 직접 생성/허가된 영상+음성이다. | 무자막 선행 영상·추출·seek·출력이다. |
| FX-L03 `local/silence.wav` | 무음이다. | 빈 전사/환각 가능성 경고·가짜 자막 완료 없음이다. |
| FX-X01 `security/inputs.json` | 옵션형 문자열·따옴표·`;`·`$()`·backtick·경로 순회·유사 host다. | 명령 실행·root 탈출·옵션 주입 없음이다. |
| FX-X02 `security/secret-canaries.json` | 테스트용 가짜 키·본문·경로·signed URL다. | DB/config/log/diagnostic 미포함이다. 실제 키는 사용하지 않는다. |

### 17.3 원본 기획서 14.2의 20개 수용 기준 추적

아래 AC 번호는 기획서의 번호와 1:1 대응한다. 자동화 검증과 실제 수용을 모두 기록한다.

| AC | 구현 책임 | 자동 검증/실행 시나리오 | 실제 수용 증거 |
| --- | --- | --- | --- |
| AC-01 기존 자막 번역 | ExistingSubtitlePipeline·Translation·writer다. | FX-S01+FX-A01, video/audio download spy 0회·ID/time 동일이다. | 실제 기존 자막 링크의 번역 SRT와 호출/파일 요약이다. |
| AC-02 번역 생략 | PlanBuilder·TranslationNotRequired다. | 같은 언어·semantic off·key 없음·LLM spy 0회다. | 무키 원문 출력이다. |
| AC-03 독립 다운로드 | Video/Audio view·pipeline이다. | 목적별 DTO·AI port 0회·key 없음이다. | 서로 다른 실제 폼과 media/audio 파일이다. |
| AC-04 무자막 | NewSubtitlePipeline·STT다. | DownloadVideo→Probe→Extract→STT 순서·audio-only 금지다. | 실제 영상 artifact·시간 cue·목표 자막이다. |
| AC-05 공급사 고정 | snapshot·RemoteCallGate다. | provider mismatch 전송 전 오류·다른 provider spy 0회다. | 선택 model/provider와 실제 request 요약이다. |
| AC-06 상충 옵션 | Domain validation·STT UI다. | Anthropic+ApiStt enqueue/execute 차단이다. | 두 해결 행동·변경 전 시작 불가다. |
| AC-07 큐 순차 | Coordinator·instance guard다. | 3개 gate-controlled fake 작업의 max concurrency=1·입력 순서다. | 실제 3링크 현재 작업/대기 표다. |
| AC-08 품질 부재 | MediaSelectionResolver다. | FX-M03·대체 정책별 결과·no upscale/transcode다. | 원하지 않은 변환 없이 실제 선택 품질이다. |
| AC-09 자막 검증 | parser·validator다. | FX-S03~07·FX-A02·오류 등급·NotRun이다. | 화면에서 issue 위치/사유·정상 배지 금지다. |
| AC-10 복구 | Checkpoint/Recovery·request ledger다. | 성공 청크 commit 뒤 crash·그 청크 재호출 0회·미완료만 재개다. | 강제 종료/재시작 복구 요약이다. |
| AC-11 비용 제어 | Budget·RemoteCallGate다. | 상한 경계/바로 아래/바로 위·다음 요청 spy 0회·Unknown 예약 유지다. | 실행 전 한도·정지 화면·요청 내역이다. |
| AC-12 입력 안전 | URL parser·runner·ArtifactStore다. | FX-X01·가짜 명령 marker 미생성·root 외 쓰기 0회다. | 한글/공백 실제 폴더 처리·프로세스 인자 확인이다. |
| AC-13 개인정보 | schema·logging·diagnostics다. | FX-X02를 주입 후 DB/config/log/export 검사다. | 진단 미리보기와 저장소 키 보관 방식이다. |
| AC-14 동기 표기 | ValidationReport·Review VM다. | subtitle-only ListeningSync=NotRun 불변이다. | placeholder·실행 축별 요약이다. |
| AC-15 플랫폼 | package·OS adapters다. | RID별 build·가능한 OS tests다. | 각 대상 OS 설치·키·media·STT·export 실기다. |
| AC-16 공급사 종속 | Settings/Subtitles VM·catalog다. | provider 전환→selection null·늦은 이전 응답 무시다. | 실제 목록 전환과 새 선택이다. |
| AC-17 전사 모델 분리 | capability·Stt model list다. | 텍스트-only/timestamp 미확인 실행 차단·번역 목록 재사용 없음이다. | disabled 사유·로컬/API 별도 선택이다. |
| AC-18 설정 고정 | snapshot·SettingsService다. | enqueue 뒤 default 변경·저장/재시작 후 원래 값 유지다. | 큐 상세와 새 draft의 차이다. |
| AC-19 모델 사용 불가 | provider error mapping·selection state다. | 403/404/retired 응답·다른 model/provider 요청 0회다. | 사용 불가·새 선택·기존 비용 보존이다. |
| AC-20 로컬/번역 비용 | LocalSTT·Consent·PlanBuilder다. | 로컬 원문 0 remote·다른 언어 text 전송만·provider 고정이다. | 네트워크 차단 로컬 파일 STT와 번역 전송 요약이다. |

### 17.4 반드시 실패를 주입할 사례

| ID | 재현 지점 | 기대 상태/보존 |
| --- | --- | --- |
| FAIL-01 | metadata 429/timeout | 조회 실패 또는 재시도다. 자막 없음은 아니다. |
| FAIL-02 | metadata에는 트랙, 다운로드 404/빈 HTML | DownloadTrack 실패·명시 다른 트랙/STT 선택이다. 영상 자동 다운로드는 없다. |
| FAIL-03 | 요청 전 예약 후 앱 종료 | Prepared/Sent 구분에 따라 미전송 또는 Unknown이다. 무조건 비용 해제하지 않는다. |
| FAIL-04 | 원격 성공 가능성 뒤 response read timeout | Unknown·큐 정지·재전송 선택이다. |
| FAIL-05 | 번역 2/3청크 완료 뒤 강제 종료 | 성공 2청크 hash 확인·재사용·3청크만 미완료다. |
| FAIL-06 | artifact rename 후 DB commit 전 종료 | 고아 artifact 검증·연결 복구 또는 격리다. |
| FAIL-07 | output rename 후 DB commit 전 종료 | expected hash로 기존 확정 결과를 인식한다. 다시 덮어쓰지 않는다. |
| FAIL-08 | export 중 디스크 부족 | staging 실패·기존 완성 파일 유지·완료 배지 없음이다. |
| FAIL-09 | ffmpeg stdout/stderr 대량 출력 | deadlock 없음·출력 상한·process 취소 가능이다. |
| FAIL-10 | 취소 중 child process 지연 | Cancelling 유지·종료 확인 후 Cancelled다. 다음 작업과 자원이 겹치지 않는다. |
| FAIL-11 | 모델 목록 refresh 중 provider 전환 | 늦은 이전 목록 폐기·새 selection 미설정이다. |
| FAIL-12 | 캐시의 본문/hash/ID 손상 | cache miss/격리·필요 청크 재실행이다. |
| FAIL-13 | 검토 중 cache/임시 파일 정리 | lease 파일 유지·검토 종료 후 명시 정리다. |
| FAIL-14 | OS key store 잠김/없음 | 명시 저장 오류·세션 옵션·평문 fallback 없음이다. |
| FAIL-15 | selected format의 metadata 만료 | 실제 가용 재조회·정책/선택 요청·암묵 품질 변경 없음이다. |
| FAIL-16 | 외부에서 final file 이동/삭제 | 이력 Missing·실제 경로 재선택·잘못된 열기 성공 없음이다. |
| FAIL-17 | 실행 중 두 번째 앱 시작 | 두 번째 worker 없음·단일 DB 처리다. |
| FAIL-18 | 시간이 없는 STT 응답 | 필수 timestamp 오류·LLM 시간 발명 없음이다. |
| FAIL-19 | offset 적용 후 음수·duration 초과 | 오류/교정 필요·재검사·정상 export 차단이다. |
| FAIL-20 | 셋 중 하나 실패, 하나 성공, 하나 취소 | 작업별 상태·합계 분리·성공 파일 보존이다. |

### 17.5 실제 UI·플랫폼 시험표

최종 보고서에는 아래 각 칸을 `미실행 / 통과 / 실패 / 환경 차단`으로 채운다. 이 문서 작성 시점에는 모두 미실행이다. 후보가 변경되면 표와 지원 문구를 함께 수정한다.

| 후보 | 설치/시작 | 키 저장/부재 | 영상/오디오 | 로컬 STT | 내장 preview/seek | SRT/VTT | DPI/키보드 | 서명/배포 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Windows x64, P01에서 버전 확정 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 별도 범위다. |
| macOS arm64, P01에서 버전 확정 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 별도 범위다. |
| Linux x64, P01에서 배포판/세션 확정 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 미실행 | 별도 범위다. |

macOS x64·Windows arm64·Linux arm64는 바이너리/네이티브 의존성·실기 환경이 확보되면 같은 표에 추가한다. 기본 지원 목록에 넣고 나중에 검증을 생략하지 않는다. Linux는 X11/Wayland·Secret Service·codec/backend 설치 상태를 함께 기록한다.

## 18. 개발 실행·검증·패키징 절차

### 18.1 최초 구현 세션의 read-only 확인 명령

다음 PowerShell 명령은 저장소 상태와 SDK만 읽는다. PowerShell 코드를 사용자 문자열과 이어 붙이지 않는다.

```powershell
Set-Location -LiteralPath 'C:\github_dev\CueBridge'
git status --short
git log -5 --oneline
rg --files --hidden -g '!.git/**' -g '!bin/**' -g '!obj/**'
dotnet --info
dotnet --list-sdks
dotnet --version
Get-Date -Format 'yyyy-MM-dd HH:mm:ss K'
```

루트/상위 AGENTS가 있으면 먼저 읽는다. 위 명령을 실행했다고 빌드·실제 기능 검증을 했다고 기록하지 않는다. 훅 timeout이 한 번이라도 발생하면 사용자 규칙의 `C:\Users\heungbae\.codex\ORCA_CODEX_HOOK_TIMEOUT_RUNBOOK.md`를 먼저 읽고 `$env:CODEX_HOME`으로 실제 설정 위치를 확인한다. 비밀을 출력하거나 같은 도구 호출을 진단 없이 반복하지 않는다.

### 18.2 프로젝트 생성 후 로컬 검증

아래 명령은 **P02 이후 프로젝트 파일이 만들어졌을 때** 실행한다. 현재 계획 문서 작성 단계에서 존재하지 않는 솔루션을 빌드하지 않는다.

```powershell
dotnet restore CueBridge.slnx
dotnet build CueBridge.slnx -c Debug --no-restore
dotnet test tests/CueBridge.Domain.Tests/CueBridge.Domain.Tests.csproj -c Debug --no-build
dotnet test tests/CueBridge.Application.Tests/CueBridge.Application.Tests.csproj -c Debug --no-build
dotnet test tests/CueBridge.Infrastructure.Tests/CueBridge.Infrastructure.Tests.csproj -c Debug --no-build
dotnet test tests/CueBridge.Desktop.Tests/CueBridge.Desktop.Tests.csproj -c Debug --no-build
dotnet run --project src/CueBridge.Desktop/CueBridge.Desktop.csproj --no-build
git diff --check
git status --short
```

P00에서 채택한 test runner가 위 CLI와 다른 옵션을 요구하면 실제 프로젝트에 맞게 이 절과 스크립트를 함께 수정한다. 외부 smoke는 일반 `dotnet test` 기본 실행에 넣지 않는다. `Verify-Local` 스크립트는 local build·지정된 결정적 테스트·tool 진단만 기본 실행하고 actual service smoke는 명시 flag/실행 설정으로 분리한다. CI workflow를 만들거나 원격 실행을 유발하지 않는다.

### 18.3 실제 smoke의 제한과 기록

대표 대상은 20~60초 로컬 샘플과 짧은 허가된 단일 영상이다. 실제 링크는 저장소에 비밀·권한 의존 URL을 넣지 않으며 보고서에는 필요 최소 식별 정보만 남긴다. API는 사용자 키·작업 상한·전송 동의가 준비된 경우에만 명시 실행한다. 요청할 때마다 전체 큐를 재실행하지 말고 대상 작업·모델·최대 비용·기대 출력 범위를 고정한다.

사용량·실제 계정 요청 성공·도구 버전·샘플 길이·산출물 hash·검증 축을 남긴다. 사용자/개발 환경에 키가 없으면 실제 API를 임의 키·다른 계정·다른 공급사로 대체하지 않는다. fake와 fixture 검증 결과를 제공하고 실제 gate는 남긴다.

### 18.4 패키징 기본안

RID별 self-contained publish를 우선 실험한다. 미디어 backend·Skia·native tool이 있으므로 처음부터 SingleFile·trimming·NativeAOT를 켜지 않는다. 실제 선택 dependency가 해당 옵션을 지원하고 파일 추출/동적 load를 통과했을 때 별도 최적화한다. tool/model은 앱 실행 파일 하나에 모두 들어간다고 가정하지 않는다.

```powershell
# P16에서 검증한 RID에 한해 실행하는 로컬 예시다.
dotnet publish src/CueBridge.Desktop/CueBridge.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64
```

이 명령은 로컬 폴더 산출이며 운영 서버·스토어 배포가 아니다. 다른 OS cross-publish는 가능 여부 확인과 실제 OS 실행을 구별한다. package 스크립트가 기존 산출물을 재귀 삭제/이동한다면 resolved absolute target이 저장소 `artifacts` 아래인지 확인하고 같은 PowerShell 안에서 `-LiteralPath`로만 조작한다. 사용자 출력·AppData·source를 정리 대상으로 계산하지 않는다.

### 18.5 사용자 매뉴얼에 반드시 들어갈 절차

1. 앱 실행과 도구 진단, 누락 도구의 안전한 설치다.
2. API 키 없이 영상/오디오를 저장하는 각각의 동선이다.
3. 기존 자막 번역과 새 영상 기반 전사의 차이다.
4. 두 공급사 키 등록, 작업당 하나 선택, 번역/전사 모델 분리다.
5. 로컬 모델 설치·CPU 처리·오프라인 범위·저장 용량이다.
6. 외부 텍스트/음성 전송과 작업별 비용 상한·Unknown 요청이다.
7. 자막 검사 축·실제 동기 미실행·샘플 검토·기본 교정이다.
8. 큐 멈추는 중·취소·앱 종료·중단 복구다.
9. 출력/원본/임시/캐시 위치·보관/삭제·기록 삭제의 차이다.
10. 지원 OS/RID·미검증 기능·재생 미지원·외부 player다.

각 절차는 화면의 실제 버튼명·예상 상태·실패 시 다음 행동을 적는다. 사용자용 매뉴얼 앞부분은 제품·작업 방법이며 내부 아키텍처는 후반 부록으로 둔다.

## 19. 남은 결정·위험·공식 근거

### 19.1 구현 전/중 결정표

| 결정 | 현재 기본안 | 결정 시점·완료 증거 |
| --- | --- | --- |
| Avalonia 정확한 버전 | .NET 10 호환 안정 조합이다. | P00/P01 복원·실행·DPI 검증 후 pin한다. |
| 미디어 backend | LibVLCSharp/Avalonia 후보를 실험한다. | P01 실제 재생·seek·dispose·license다. |
| 기본 local model | CPU·다국어 후보를 비교한다. | P01/P10 용량·hash·샘플 시간/품질·license다. |
| API STT 모델 | 구간 timestamp가 검증된 현재 모델만 허용한다. | P00/P01 공식 계약·계정 실행·lifecycle다. |
| OS 최소 버전/RID | Win x64/mac arm64/Linux x64가 첫 후보군이다. | P01 선택 의존성 교집합·P15 실기 결과다. |
| FFmpeg/tool 배포 | pin·출처·hash·별도 설치/동봉을 검토한다. | P16 실제 build flags/license 고지다. |
| 기본 output | SRT·원문 보관 켬·이중 언어 끔이다. | P08 실제 UTF-8 roundtrip/동일 언어 중복 방지다. |
| 경고 표시 | 자동 축별 요약+cue issue다. | P12/P14 Error/Warning/NotRun 구별이다. |
| 임시 영상 삭제 | DeleteAfterReview는 검토 종료 후 명시 정리다. | P12/P13 lease와 복구 보호다. |
| 앱 정식 명칭 | CueBridge는 가제다. | 출시 전 별도 상표/패키지명 조사다. 이번 구현 gate와 섞지 않는다. |
| 서명/자동 업데이트 | 후속 범위다. | 별도 요청 시 설계·계정·플랫폼 검증한다. |

위 항목은 “나중에 알아서 구현”이 아니다. 기본안·결정 단계·증거가 정해진 기술 실험 항목이다. 외부 제약으로 요구를 충족할 수 없으면 적용 범위와 미완료 gate를 명시하고 사용자 결정이 필요한 정확한 선택지만 남긴다.

### 19.2 우선순위 위험

| 우선순위 | 위험 | 조기 감지/완화 |
| --- | --- | --- |
| 최상 | 자막용 API STT의 시간 지원·종료 모델 의존이다. | P01 실제 계약 gate·capability·모델 종료 안내다. |
| 최상 | 응답 유실 후 자동 재전송·중복 비용이다. | request ledger·Unknown 예약·명시 재개다. |
| 최상 | 영상 경로/AI 공급사 혼합으로 요구 이탈이다. | purpose 타입·plan guard·호출 spy다. |
| 높음 | yt-dlp/YouTube 변경·JS runtime 누락이다. | tool pin·diagnostic·외부 smoke 분리다. |
| 높음 | 미디어 native lib·OS codec·파일 잠금이다. | SPIKE-02·P15·명시 외부 player fallback이다. |
| 높음 | DB/file 확정 사이 crash다. | manifest·output commit journal·실패 주입이다. |
| 높음 | OS key store 부재·평문 fallback이다. | SPIKE-05·세션 모드·canary 검사다. |
| 중간 | 로컬 모델 메모리·속도·무음 환각이다. | CPU 샘플·용량 표시·무음 fixture·근거 없는 성능 보장 금지다. |
| 중간 | 목업 텍스트/아이콘 생성 흔적·고DPI다. | 개별 asset·실제 label·상태별 QA다. |
| 중간 | 배포 바이너리·코덱·모델 license다. | 출처/hash/build flags·검증 전 동봉 금지다. |

### 19.3 공식 근거를 사용하는 방법

이 문서의 도메인·schema·파일 분할·상태 머신은 CueBridge에 대한 구현 설계다. 외부 서비스의 공식 보장이라고 주장하지 않는다. 공식 자료를 열람한 항목도 구현 시작일·출시일에 다시 확인한다. 페이지 조회와 실제 계정 호출은 별도 증거다.

- 플랫폼 지원과 버전별 전제는 [Avalonia 지원 플랫폼](https://docs.avaloniaui.net/docs/supported-platforms)을 확인했다. 제품 지원 목록은 P15 결과로 확정한다.
- OpenAI의 자막 timestamp·파일 전사 경로는 [파일 전사 안내](https://developers.openai.com/api/docs/guides/speech-to-text)를 확인했다. 종료 모델 상태는 구현 시 [종료 안내](https://developers.openai.com/api/docs/deprecations)와 함께 재확인한다.
- 번역 응답 schema 경로는 [OpenAI 구조화 출력](https://developers.openai.com/api/docs/guides/structured-outputs), [Anthropic 구조화 출력](https://platform.claude.com/docs/en/build-with-claude/structured-outputs)을 확인했다. 실제 선택 모델의 지원 여부는 별도 catalog/실험이 필요하다.
- 모델 목록은 [OpenAI List models](https://developers.openai.com/api/reference/resources/models/methods/list), [Anthropic Models](https://platform.claude.com/docs/en/api/models)을 확인했다. 모든 capability가 동일 구조로 제공된다고 가정하지 않는다.
- 다운로드 도구의 옵션·의존성은 [yt-dlp 공식 저장소](https://github.com/yt-dlp/yt-dlp)를 확인했다. 실제 argv는 pin한 버전의 도움말·실행 결과로 고정한다.
- 로컬 STT 옵션·지원 출력은 [whisper.cpp CLI 공식 원문](https://raw.githubusercontent.com/ggml-org/whisper.cpp/master/examples/cli/README.md)을 확인했다. 실제 모델·바이너리는 버전과 hash를 기록한다.
- [FFmpeg 법적 안내](https://ffmpeg.org/legal.html)는 원본 기획서가 지정한 출시 전 확인 자료다. 이번 조사에서는 페이지 조회가 timeout되어 최신 본문을 확인하지 못했다. 실제 배포 build의 license/flags를 P16에서 직접 확인하기 전 재배포 적합성을 확정하지 않는다.

공식 가격을 확정해 금액표에 복사하지 않았다. 따라서 이 문서의 비용 계약은 **상한 제어 방식**이며 특정 모델 요금·계정 권한·미래 가용성을 보장하지 않는다.

## 20. 다음 세션 시작·종료 인계 계약

### 20.1 다음 구현 세션에 전달할 지시문

아래 블록은 다음 세션에서 이 문서를 기준으로 구현을 요청할 때 사용할 수 있다.

```text
C:\github_dev\CueBridge에서 작업한다.
사용자 규칙과 저장소/상위 AGENTS.md를 먼저 읽는다.
docs_working/CueBridge-앱기획서.md와
docs_working/CueBridge-상세-구현계획-1.md 및 목업 6개를 읽고 구현한다.

문서 1의 P00부터 의존성을 따라 실제 동작을 구현한다.
문서의 미완료 세부 태스크를 확인하고 완료할 때마다 즉시 체크한다.
기존 사용자 자료·변경은 보존한다. 구현하지 않은 항목은 체크하지 않는다.
세 목적을 별도 폼/옵션/파이프라인으로 유지한다.
기존 자막이면 자막만, 무자막이면 영상 다운로드 후 STT다.
작업당 공급사 하나와 선택 모델을 고정하고 임의 대체하지 않는다.
모델/도구/API/OS의 실제 제약은 공식 자료·기술 실험으로 검증한다.
로컬 구현/검증을 계속하되 외부 키·실기가 없는 gate는 미검증으로 남긴다.
CI·운영 배포·스토어 게시·working_log.md 작업은 하지 않는다.
실제 유료 호출은 제공된 키·전송 동의·예산과 실행 허용 범위 안에서만 한다.
종료 시 변경 파일·실제 실행 명령·검증 결과·미완료 gate·다음 태스크를 남긴다.
커밋/push는 사용자가 요청한 경우에만 한다.
```

사용자가 특정 P 단계 범위를 지시하면 그 범위를 위 지시문에 추가한다. 문서 전체를 다시 기획하는 것으로 구현을 대체하지 않는다. 기술 실험에서 변경한 계약은 이유·영향 태스크·검증 기준을 이 문서와 함께 갱신한다.

### 20.2 구현 중 증거 기록 형식

새 검증 보고서는 번호를 발급하고 다음 항목을 남긴다. 비밀·원문 본문·signed URL을 붙이지 않는다.

| 필드 | 기록 내용 |
| --- | --- |
| 대상 | P 단계·세부 태스크·AC/INV/FAIL ID다. |
| 구현 | 실제 변경 파일·주요 계약·완료/미완료다. |
| 환경 | OS/version/RID·SDK·package/tool/model pin이다. |
| 실행 | 실제 명령·시험 입력 fixture ID·실행 시각이다. |
| 기대/실제 | 검증하려는 행동과 관측 결과·실패 원인이다. |
| 증거 | 번호 보고서·스크린샷·output manifest·hash·test summary다. |
| 한계 | fake/실제 구분·샘플 범위·API 키/OS/사람 확인의 미실행이다. |
| 다음 | 바로 이어 할 태스크·필요 외부 조건·재실행 범위다. |

### 20.3 완료 판정

`문서 작성 완료`, `코드 구현 완료`, `로컬 자동 검증 통과`, `실제 API 통과`, `각 OS 수용 통과`, `사람의 동기/의미/사용성 확인`, `로컬 패키지 완성`, `배포 완료`는 각각 다른 상태다. 필요한 gate가 남으면 구현 범위와 남은 gate를 나란히 적는다. 테스트 수·build 성공·이미지 목업 존재만으로 제품 전체 수용을 선언하지 않는다.

다음 세션은 P00을 수행한 뒤 **SPIKE-01과 P02의 실제 창 실행**을 첫 가시적 결과로 만든다. 이후 이 계획의 순서에 따라 실제 파일 생성과 네 처리 경로를 연결한다. 현재 모든 P 태스크는 미완료이며, 원본 목업도 실제 실행 앱의 증거가 아니다.

### 20.4 이번 계획 문서의 검토 결과

2026-11-02 문서 작성 검토에서 주요 절 1~20의 연속성, D 태스크 7개, 구현 단계 17개, 구현 세부 태스크 126개의 식별자와 상태를 확인했다. 원본 기획서·읽어주세요·PNG 6개로 향하는 상대 링크 8개가 모두 존재하며, Markdown 코드 블록의 짝·표 열 수·중복 태스크·UTF-8 대체 문자·불필요한 공백을 검사했다. AC-01~20 추적 행을 모두 확인했다. 구현 P 태스크는 전부 미완료로 유지했다.

이번 산출물은 이 Markdown 파일 하나다. 앱 코드 작성·앱 빌드·CI·실제 API 호출·제품 수용 시험·원격 게시를 수행한 결과는 포함하지 않는다. 외부 공식 페이지의 확인 범위와 FFmpeg 페이지 조회 실패는 19.3절에 명시했다. 다음 세션은 이 검토를 앱 기능 검증으로 간주하지 않고 P00부터 실제 구현 상태를 확인한다.


## 21. 구현 세션의 상태 갱신

2026-11-02 후속 구현에서 네 목적 경로, 순차 큐, SQLite·파일 복구, 두 공급사 HTTP, 비용·동의, 로컬/API STT, 검토·설정·이력·진단과 로컬 패키징을 연결했다. 실제 YouTube 기존 자막·전체 저해상도 영상·전체 오디오 및 영상에서 추출한 30초 로컬 전사를 확인했다. 원본 영상에는 기존 트랙이 있으므로 진짜 무자막 콘텐츠의 자동 route 수용까지 통과했다고 확대하지 않는다.

수용 판정의 gate는 유지한다. 사용자 요청 후 P 체크는 구현·기존 검증·인계 완료로 구분했고, 아직 실행하지 않은 실제 API·다른 OS·사람의 청취·화면 수용은 22.1절에, 추가 개발 시험은 22.2절에 명시했다. 이관 완료를 검증 통과로 취급하지 않는다. headless Skia 100/150/200% 렌더와 Windows native 화면 수용은 서로 다른 증거다. 원본 20.4절은 최초 계획 작성 당시 기록이다. 현재 상태는 이 절·체크리스트·보고서 2가 우선한다.

자막 폼은 다중 링크 분석과 행별 트랙 선택을 중심으로 구성하고 실제 cue 편집·미디어 미리보기는 공통 검토 화면에 모았다. 기존 목업의 한 창 안 편집 패널을 그대로 복제한 것은 아니다. 아이콘은 새 scalable path로 직접 작성했고 생성 PNG를 런타임 배경으로 사용하지 않았다.

## 22. 사용자 검증 통합과 추가 개발 검증

사용자의 후속 요청에 따라 종전 미체크 항목을 담당별로 재분류했다. 기존 P 항목은 구현 근거 확인·별도 검증 항목으로의 이관을 마친 상태로 체크했다. 기존 요구를 삭제하거나 실행하지 않은 시험을 통과시킨 것은 아니다.

### 22.1 사용자 검증 통합 항목

- [x] U00 사용자 환경·계정·사람 판단이 필요한 확인을 U01~U06에 통합하고 관련 P 항목의 이관 표시를 완료한다.

**이 항목의 체크는 통합·인계 완료다. 아래 실제 사용자 검증 결과는 모두 미확인이다.** 아래 표 한곳에서만 사용자의 수용 결과를 관리한다. 사용자는 각 행에 실제 OS·버전·모델·확인 날짜·결과·발견 문제를 남긴다. 전체 OS나 전 구간을 확인하지 않았다면 확인한 범위만 기록한다. 실제 통과 전에는 출시 수용 완료로 판단하지 않는다.

| ID | 사용자가 확인할 내용과 순서 | 기대 결과 | 실제 결과 | 이관한 원래 항목 |
| --- | --- | --- | --- | --- |
| U01 | 홈→자막/영상/오디오→큐→설정→이력→검토로 이동하고 Tab/Enter·focus 복귀·파일/폴더 선택·긴 제목·100/150/200% 배율·필요한 screen reader를 확인한다. 목업과 비교해 잘림과 버튼 식별을 확인한다. | 주요 동선을 찾을 수 있고 글자·입력·대화상자가 잘리지 않는다. 키보드 focus와 상태 안내를 구별할 수 있다. | 미확인이다. | P01-01, P06-06, P12-08의 사람 사용성 부분, P14-05, P15-05의 Windows UI 부분이다. |
| U02 | 실제 로컬 미디어를 열고 처음/중간/끝·Error cue를 재생·seek·일시정지한다. 눈과 귀로 영상·소리·자막 동기를 확인하고 외부 player 대체 동선과 지원하지 않는 미디어의 오류 안내를 확인한다. | 화면·소리가 실제로 재생되고 선택 시간으로 이동한다. 확인한 샘플의 동기만 기록한다. dummy 재생·자동 검사와 사람 확인을 혼동하지 않는다. | 미확인이다. | P01-02, P12-08의 사람 재생 부분, P15-03의 청취 부분이다. |
| U03 | Windows ZIP을 개발 폴더 밖에서 풀어 도구·VLC/libvlc를 준비한다. 앱 UI에서 기존 자막·새 전사·영상·오디오를 실행하고 큐 정지/재개·출력·검토·검토 이탈 후 draft 복원·폴더 열기를 확인한다. | 독립된 목적별 옵션으로 실제 파일이 열리고 저장 위치·성공/경고·미실행을 이해할 수 있다. 새 전사는 전체 영상 처리 여부와 시험 범위를 구별한다. | 미확인이다. | P07-08, P14-05의 실제 작업 동선 부분, P16-03이다. |
| U04 | 본인 OpenAI/Anthropic 키를 앱 OS 저장소 또는 세션에 등록하고 사용할 모델의 가격·작은 USD 한도·전송 범위를 확인한다. 공급사별 짧은 번역과 가용한 OpenAI 구간 timestamp STT를 실행한다. | 선택 공급사·모델만 사용하고 cue ID/시간을 유지한다. 예산·권한·timestamp 미지원은 명확히 차단한다. 비용·모델·사용 범위를 실제 결과와 함께 기록한다. | 미확인이다. 키·예산·전송 실행 허가를 아직 제공하지 않았다. | P09-09, P15-02다. |
| U05 | 사용할 Windows x64/macOS arm64/Linux x64 환경에서 시작·키 저장/삭제·저장소 부재 세션 모드·도구 진단·다운로드·로컬 STT·미리보기·SRT/VTT·파일 열기를 확인한다. | 실제 시험한 OS/RID와 의존성에서만 정상 동작으로 기록한다. 장비가 없는 OS는 계속 미검증으로 둔다. | Windows 기계적 증거만 있다. 사용자 수용 및 macOS/Linux 실기는 미확인이다. | P15-04, P15-05의 플랫폼·OS 저장소 부분이다. |
| U06 | 원문·번역을 지정한 처음/중간/끝·경고 구간에서 읽고 오역·누락·용어·줄바꿈·가독성을 확인한다. 수정·재번역 제안·의미 제안을 확인 후 적용해 다시 출력한다. | 확인한 언어·cue 범위의 의미와 사용성을 사람 기준으로 판정한다. 자동 검사·LLM 제안을 전 구간 의미 통과로 바꾸지 않는다. | 미확인이다. | P15-03의 의미 부분, P12의 사용자 의미 수용이다. |

API 키 자체는 문서·대화·진단에 기록하지 않는다. U04의 사용자 실행은 새 유료 호출을 임의로 허가하는 것으로 간주하지 않는다. 사용자가 에이전트 실행을 원하면 키 준비·전송 범위·예산·실행 대상을 명시한 뒤 수행한다.

### 22.2 에이전트가 수행할 추가 개발 검증

다음은 사용자에게 떠넘길 항목이 아니다. 이미 통과한 86개 기능 테스트와 실제 샘플 시험을 보완하는 개발 검증이며 아직 완료하지 않았다. 성능·부하·대량 UI·장시간 처리 시험은 포함하지 않는다. 남은 항목 ID는 A01·A03이며 삭제한 A02 번호는 재사용하지 않는다.

- [ ] A01 다운로드/STT/번역의 실제 프로세스 강제 종료 시점, 취소 직후 늦은 이벤트, 디스크 부족을 추가 주입해 checkpoint·Unknown 비용·완료 파일 보존·재개를 확인한다. 기존 순차 3작업·취소·CAS·ledger·output rename 복구 자동 테스트와 구별한다. 원래 P11-08의 남은 개발 검증이다.
- [ ] A03 처리 권한이 확인된 진짜 무자막 원본을 추가로 확보한 뒤 분석 결과의 트랙 없음→영상 다운로드→음성 추출→로컬 STT→출력 자동 경로를 bounded smoke로 확인한다. 기존 허가 영상에는 자막이 있으므로 명시 새 전사 30초 시험만으로 이 항목을 완료하지 않는다. 원래 P15-01의 남은 개발 검증이다.

사용자가 U 항목을 확인해도 A 항목은 자동 완료되지 않는다. A 항목을 통과해도 실제 API·OS·사람의 수용을 자동 완료하지 않는다.

### 22.3 성능 시험의 범위 제외

사용자의 후속 지시에 따라 성능·부하·처리 속도·응답 시간·메모리·대량 cue UI·장시간/고용량 처리 시험을 개발 검증 목록과 완료·출시 수용 gate에서 제외한다. 성능 시험은 사용자가 별도로 수행하며 이 문서의 사용자 필수 검증 U01~U06에도 추가하지 않는다. 통과·미통과·미완료로 판정하지 않고 **이번 검증 범위 제외**로 표시한다.

종전 A02의 대량 UI·성능 부분은 삭제했다. 그 안에 섞여 있던 일반 재생·미지원 오류 안내·draft 복원은 성능 측정 없이 U02·U03의 기능 확인으로 통합했다. 이미 실행한 10,000 cue 파일 왕복 테스트는 내용·ID·시간 보존을 확인하는 기능 검사 기록이며 성능 시험 실적이나 성능 보장으로 사용하지 않는다. 기존 강제 종료·취소·디스크 부족·과금 불명 복구는 기능·장애 처리 검증이므로 A01에 유지한다.
