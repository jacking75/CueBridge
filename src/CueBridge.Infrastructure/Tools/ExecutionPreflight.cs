using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
namespace CueBridge.Infrastructure.Tools;
public sealed class ExecutionPreflight(ToolRegistry tools,IAiGateway ai,ISecretStore secrets,IArtifactStore files):IExecutionPreflight
{
    public async Task CheckAsync(Job job,CancellationToken ct)
    {
        job.Snapshot.Validate();
        if (job.Snapshot.Options is XMediaOptions) return;
        _ = tools.Resolve("yt-dlp");
        if(job.Snapshot.Options is not SubtitleOptions{Route:SubtitleRoute.ExistingTrack}){_=tools.Resolve("ffmpeg");_=tools.Resolve("ffprobe");}
        if(job.Snapshot.Options is not SubtitleOptions s)return;
        if(s.Route==SubtitleRoute.NewTranscription && s.Stt?.Mode==SttMode.Local)
        {
            if(!Path.IsPathFullyQualified(s.Stt.EnginePath)||!File.Exists(s.Stt.EnginePath)||!File.Exists(s.Stt.Model))throw Errors.Selection("로컬 전사 도구와 모델을 설치해야 한다. 영상 다운로드 전에 중단했다.");
            if(!string.Equals(await files.HashAsync(s.Stt.Model,ct),s.Stt.ModelHash,StringComparison.OrdinalIgnoreCase))throw Errors.Selection("로컬 모델 해시가 바뀌었다. 새 모델을 명시적으로 선택해야 한다.");
        }
        if(s.NeedsTranslation&&s.Provider==Provider.Local)
        {
            var localModels=await ai.ModelsAsync(Provider.Local,ct);
            if(!localModels.Any(m=>m.Id==s.TranslationModel&&m.Translation))throw new AppException("ModelUnavailable","로컬 LLM이 설치되지 않았다. 설정의 로컬 모델 다운로드 버튼으로 설치해야 한다.");
        }
        if(!s.NeedsRemote)return;
        if(string.IsNullOrWhiteSpace(await secrets.ReadAsync(s.Provider,ct)))throw new AppException("ProviderAuth","선택한 공급사의 API 키가 없다.");
        var models=await ai.ModelsAsync(s.Provider,ct);
        if(s.NeedsTranslation && !models.Any(m=>m.Id==s.TranslationModel&&m.Translation))throw new AppException("ModelUnavailable","선택 번역 모델이 현재 목록에서 확인되지 않는다. 임의 대체하지 않는다.");
        if(s.Stt?.Mode==SttMode.Api && !models.Any(m=>m.Id==s.Stt.Model&&m.SegmentTimestamps))throw new AppException("ModelUnavailable","선택 전사 모델의 구간 시간 기능·수명이 확인되지 않는다.");
    }
}
