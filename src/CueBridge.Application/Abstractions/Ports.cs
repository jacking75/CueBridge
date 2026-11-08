using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
namespace CueBridge.Application.Abstractions;
public interface IMetadataSource { Task<MediaMetadata> InspectAsync(SourceVideo source, CancellationToken ct); }
public interface ISubtitleSource { Task<string> DownloadTrackAsync(SourceVideo source, SubtitleTrack track, string workspace, CancellationToken ct); }
public interface IPostMediaDownloader { Task<string> DownloadAsync(PostMedia attachment, string workspace, CancellationToken ct); }
public interface IMediaDownloader
{
    Task<string> DownloadVideoAsync(MediaMetadata metadata, VideoOptions options, string workspace, CancellationToken ct);
    Task<string> DownloadAudioAsync(MediaMetadata metadata, AudioOptions options, string workspace, CancellationToken ct);
}
public record MediaProbe(long DurationMs, bool Video, bool Audio, int Height, string Container);
public interface IMediaProcessor
{
    Task<MediaProbe> ProbeAsync(string path, CancellationToken ct);
    Task<string> ExtractAsync(string path, string target, CancellationToken ct, long? startMs = null, long? lengthMs = null);
    Task<string> ConvertAudioAsync(string source, AudioOptions options, string target, CancellationToken ct);
}
public interface IJobRepository
{
    Task<IReadOnlyList<Job>> ListAsync(CancellationToken ct = default);
    Task AddAsync(Job job, CancellationToken ct = default);
    Task SaveAsync(Job job, int expectedRevision, CancellationToken ct = default);
    Task RecoverAsync(CancellationToken ct = default);
    Task RemoveAsync(Guid id, CancellationToken ct = default);
    Task ReorderAsync(Guid id, int direction, CancellationToken ct = default);
    Task ReplaceSnapshotAsync(Guid id, JobOptionsSnapshot snapshot, int expectedRevision, CancellationToken ct = default);
}
public record RemoteReservation(Guid Id, Guid JobId, Provider Provider, string Model, string Operation, string Chunk, decimal MaximumUsd);
public interface IRequestLedger
{
    Task ReserveAsync(RemoteReservation request, decimal limit, CancellationToken ct);
    Task SetStatusAsync(Guid id, string status, decimal? estimated, CancellationToken ct);
    Task<bool> HasUnknownAsync(Guid jobId, CancellationToken ct);
    Task<decimal> TotalAsync(Guid jobId, CancellationToken ct);
}
public interface ISecretStore
{
    string Mode { get; }
    Task<string?> ReadAsync(Provider provider, CancellationToken ct);
    Task WriteAsync(Provider provider, string key, CancellationToken ct);
    Task DeleteAsync(Provider provider, CancellationToken ct);
}
public record ModelDescriptor(Provider Provider, string Id, bool Translation, bool SegmentTimestamps, string Availability, string Evidence);
public record TranslationInput(string Id, string Text);
public record TranslationRequest(string SourceLanguage, string TargetLanguage, IReadOnlyList<TranslationInput> Items, IReadOnlyList<TranslationInput> Before, IReadOnlyList<TranslationInput> After, IReadOnlyDictionary<string,string> Glossary, string Mode="translate", IReadOnlyDictionary<string,string>? ExistingTranslations=null);
public record TranslationResult(string Json, long InputTokens, long OutputTokens);
public interface IAiGateway
{
    Task<IReadOnlyList<ModelDescriptor>> ModelsAsync(Provider provider, CancellationToken ct);
    Task<TranslationResult> TranslateAsync(Provider provider, string model, TranslationRequest request, CancellationToken ct);
    Task<IReadOnlyList<SubtitleCue>> TranscribeAsync(SubtitleOptions options, string audio, CancellationToken ct);
}
public record LocalModelDownloadProgress(string Status, long Completed = 0, long Total = 0);
public interface ILocalLlmService
{
    Task<IReadOnlyList<ModelDescriptor>> ModelsAsync(CancellationToken ct);
    Task PullAsync(string model, IProgress<LocalModelDownloadProgress>? progress, CancellationToken ct);
}
public interface ILocalTranscriber { Task<SubtitleDocument> TranscribeAsync(SttOptions options, string audio, string language, CancellationToken ct); }
public interface IArtifactStore
{
    string Workspace(Guid id);
    Task WriteJsonAsync<T>(Guid id, string relative, T value, CancellationToken ct);
    Task<T?> ReadJsonAsync<T>(Guid id, string relative, CancellationToken ct);
    Task<string> HashAsync(string path, CancellationToken ct);
    Task<bool> CheckpointValidAsync(Guid jobId, string step, string signature, CancellationToken ct);
    Task CheckpointAsync(Guid jobId, string step, string signature, IReadOnlyList<string> files, CancellationToken ct);
}
public interface IOutputCommitter { Task<string?> CommitAsync(Guid jobId, string source, string name, OutputOptions output, CancellationToken ct); }
public record PipelineResult(IReadOnlyList<string> Outputs, bool Warnings);
public interface IJobPipeline { Task<PipelineResult> RunAsync(Job job, Func<string,Task> boundary, CancellationToken ct); }
public interface IExecutionPreflight { Task CheckAsync(Job job,CancellationToken ct); }
public interface IContentCache
{
    Task<T?> ReadAsync<T>(string kind,string key,CancellationToken ct);
    Task WriteAsync<T>(string kind,string key,T value,CancellationToken ct);
}
