using CueBridge.Application.Abstractions;
using CueBridge.Application.Translation;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Subtitles;
using System.Security.Cryptography;
using System.Text;
namespace CueBridge.Application.Transcription;
public sealed record AudioChunk(int Index, long StartMs, long EndMs, long DecodeStartMs);
public static class AudioChunkPlanner
{
    public static IReadOnlyList<AudioChunk> Plan(long durationMs, long maxDurationMs = 300000, long maxBytes = 20_000_000)
    {
        if (durationMs <= 0) throw Errors.Selection("음성 길이가 없다.");
        // PCM16 mono 16k: 32 bytes/ms, plus WAV header; overlap counts toward byte budget.
        long width = Math.Min(maxDurationMs,(maxBytes-4096)/32-2000);
        if (width <= 2000) throw Errors.Selection("청크 한도가 너무 작다.");
        var result = new List<AudioChunk>();
        for (long start = 0; start < durationMs; start += width) result.Add(new(result.Count,start,Math.Min(durationMs,start+width),Math.Max(0,start-1000)));
        return result;
    }
}
public static class SegmentMerger
{
    public static IReadOnlyList<SubtitleCue> Merge(IEnumerable<(AudioChunk Chunk,IReadOnlyList<SubtitleCue> Cues)> chunks, long durationMs)
    {
        var result = new List<SubtitleCue>();
        foreach (var (chunk,cues) in chunks)
            foreach (var cue in cues)
            {
                long start = checked(cue.StartMs+chunk.DecodeStartMs), end = checked(cue.EndMs+chunk.DecodeStartMs);
                if (cue.StartMs < 0 || start >= end || end > Math.Min(chunk.EndMs+1000,durationMs)+100) throw new AppException("TimestampInvalid","전사 응답이 청크 시간 범위를 초과한다.");
                if (result.TakeLast(6).Any(p => p.StartMs < end && start < p.EndMs && string.Equals(p.SourceText.Trim(),cue.SourceText.Trim(),StringComparison.Ordinal))) continue;
                result.Add(cue with { StartMs=start,EndMs=end,OriginalStartMs=start,OriginalEndMs=end });
            }
        return result.OrderBy(c => c.StartMs).Select((c,i) => c with { Id=$"c{i+1:000000}" }).ToArray();
    }
}
public sealed class TranscriptionService(IMediaProcessor media, ILocalTranscriber local, IAiGateway ai, IArtifactStore artifacts, RemoteCallGate gate,IContentCache? cache=null)
{
    public async Task<SubtitleDocument> TranscribeAsync(Job job, string video, Func<string,Task> boundary, CancellationToken ct)
    {
        var options = (SubtitleOptions)job.Snapshot.Options; var stt = options.Stt!;
        var probe = await media.ProbeAsync(video,ct);
        if (!probe.Video || !probe.Audio) throw new AppException("VideoRequired","새 자막은 영상·음성이 포함된 영상 파일이 선행해야 한다.");
        string workspace = artifacts.Workspace(job.Id); var results = new List<(AudioChunk,IReadOnlyList<SubtitleCue>)>();
        foreach (var chunk in AudioChunkPlanner.Plan(probe.DurationMs))
        {
            string relative = $"stt/chunk-{chunk.Index:0000}.json", step=$"stt-{chunk.Index:0000}";
            string signature = $"v1|{stt.Mode}|{stt.Model}|{stt.ModelHash}|{options.SourceLanguage}|{await artifacts.HashAsync(video,ct)}|{chunk}";
            if (await artifacts.CheckpointValidAsync(job.Id,step,signature,ct))
            { var cached = await artifacts.ReadJsonAsync<SubtitleDocument>(job.Id,relative,ct); if (cached is not null) { results.Add((chunk,cached.Cues)); continue; } }
            await boundary($"ExtractAudio:{chunk.Index+1}");
            string audio = await media.ExtractAsync(video,Path.Combine(workspace,$"audio/chunk-{chunk.Index:0000}.wav"),ct,chunk.DecodeStartMs,Math.Min(chunk.EndMs+1000,probe.DurationMs)-chunk.DecodeStartMs);
            if (new FileInfo(audio).Length > 20_000_000) throw Errors.Selection("실제 청크 크기가 업로드 한도를 초과한다.");
            string engineHash=File.Exists(stt.EnginePath)?await artifacts.HashAsync(stt.EnginePath,ct):"api";
            string cacheKey=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"stt-v1|{await artifacts.HashAsync(audio,ct)}|{stt.Mode}|{stt.Model}|{stt.ModelHash}|{engineHash}|{options.SourceLanguage}|pcm16-mono-16k-segment")));
            var cachedDocument=cache is null?null:await cache.ReadAsync<SubtitleDocument>("stt",cacheKey,ct);
            await boundary($"Transcribe:{chunk.Index+1}");
            SubtitleDocument document;
            if(cachedDocument is not null && !SubtitleValidator.Validate(cachedDocument,chunk.EndMs+1000-chunk.DecodeStartMs).HasErrors)document=cachedDocument;
            else if (stt.Mode == SttMode.Local) document = await local.TranscribeAsync(stt,audio,options.SourceLanguage,ct);
            else
            {
                decimal maximum = (chunk.EndMs-chunk.DecodeStartMs+1000)/60000m * options.Price!.AudioPerMinute;
                var cues = await gate.ExecuteAsync(job,stt.Model,"transcription",step,maximum,t => ai.TranscribeAsync(options,audio,t),_ => maximum,ct,()=>boundary($"Transcribe:{chunk.Index+1}"));
                document = new(Guid.NewGuid(),options.SourceLanguage,cues);
            }
            if (document.Cues.Count == 0 || document.Cues.All(c => string.IsNullOrWhiteSpace(c.SourceText))) throw new AppException("NoSpeech","발화를 감지하지 못했다. 빈 자막을 완료로 저장하지 않는다.");
            await artifacts.WriteJsonAsync(job.Id,relative,document,ct);
            if(cache is not null)await cache.WriteAsync("stt",cacheKey,document,ct);
            await artifacts.CheckpointAsync(job.Id,step,signature,[Path.Combine(workspace,relative)],ct);
            results.Add((chunk,document.Cues));
        }
        return new(Guid.NewGuid(),options.SourceLanguage,SegmentMerger.Merge(results,probe.DurationMs));
    }
}
