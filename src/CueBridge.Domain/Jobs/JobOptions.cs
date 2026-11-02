using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;
using CueBridge.Domain.Common;

namespace CueBridge.Domain.Jobs;
public enum JobKind { Subtitles, Video, Audio }
public enum Provider { None, OpenAI, Anthropic }
public enum SubtitleRoute { ExistingTrack, NewTranscription }
public enum SttMode { Local, Api }
public enum ConflictPolicy { Rename, Skip, Ask, Overwrite }
public enum MissingQualityPolicy { Ask, BestBelow }
public enum JobState { Queued, Preflighting, Running, PauseRequested, Paused, NeedsSelection, NeedsBudgetConfirmation, RetryWaiting, Interrupted, Cancelling, Cancelled, Failed, Completed, CompletedWithWarnings }
public record SourceVideo(string VideoId, string CanonicalUrl);
public record OutputOptions(string Directory, ConflictPolicy Conflict = ConflictPolicy.Rename);
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SubtitleOptions), "subtitles")]
[JsonDerivedType(typeof(VideoOptions), "video")]
[JsonDerivedType(typeof(AudioOptions), "audio")]
public abstract record PurposeOptions;
public sealed record VideoOptions(int? Height = null, string Container = "mkv", MissingQualityPolicy MissingQuality = MissingQualityPolicy.Ask, bool AllowTranscode = false, string? VideoFormat = null, string? AudioFormat = null) : PurposeOptions;
public sealed record AudioOptions(string Format = "source", int BitrateKbps = 192, int SampleRateHz = 48000, int Channels = 2, bool AllowTranscode = false, string? AudioFormat = null) : PurposeOptions;
public sealed record SttOptions(SttMode Mode = SttMode.Local, string Model = "", string ModelHash = "", string EnginePath = "", bool ApiTimestampVerified = false);
public sealed record PriceSnapshot(decimal InputPerMillion, decimal OutputPerMillion, decimal AudioPerMinute, string SourceUrl, DateTimeOffset VerifiedAt, Provider Provider = Provider.None, string ModelId = "", string TranscriptionModelId = "")
{
    public bool Valid => InputPerMillion >= 0 && OutputPerMillion >= 0 && AudioPerMinute >= 0 &&
        Uri.TryCreate(SourceUrl, UriKind.Absolute, out var uri) && uri.Scheme == "https" && VerifiedAt <= DateTimeOffset.UtcNow && VerifiedAt > DateTimeOffset.UtcNow.AddDays(-30);
}
public sealed record SubtitleOptions(SubtitleRoute Route, string SourceLanguage, string TargetLanguage,
    string? TrackId = null, Provider Provider = Provider.None, string? TranslationModel = null,
    SttOptions? Stt = null, bool Srt = true, bool Vtt = false, bool KeepOriginal = true, bool Bilingual = false,
    decimal BudgetUsd = 1, PriceSnapshot? Price = null, bool TextConsent = false, bool AudioConsent = false,
    bool KeepMedia = false, string? GlossaryHash = null) : PurposeOptions
{
    public bool NeedsTranslation => !string.Equals(SourceLanguage, TargetLanguage, StringComparison.OrdinalIgnoreCase);
    public bool NeedsRemote => NeedsTranslation || Route == SubtitleRoute.NewTranscription && Stt?.Mode == SttMode.Api;
}
public sealed record JobOptionsSnapshot(SourceVideo Source, OutputOptions Output, PurposeOptions Options, int SchemaVersion = 1)
{
    public JobKind Kind => Options switch { SubtitleOptions => JobKind.Subtitles, VideoOptions => JobKind.Video, AudioOptions => JobKind.Audio, _ => throw new InvalidOperationException() };
    [JsonIgnore] public string Hash => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));
    public void Validate()
    {
        if (SchemaVersion != 1 || !Path.IsPathFullyQualified(Output.Directory)) throw Errors.Selection("출력은 절대 경로여야 하며 지원 옵션 버전이 필요하다.");
        if (Options is AudioOptions audio && audio.Format != "source" && !audio.AllowTranscode) throw Errors.Selection("오디오 형식 변환을 허용해야 한다.");
        if (Options is not SubtitleOptions s) return;
        if (!s.Srt && !s.Vtt) throw Errors.Selection("자막 출력 형식을 선택해야 한다.");
        if (string.IsNullOrWhiteSpace(s.SourceLanguage) || string.IsNullOrWhiteSpace(s.TargetLanguage)) throw Errors.Selection("원본 언어와 목표 언어가 필요하다.");
        if (s.Route == SubtitleRoute.ExistingTrack && string.IsNullOrEmpty(s.TrackId)) throw Errors.Selection("자막 트랙을 선택해야 한다.");
        if (s.Route == SubtitleRoute.NewTranscription && s.Stt is null) throw Errors.Selection("전사 방식을 선택해야 한다.");
        if (s.Stt?.Mode == SttMode.Api && s.Route == SubtitleRoute.NewTranscription && (s.Provider != Provider.OpenAI || !s.Stt.ApiTimestampVerified))
            throw Errors.Selection("API 전사는 OpenAI와 확인된 구간 타임스탬프 모델이 필요하다. 로컬 전사 또는 OpenAI를 명시적으로 선택해야 한다.");
        if (s.NeedsTranslation && (s.Provider == Provider.None || string.IsNullOrEmpty(s.TranslationModel))) throw Errors.Selection("번역에는 공급사와 번역 모델이 필요하다.");
        if (s.NeedsRemote && (s.Price?.Valid != true || s.BudgetUsd <= 0)) throw new AppException("Budget", "확인된 가격과 양수의 USD 한도가 필요하다.");
        if(s.NeedsRemote && (s.Price!.Provider!=s.Provider || s.NeedsTranslation && (s.Price.ModelId!=s.TranslationModel || s.Price.InputPerMillion+s.Price.OutputPerMillion<=0) || s.Stt?.Mode==SttMode.Api && (s.Price.TranscriptionModelId!=s.Stt.Model || s.Price.AudioPerMinute<=0)))throw new AppException("Budget","선택 공급사·번역/전사 모델에 일치하는 공식 단가를 설정에서 확인해야 한다.");
        if (s.NeedsTranslation && !s.TextConsent || s.Stt?.Mode == SttMode.Api && s.Route == SubtitleRoute.NewTranscription && !s.AudioConsent) throw Errors.Selection("텍스트·음성의 외부 전송 동의를 확인해야 한다.");
    }
}
