using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;
using CueBridge.Domain.Common;

namespace CueBridge.Domain.Jobs;
public enum JobKind { Subtitles, Video, Audio, XMedia }
public enum Provider { None, OpenAI, Anthropic, Local }
public static class LocalAiDefaults
{
    public const string Model = "qwen3:1.7b";
    public const string PreviousModel = "qwen3:4b";
}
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
[JsonDerivedType(typeof(XMediaOptions), "x-media")]
public abstract record PurposeOptions;
public sealed record XMediaOptions(bool Images = true, bool Videos = true) : PurposeOptions;
public sealed record VideoOptions(int? Height = null, string Container = "mkv", MissingQualityPolicy MissingQuality = MissingQualityPolicy.Ask, bool AllowTranscode = false, string? VideoFormat = null, string? AudioFormat = null,
    // 구간이 없는 작업의 JSON·Hash가 이전 버전과 같도록 null은 쓰지 않는다.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? StartSeconds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? EndSeconds = null) : PurposeOptions
{
    [JsonIgnore] public bool HasSection => StartSeconds is not null || EndSeconds is not null;
    [JsonIgnore] public string SectionText => HasSection ? $"구간 {FormatTime(StartSeconds ?? 0)}~{(EndSeconds is int end ? FormatTime(end) : "끝")}" : "전체";
    public long ExpectedLengthMs(long durationMs) => durationMs <= 0 || !HasSection ? durationMs : Math.Min((EndSeconds ?? long.MaxValue / 1000) * 1000L, durationMs) - (StartSeconds ?? 0) * 1000L;
    public static string FormatTime(int seconds) => seconds >= 3600 ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}" : $"{seconds / 60}:{seconds % 60:00}";
    // "초", "분:초", "시:분:초"를 받는다. 빈 값은 지정하지 않은 것이다.
    public static int? ParseTime(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string[] parts = text.Trim().Split(':');
        long total = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts.Length > 3 || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int value) || i > 0 && value >= 60 || (total = total * 60 + value) > int.MaxValue)
                throw Errors.Selection("구간 시각은 초, 분:초, 시:분:초 형식이어야 한다. 예: 90, 1:30, 1:02:03");
        }
        return (int)total;
    }
}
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
    public bool NeedsRemote => NeedsTranslation && Provider != Provider.Local || Route == SubtitleRoute.NewTranscription && Stt?.Mode == SttMode.Api;
}
public sealed record JobOptionsSnapshot(SourceVideo Source, OutputOptions Output, PurposeOptions Options, int SchemaVersion = 1)
{
    public JobKind Kind => Options switch { SubtitleOptions => JobKind.Subtitles, VideoOptions => JobKind.Video, AudioOptions => JobKind.Audio, XMediaOptions => JobKind.XMedia, _ => throw new InvalidOperationException() };
    [JsonIgnore] public string Hash => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));
    public void Validate()
    {
        if (SchemaVersion != 1 || !Path.IsPathFullyQualified(Output.Directory)) throw Errors.Selection("출력은 절대 경로여야 하며 지원 옵션 버전이 필요하다.");
        bool isX = CueBridge.Domain.Media.VideoUrl.Parse(Source.CanonicalUrl).VideoId.StartsWith("x-", StringComparison.Ordinal);
        if (isX != (Options is XMediaOptions)) throw Errors.Selection("X 게시물은 영상·이미지 다운로드 화면에서 처리해야 한다.");
        if (Options is XMediaOptions { Images: false, Videos: false }) throw Errors.Selection("이미지 또는 동영상을 선택해야 한다.");
        if (Options is VideoOptions v && (v.Container is not ("mkv" or "mp4" or "webm") || v.Height is <= 0)) throw Errors.Selection("영상 컨테이너는 mkv/mp4/webm, 높이는 양수 또는 null이어야 한다.");
        if (Options is VideoOptions section && (section.StartSeconds < 0 || section.EndSeconds <= (section.StartSeconds ?? 0))) throw Errors.Selection("구간 시작은 0 이상이고 끝은 시작보다 뒤여야 한다.");
        if (Options is AudioOptions a && (a.Format is not ("source" or "mp3" or "m4a" or "wav") || a.BitrateKbps is < 8 or > 512 || a.SampleRateHz is < 8000 or > 192000 || a.Channels is < 1 or > 2)) throw Errors.Selection("오디오 형식·비트레이트·샘플레이트·채널 옵션이 올바르지 않다.");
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
        if (s.NeedsTranslation && s.Provider != Provider.Local && !s.TextConsent || s.Stt?.Mode == SttMode.Api && s.Route == SubtitleRoute.NewTranscription && !s.AudioConsent) throw Errors.Selection("텍스트·음성의 외부 전송 동의를 확인해야 한다.");
    }
}
