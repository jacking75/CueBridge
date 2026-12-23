using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Tools;

namespace CueBridge.Infrastructure.YouTube;
public sealed class YtDlpAdapter(ProcessRunner runner, ToolRegistry tools, YtDlpUpdater? updater = null) : IMetadataSource, ISubtitleSource, IMediaDownloader
{
    private static readonly string[] Common = ["--ignore-config", "--no-playlist", "--no-overwrites", "--retries", "0", "--fragment-retries", "0", "--no-warnings", "--no-progress", "--encoding", "utf-8"];
    private async Task<ProcessResult> RunAsync(IEnumerable<string> args, SourceVideo source, string? workspace, CancellationToken ct)
    {
        _ = VideoUrl.Parse(source.CanonicalUrl);
        string[] runtime=[];try{runtime=["--js-runtimes","node:"+tools.Resolve("node")];}catch(AppException){/* yt-dlp can still use its default Deno resolver; diagnostics reports runtime absence. */}
        string[] arguments = [..Common,..runtime, ..args, "--", source.CanonicalUrl];
        var result = await runner.RunAsync(tools.Resolve("yt-dlp"), arguments, workspace,TimeSpan.FromMinutes(45),ct);
        // 구버전 yt-dlp로 추출이 실패한 경우 최신 릴리스가 있으면 자동 설치 후 한 번만 재시도한다.
        if(result.ExitCode!=0&&updater is not null&&YtDlpUpdater.LooksOutdated(result.Error)&&await updater.TryUpdateAsync(ct))
        {
            result = await runner.RunAsync(tools.Resolve("yt-dlp"), arguments, workspace,TimeSpan.FromMinutes(45),ct);
        }
        if(result.ExitCode!=0&&result.Error.Contains("403",StringComparison.Ordinal))throw new AppException("AccessDenied","영상 접근이 거부되었다. 콘텐츠 권한과 yt-dlp·JS runtime/EJS 버전을 확인해야 한다. 도구 설정에서 검증된 고정 버전을 선택할 수 있다. 제한 우회나 쿠키 추출은 하지 않는다.");
        ProcessRunner.RequireSuccess(result); return result;
    }
    public async Task<MediaMetadata> InspectAsync(SourceVideo source, CancellationToken ct)
    {
        var result = await RunAsync(["--dump-single-json","--skip-download"],source,null,ct);
        return ParseMetadata(source,result.Output);
    }
    public static MediaMetadata ParseMetadata(SourceVideo source, string json)
    {
        using var document = JsonDocument.Parse(json); var root = document.RootElement;
        if (root.TryGetProperty("is_live",out var live) && live.ValueKind == JsonValueKind.True || root.TryGetProperty("live_status",out var ls) && ls.GetString() is "is_live" or "is_upcoming") throw Errors.Selection("실시간·예정 방송은 지원하지 않는다.");
        if (root.TryGetProperty("availability",out var availability) && availability.GetString() is "private" or "premium_only" or "subscriber_only" or "needs_auth") throw Errors.Selection("접근 제한 콘텐츠는 지원하지 않는다.");
        var tracks = new List<SubtitleTrack>();
        foreach (var (key,manual) in new[] { ("subtitles",true),("automatic_captions",false) })
            if (root.TryGetProperty(key,out var trackMap)) foreach (var entry in trackMap.EnumerateObject())
            {
                bool translated = entry.Value.EnumerateArray().Any(x => x.TryGetProperty("url",out var url) && (url.GetString() ?? "").Contains("tlang=",StringComparison.Ordinal));
                if (entry.Value.EnumerateArray().Any(x => x.TryGetProperty("ext",out var ext) && ext.GetString() is "vtt" or "srt")) tracks.Add(new((manual ? "manual:" : "auto:") + entry.Name,entry.Name,manual,translated));
            }
        var formats = new List<MediaFormat>();
        if (root.TryGetProperty("formats",out var fmts)) foreach (var f in fmts.EnumerateArray())
        {
            static string? Str(JsonElement e,string name) => e.TryGetProperty(name,out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
            string? id = Str(f,"format_id");
            if (id is null || !Regex.IsMatch(id,"^[A-Za-z0-9_-]+$")) continue;
            int height = f.TryGetProperty("height",out var h) && h.ValueKind == JsonValueKind.Number ? (int)h.GetDouble() : 0;
            long? bytes = f.TryGetProperty("filesize",out var b) && b.ValueKind == JsonValueKind.Number ? b.GetInt64() : null;
            bool hls = Str(f,"protocol")?.StartsWith("m3u8",StringComparison.Ordinal) == true;
            // yt-dlp는 YouTube HLS 음성의 코덱을 알려주지 않는다. 이 스트림은 AAC다.
            string? audioCodec = Str(f,"acodec") ?? (hls && Str(f,"vcodec") == "none" ? "mp4a" : null);
            formats.Add(new(id,Str(f,"ext") ?? "bin",Str(f,"vcodec"),audioCodec,height,bytes,hls));
        }
        long duration = root.TryGetProperty("duration",out var d) && d.ValueKind == JsonValueKind.Number ? (long)Math.Round(d.GetDouble() * 1000) : 0;
        return new(source,root.GetProperty("title").GetString() ?? source.VideoId,duration,tracks.OrderBy(t => t.PlatformTranslated).ThenByDescending(t => t.Manual).ToArray(),formats);
    }
    public async Task<string> DownloadTrackAsync(SourceVideo source, SubtitleTrack track, string workspace, CancellationToken ct)
    {
        Directory.CreateDirectory(workspace);
        if (!Regex.IsMatch(track.Language,"^[A-Za-z0-9_-]+$")) throw Errors.Selection("지원하지 않는 자막 언어 태그다.");
        await RunAsync(["--skip-download",track.Manual ? "--write-subs" : "--write-auto-subs","--sub-langs",$"^{Regex.Escape(track.Language)}$","--sub-format","vtt/srt","--paths",workspace,"-o","original.%(ext)s"],source,workspace,ct);
        return Directory.GetFiles(workspace).FirstOrDefault(x => Path.GetExtension(x) is ".vtt" or ".srt") ?? throw new AppException("SubtitleDownloadFailed","선택한 트랙 파일을 받지 못했다. 자막 없음으로 전환하지 않는다.");
    }
    public async Task<string> DownloadVideoAsync(MediaMetadata metadata, VideoOptions options, string workspace, CancellationToken ct)
    {
        var (video,audio) = MediaSelectionResolver.Video(metadata,options); Directory.CreateDirectory(workspace);
        string selector = video.Id + (audio is null ? "" : "+" + audio.Id);
        string? audioCodec=audio?.AudioCodec??video.AudioCodec;
        bool transcode=options.AllowTranscode&&(options.Container=="mp4"&&(!(video.VideoCodec!.StartsWith("avc",StringComparison.Ordinal)||video.VideoCodec.StartsWith("h264",StringComparison.Ordinal))||!(audioCodec=="aac"||audioCodec?.StartsWith("mp4a",StringComparison.Ordinal)==true))||options.Container=="webm"&&(!(video.VideoCodec!.StartsWith("vp",StringComparison.Ordinal)||video.VideoCodec.StartsWith("av01",StringComparison.Ordinal))||audioCodec is not ("opus" or "vorbis")));
        string intermediate=transcode?"mkv":options.Container;
        // 재인코딩 없이 자르므로 시작 지점은 지정 시각 앞의 키프레임이 된다.
        string[] section=options.HasSection?["--download-sections",$"*{options.StartSeconds??0}-{options.EndSeconds?.ToString(CultureInfo.InvariantCulture)??"inf"}"]:[];
        await RunAsync(["--paths",workspace,"--ffmpeg-location",tools.Resolve("ffmpeg"),"-f",selector,"--merge-output-format",intermediate,"--remux-video",intermediate,..section,"-o","source-video.%(ext)s"],metadata.Source,workspace,ct);
        string final=Path.Combine(workspace,"source-video."+options.Container);
        if(transcode)
        {
            string[] codec=options.Container=="mp4"?["-c:v","libx264","-crf","20","-preset","medium","-c:a","aac"]:["-c:v","libvpx-vp9","-crf","30","-b:v","0","-c:a","libopus"];
            var result=await runner.RunAsync(tools.Resolve("ffmpeg"),["-nostdin","-y","-v","error","-i",Path.Combine(workspace,"source-video.mkv"),"-map","0:v:0","-map","0:a:0",..codec,final],workspace,TimeSpan.FromHours(2),ct);ProcessRunner.RequireSuccess(result);
        }
        return File.Exists(final) ? final : throw new AppException("VideoMissing","요청한 컨테이너의 최종 영상 파일이 생성되지 않았다.");
    }
    public async Task<string> DownloadAudioAsync(MediaMetadata metadata, AudioOptions options, string workspace, CancellationToken ct)
    {
        var audio = MediaSelectionResolver.Audio(metadata,options.AudioFormat); Directory.CreateDirectory(workspace);
        await RunAsync(["--paths",workspace,"-f",audio.Id,"-o","source-audio.%(ext)s"],metadata.Source,workspace,ct);
        return Directory.GetFiles(workspace,"source-audio.*").FirstOrDefault(f => !f.EndsWith(".part",StringComparison.Ordinal)) ?? throw new AppException("AudioMissing","오디오 파일이 생성되지 않았다.");
    }
}
