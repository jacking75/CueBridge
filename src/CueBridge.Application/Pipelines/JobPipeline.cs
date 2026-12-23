using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Application.Translation;
using CueBridge.Application.Transcription;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
namespace CueBridge.Application.Pipelines;
public sealed class JobPipeline(IMetadataSource metadata, ISubtitleSource subtitles, IMediaDownloader download,
    IMediaProcessor media, IArtifactStore artifacts, IOutputCommitter output, TranslationService translation, TranscriptionService transcription, IExecutionPreflight? preflight=null, IPostMediaDownloader? postDownload=null) : IJobPipeline
{
    public async Task<PipelineResult> RunAsync(Job job, Func<string,Task> boundary, CancellationToken ct)
    {
        var snapshot = job.Snapshot; snapshot.Validate(); string root = artifacts.Workspace(job.Id);
        await boundary("Preflight");
        if(preflight is not null)await preflight.CheckAsync(job,ct);
        var meta = await metadata.InspectAsync(snapshot.Source,ct);
        Directory.CreateDirectory(snapshot.Output.Directory);
        var drive = new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(snapshot.Output.Directory)! : snapshot.Output.Directory);
        long estimated = Math.Max(128*1024*1024,meta.Formats.Where(f => f.Bytes.HasValue).Select(f => f.Bytes!.Value).DefaultIfEmpty(0).Max() * 2);
        if (drive.IsReady && drive.AvailableFreeSpace < estimated) throw new AppException("DiskFull","출력 드라이브의 여유 공간이 부족하다.");
        var outputs = new List<string>(); bool warnings = false;
        string name = FileStem(job.Title,meta.Source.VideoId);
        async Task Commit(string file, string filename)
        {
            await boundary("Commit"); string? target = await output.CommitAsync(job.Id,file,filename,snapshot.Output,ct);
            if (target is null) warnings = true; else outputs.Add(target);
            await artifacts.WriteJsonAsync(job.Id,"outputs.json",outputs,ct);
        }
        if (snapshot.Options is XMediaOptions postOptions)
        {
            var attachments = (meta.Attachments ?? []).Where(a => a.Kind == "photo" ? postOptions.Images : postOptions.Videos).ToArray();
            if (attachments.Length == 0) throw Errors.Selection("게시물에 선택한 종류의 다운로드 가능한 미디어가 없다.");
            foreach (var attachment in attachments)
            {
                await boundary("DownloadPostMedia");
                string file = await ReuseFileAsync(job, $"post-{attachment.Index}", snapshot.Hash,
                    () => (postDownload ?? throw new AppException("ToolMissing", "X 미디어 다운로더가 없다.")).DownloadAsync(attachment, Path.Combine(root,"media"),ct), ct);
                if (attachment.Kind != "photo")
                {
                    await boundary("ProbeVideo");
                    if (!(await media.ProbeAsync(file,ct)).Video) throw new AppException("MediaInvalid", "다운로드한 X 동영상에 영상 스트림이 없다.");
                }
                await Commit(file, $"{name}-{attachment.Index:00}.{attachment.Extension}");
            }
        }
        else if (snapshot.Options is VideoOptions videoOptions)
        {
            await boundary("DownloadVideo");
            string video = await ReuseFileAsync(job,"video",snapshot.Hash,() => download.DownloadVideoAsync(meta,videoOptions,Path.Combine(root,"media"),ct),ct);
            await boundary("ProbeVideo"); var probe = await media.ProbeAsync(video,ct);
            if (!probe.Video || !probe.Audio) throw new AppException("MediaInvalid","영상·음성 스트림이 모두 필요하다.");
            var selected=MediaSelectionResolver.Video(meta,videoOptions);
            if(probe.Height!=selected.Video.Height)throw new AppException("MediaInvalid","최종 영상 해상도가 선택한 스트림과 다르다.");
            warnings |= DurationWarning(videoOptions.ExpectedLengthMs(meta.DurationMs),probe); await Commit(video,name + Path.GetExtension(video));
        }
        else if (snapshot.Options is AudioOptions audioOptions)
        {
            await boundary("DownloadAudio");
            string audio = await ReuseFileAsync(job,"audio",snapshot.Hash,() => download.DownloadAudioAsync(meta,audioOptions,Path.Combine(root,"audio"),ct),ct);
            await boundary("ConvertAudio"); audio = await media.ConvertAudioAsync(audio,audioOptions,Path.Combine(root,"audio","converted." + audioOptions.Format),ct);
            await boundary("ProbeAudio"); var probe = await media.ProbeAsync(audio,ct);
            if (!probe.Audio || probe.Video) throw new AppException("MediaInvalid","오디오 전용 출력에 영상이 있거나 음성이 없다.");
            warnings |= DurationWarning(meta.DurationMs,probe); await Commit(audio,name + Path.GetExtension(audio));
        }
        else
        {
            var options = (SubtitleOptions)snapshot.Options;
            SubtitleDocument source;
            if (options.Route == SubtitleRoute.ExistingTrack)
            {
                var track = meta.Tracks.FirstOrDefault(t => t.Id == options.TrackId) ?? throw Errors.Selection("선택한 자막 트랙이 사라졌다. 명시적으로 다시 선택해야 한다.");
                if (track.Language != options.SourceLanguage) throw Errors.Selection("트랙 언어와 지정한 원본 언어가 다르다.");
                await boundary("DownloadTrack");
                string raw = await ReuseFileAsync(job,"track",$"v1|{track.Id}|{meta.Source.VideoId}",() => subtitles.DownloadTrackAsync(meta.Source,track,Path.Combine(root,"input"),ct),ct);
                await boundary("Parse");
                source = SubtitleParser.Parse(SubtitleParser.Decode(await File.ReadAllBytesAsync(raw,ct)),options.SourceLanguage);
                var normalized = SubtitleNormalizer.Normalize(source); source = normalized.Document;
                await artifacts.WriteJsonAsync(job.Id,"normalized/changes.json",normalized.Changes,ct);
            }
            else
            {
                await boundary("DownloadVideo");
                var selected = new VideoOptions(Container:"mkv",MissingQuality:MissingQualityPolicy.BestBelow,Height:480);
                string video = await ReuseFileAsync(job,"video",$"stt-video-v1|{meta.Source.VideoId}",() => download.DownloadVideoAsync(meta,selected,Path.Combine(root,"media"),ct),ct);
                await boundary("ProbeVideo");
                source = await transcription.TranscribeAsync(job,video,boundary,ct);
                if (options.KeepMedia) await Commit(video,name + Path.GetExtension(video));
            }
            await artifacts.WriteJsonAsync(job.Id,"documents/source.json",source,ct);
            var document = await translation.TranslateAsync(job,source,boundary,ct);
            await artifacts.WriteJsonAsync(job.Id,"documents/current.json",document,ct);
            await boundary("Validate"); var report = SubtitleValidator.Validate(document with{Language=options.NeedsTranslation?options.TargetLanguage:options.SourceLanguage},meta.DurationMs > 0 ? meta.DurationMs : null,options.NeedsTranslation);
            if(options.Bilingual&&options.NeedsTranslation)
            {
                var bilingualDoc=document with{Language=options.TargetLanguage,Cues=document.Cues.Select(c=>c with{SourceText=c.SourceText+"\n"+c.TranslatedText,TranslatedText=null}).ToArray()};
                var bilingual=SubtitleValidator.Validate(bilingualDoc,meta.DurationMs>0?meta.DurationMs:null);
                report=report with{Issues=report.Issues.Concat(bilingual.Issues.Where(i=>i.Rule.StartsWith("SUB-READ",StringComparison.Ordinal)).Select(i=>i with{Message="이중 언어 출력: "+i.Message})).ToArray()};
            }
            await artifacts.WriteJsonAsync(job.Id,"validation/report.json",report,ct);
            if (report.HasErrors) throw new AppException("SubtitleValidation","자막 오류를 검토·교정해야 한다. 원본과 draft는 보존했다.");
            warnings |= report.Issues.Any(i => i.Severity == Severity.Warning);
            await boundary("Export");
            foreach (bool vtt in new[] { false,true }.Where(v => v ? options.Vtt : options.Srt))
            {
                string ext = vtt ? "vtt" : "srt";
                var variants = new List<(string Suffix,bool Translate,bool Bilingual)>();
                if (options.KeepOriginal || !options.NeedsTranslation) variants.Add((options.SourceLanguage,false,false));
                if (options.NeedsTranslation) variants.Add((options.TargetLanguage,true,false));
                if (options.Bilingual && options.NeedsTranslation) variants.Add(($"{options.SourceLanguage}-{options.TargetLanguage}.bilingual",false,true));
                foreach (var variant in variants)
                {
                    string text = SubtitleWriter.Write(document,vtt,variant.Translate,variant.Bilingual);
                    string relative = $"export/{variant.Suffix}.{ext}", file = Path.Combine(root,relative); Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    await File.WriteAllTextAsync(file,text,SubtitleParser.StrictUtf8,ct);
                    await Commit(file,$"{name}.{variant.Suffix}.{ext}");
                }
            }
        }
        await artifacts.WriteJsonAsync(job.Id,"outputs.json",outputs,ct);
        return new(outputs,warnings);
    }
    private static bool DurationWarning(long expectedMs, MediaProbe probe) => expectedMs > 0 && Math.Abs(expectedMs-probe.DurationMs)>Math.Max(1000,expectedMs/100);
    private async Task<string> ReuseFileAsync(Job job, string step, string signature, Func<Task<string>> create, CancellationToken ct)
    {
        string relative=$"checkpoints/{step}-file.json";
        if (await artifacts.CheckpointValidAsync(job.Id,step,signature,ct))
        { var existing = await artifacts.ReadJsonAsync<string>(job.Id,relative,ct); if (existing is not null && File.Exists(existing)) return existing; }
        string file = await create(); await artifacts.WriteJsonAsync(job.Id,relative,file,ct);
        await artifacts.CheckpointAsync(job.Id,step,signature,[file,Path.Combine(artifacts.Workspace(job.Id),relative)],ct); return file;
    }
    public static string FileStem(string title, string id)
    {
        string safe = new(title.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray());
        safe = safe.Trim().TrimEnd('.',' '); if (safe.Length > 80) safe=safe[..80]; return $"{safe} [{id}]";
    }
}
