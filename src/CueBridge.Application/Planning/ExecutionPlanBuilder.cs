using CueBridge.Domain.Jobs;
namespace CueBridge.Application.Planning;
public static class ExecutionPlanBuilder
{
    public static IReadOnlyList<string> Build(JobOptionsSnapshot snapshot)
    {
        snapshot.Validate();
        return snapshot.Options switch
        {
            XMediaOptions x => ["Preflight", "DownloadPostMedia", ..(x.Videos ? new[] { "ProbeVideo" } : Array.Empty<string>()), "Commit"],
            VideoOptions => ["Preflight", "DownloadVideo", "ProbeVideo", "Commit"],
            AudioOptions => ["Preflight", "DownloadAudio", "ConvertAudio", "ProbeAudio", "Commit"],
            SubtitleOptions s => ["Preflight", ..(s.Route == SubtitleRoute.ExistingTrack ? new[] { "DownloadTrack", "Parse", "Normalize" } : new[] { "DownloadVideo", "ProbeVideo", "ExtractAudio", "ChunkAudio", "Transcribe", "MergeSegments" }), s.NeedsTranslation ? "Translate" : "TranslationNotRequired", "Validate", "Export"],
            _ => throw new InvalidOperationException()
        };
    }
}
