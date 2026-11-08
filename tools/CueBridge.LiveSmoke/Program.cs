using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Tools;
using CueBridge.Infrastructure.Media;
using CueBridge.Infrastructure.YouTube;

if(args.Length<2)throw new ArgumentException("Usage: authorized YouTube/X URL absolute-profile [--full-media]");
var source=VideoUrl.Parse(args[0]);var paths=new AppPaths(args[1]);var runner=new ProcessRunner();var tools=new ToolRegistry(runner);var yt=new YtDlpAdapter(runner,tools);var files=new ArtifactStore(paths);var media=new FfmpegAdapter(runner,tools);
if(args.Length>5)tools.SetPath("yt-dlp",args[5]);
using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));var ct=timeout.Token;
if (source.VideoId.StartsWith("x-",StringComparison.Ordinal))
{
    using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false });
    var x = new XMediaAdapter(http);
    var post = await x.InspectAsync(source,ct);
    Console.WriteLine($"X metadata: {source.VideoId}, attachments={post.Attachments!.Count}");
    var saved = new List<object>();
    if (args.Contains("--full-media"))
        foreach (var item in post.Attachments)
        {
            string path = await x.DownloadAsync(item,Path.Combine(paths.Data,"media"),ct);
            if (item.Kind != "photo" && !(await media.ProbeAsync(path,ct)).Video) throw new Exception("X video stream missing");
            saved.Add(new { item.Index,item.Kind,Size=new FileInfo(path).Length,Hash=await files.HashAsync(path,ct) });
        }
    Directory.CreateDirectory(paths.Data);
    await File.WriteAllTextAsync(Path.Combine(paths.Data,"live-smoke.json"),JsonSerializer.Serialize(new { source.VideoId,Attachments=post.Attachments.Count,Outputs=saved },new JsonSerializerOptions { WriteIndented=true }),ct);
    Console.WriteLine("PASS " + paths.Data);
    return;
}
var meta=await yt.InspectAsync(source,default);Console.WriteLine($"Metadata: {meta.Source.VideoId} {meta.DurationMs/1000}s tracks={meta.Tracks.Count} formats={meta.Formats.Count}");
var track=meta.Tracks.First(t=>t.Manual&&!t.PlatformTranslated);string raw=await yt.DownloadTrackAsync(source,track,Path.Combine(paths.Data,"input"),default);var document=SubtitleNormalizer.Normalize(SubtitleParser.Parse(SubtitleParser.Decode(await File.ReadAllBytesAsync(raw)),track.Language)).Document;var report=SubtitleValidator.Validate(document,meta.DurationMs);
Directory.CreateDirectory(Path.Combine(paths.Data,"output"));var outputs=new List<object>();
foreach(bool vtt in new[]{false,true}){string path=Path.Combine(paths.Data,"output","existing."+(vtt?"vtt":"srt"));await File.WriteAllTextAsync(path,SubtitleWriter.Write(document,vtt));outputs.Add(new{Name=Path.GetFileName(path),Hash=await files.HashAsync(path,default),Size=new FileInfo(path).Length});}
Console.WriteLine($"Existing subtitles: {document.Cues.Count} cues, errors={report.Issues.Count(i=>i.Severity==Severity.Error)}, no media downloaded");
if(args.Contains("--full-media"))
{
    string video=await yt.DownloadVideoAsync(meta,new(144,"mkv",MissingQualityPolicy.BestBelow),Path.Combine(paths.Data,"video"),ct);var vp=await media.ProbeAsync(video,ct);if(!vp.Video||!vp.Audio)throw new Exception("Video streams");outputs.Add(new{Video=vp,Hash=await files.HashAsync(video,ct)});Console.WriteLine("Full video PASS");
    string audio=await yt.DownloadAudioAsync(meta,new(),Path.Combine(paths.Data,"audio"),ct);var ap=await media.ProbeAsync(audio,ct);if(ap.Video||!ap.Audio)throw new Exception("Audio-only stream");outputs.Add(new{Audio=ap,Hash=await files.HashAsync(audio,ct)});Console.WriteLine("Full audio PASS");
    if(args.Length>=5)
    {
        string wav=await media.ExtractAsync(video,Path.Combine(paths.Data,"stt","speech.wav"),ct,15000,30000);
        var stt=new CueBridge.Infrastructure.Stt.WhisperCppAdapter(runner,files);string hash=await files.HashAsync(args[4],ct);
        var transcribed=await stt.TranscribeAsync(new(SttMode.Local,args[4],hash,args[3]),wav,"en",ct);if(SubtitleValidator.Validate(transcribed,30000).HasErrors)throw new Exception("STT times");
        string srt=Path.Combine(paths.Data,"output","new-transcription.15-45s.srt");await File.WriteAllTextAsync(srt,SubtitleWriter.Write(transcribed,false),ct);outputs.Add(new{SttCues=transcribed.Cues.Count,Hash=await files.HashAsync(srt,ct),Segment="15-45s",DurationMs=30000});Console.WriteLine("Local STT 30 seconds PASS");
    }
}
await File.WriteAllTextAsync(Path.Combine(paths.Data,"live-smoke.json"),JsonSerializer.Serialize(new{VideoId=source.VideoId,DurationMs=meta.DurationMs,Tracks=meta.Tracks.Count,Cues=document.Cues.Count,Validation=report.Summary,Outputs=outputs,FullMedia=args.Contains("--full-media"),AiCalls=0},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("PASS "+paths.Data);
