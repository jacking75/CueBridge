using CueBridge.Application.Abstractions;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Common;
namespace CueBridge.Application.Analysis;
public record AnalysisRow(int Line, string Status, SourceVideo? Source, MediaMetadata? Metadata, string? Error);
public sealed class AnalyzeLinksHandler(IMetadataSource source, SemaphoreSlim executionGate)
{
    public async Task<IReadOnlyList<AnalysisRow>> AnalyzeAsync(string lines, CancellationToken ct)
    {
        var rows = new List<AnalysisRow>(); var seen = new HashSet<string>(); int line = 0;
        await executionGate.WaitAsync(ct);
        try
        {
            foreach (string input in lines.Split('\n'))
            {
                line++; if (string.IsNullOrWhiteSpace(input)) continue;
                SourceVideo video;
                try { video = VideoUrl.Parse(input); } catch (Exception ex) when (ex is AppException or InvalidOperationException) { rows.Add(new(line,"Invalid",null,null,Errors.Safe(ex))); continue; }
                if (!seen.Add(video.VideoId)) { rows.Add(new(line,"Duplicate",video,null,"현재 입력의 중복 영상이다.")); continue; }
                try { rows.Add(new(line,"Ready",video,await source.InspectAsync(video,ct),null)); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { rows.Add(new(line,"Failed",video,null,Errors.Safe(ex))); }
            }
        }
        finally { executionGate.Release(); }
        return rows;
    }
}
