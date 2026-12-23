using System.Text.RegularExpressions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;

namespace CueBridge.Domain.Media;
public record SubtitleTrack(string Id, string Language, bool Manual, bool PlatformTranslated = false) { public override string ToString() => $"{Language} · {(Manual ? "수동" : "자동")}{(PlatformTranslated ? " · 플랫폼 번역" : "")}"; }
public record MediaFormat(string Id, string Extension, string? VideoCodec, string? AudioCodec, int Height, long? Bytes, bool Hls = false)
{
    public bool HasVideo => !string.IsNullOrEmpty(VideoCodec) && VideoCodec != "none";
    public bool HasAudio => !string.IsNullOrEmpty(AudioCodec) && AudioCodec != "none";
    public override string ToString() => $"{Id} · {Height}p · {Extension} · {VideoCodec}/{AudioCodec}{(Hls ? " · HLS" : "")}";
}
public record PostMedia(int Index, string Kind, string Url, string Extension);
public record MediaMetadata(SourceVideo Source, string Title, long DurationMs, IReadOnlyList<SubtitleTrack> Tracks, IReadOnlyList<MediaFormat> Formats, IReadOnlyList<PostMedia>? Attachments = null);
public static partial class VideoUrl
{
    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")] private static partial Regex IdPattern();
    public static SourceVideo Parse(string input)
    {
        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http") || u.UserInfo.Length != 0 || !u.IsDefaultPort)
            throw Errors.Selection("YouTube 영상 또는 X 게시물 링크가 필요하다.");
        var host = u.IdnHost.ToLowerInvariant();
        if (host is "x.com" or "www.x.com" or "twitter.com" or "www.twitter.com" or "mobile.twitter.com" or "m.twitter.com")
        {
            var match = Regex.Match(u.AbsolutePath, @"^/(?:[A-Za-z0-9_]{1,15}/status|i/web/status|statuses)/([1-9][0-9]{0,19})(?:/(?:photo|video)/[1-4])?/?$");
            if (!match.Success) throw Errors.Selection("X 단일 게시물 링크가 필요하다. 프로필·검색 링크는 지원하지 않는다.");
            string postId = match.Groups[1].Value;
            return new("x-" + postId, $"https://x.com/i/web/status/{postId}");
        }
        if (host is not ("www.youtube.com" or "youtube.com" or "m.youtube.com" or "youtu.be")) throw Errors.Selection("허용되지 않은 호스트다.");
        string? id = host == "youtu.be" ? u.AbsolutePath.Trim('/') : u.AbsolutePath == "/watch" ?
            u.Query.TrimStart('?').Split('&').Where(x => x.StartsWith("v=", StringComparison.Ordinal)).Select(x => Uri.UnescapeDataString(x[2..])).SingleOrDefault() : null;
        if (id is null || !IdPattern().IsMatch(id)) throw Errors.Selection("영상 ID가 올바르지 않다. 재생목록·채널 링크는 지원하지 않는다.");
        return new(id, $"https://www.youtube.com/watch?v={id}");
    }
}
public static class MediaSelectionResolver
{
    public static (MediaFormat Video, MediaFormat? Audio) Video(MediaMetadata meta, VideoOptions options)
    {
        if (options.StartSeconds is int start && meta.DurationMs > 0 && start * 1000L >= meta.DurationMs) throw Errors.Selection("구간 시작이 영상 길이보다 뒤다.");
        var videos = meta.Formats.Where(f => f.HasVideo);
        // 구간만 받을 때 ffmpeg는 일반(DASH) 스트림의 중간 지점을 사실상 읽지 못하므로 HLS만 고른다.
        if (options.HasSection) videos = videos.Where(f => f.Hls);
        if(!options.AllowTranscode&&options.Container=="mp4")videos=videos.Where(f=>f.VideoCodec!.StartsWith("avc",StringComparison.Ordinal)||f.VideoCodec.StartsWith("h264",StringComparison.Ordinal));
        if(!options.AllowTranscode&&options.Container=="webm")videos=videos.Where(f=>f.VideoCodec!.StartsWith("vp",StringComparison.Ordinal)||f.VideoCodec.StartsWith("av01",StringComparison.Ordinal)||f.VideoCodec=="av1");
        if (options.VideoFormat is not null) videos = videos.Where(f => f.Id == options.VideoFormat);
        if (options.Height is int height)
        {
            videos = options.MissingQuality == MissingQualityPolicy.BestBelow ? videos.Where(f => f.Height <= height) : videos.Where(f => f.Height == height);
        }
        var video = videos.OrderByDescending(f => f.Height).ThenByDescending(f => f.Bytes).FirstOrDefault() ?? throw Errors.Selection(options.HasSection ? "구간 다운로드용 HLS 영상 스트림에 요청한 품질이 없다. 품질을 바꾸거나 구간을 비워야 한다." : "요청한 영상 품질이 없다. 실제 후보를 선택해야 한다.");
        var audio = video.HasAudio ? null : Audio(meta, options.AudioFormat, options.HasSection);
        string? audioCodec=audio?.AudioCodec??video.AudioCodec;
        if (options.Container == "mp4" && !options.AllowTranscode && !(video.VideoCodec!.StartsWith("avc", StringComparison.Ordinal) || video.VideoCodec.StartsWith("h264", StringComparison.Ordinal)))
            throw Errors.Selection("MP4 호환 영상 코덱이 아니다. MKV 또는 명시 변환을 선택해야 한다.");
        if(options.Container=="mp4" && !options.AllowTranscode && !(audioCodec?.StartsWith("mp4a",StringComparison.Ordinal)==true || audioCodec=="aac"))throw Errors.Selection("MP4 호환 AAC 음성이 아니다. MKV를 선택해야 한다.");
        if(options.HasSection && options.Container=="webm" && !options.AllowTranscode && audioCodec is not ("opus" or "vorbis")) throw Errors.Selection("구간 다운로드의 음성은 AAC라 WebM에 담으려면 재인코딩 허용이 필요하다. MKV를 선택해야 한다.");
        if(options.Container=="webm" && !options.AllowTranscode && !(video.VideoCodec!.StartsWith("vp",StringComparison.Ordinal)||video.VideoCodec.StartsWith("av01",StringComparison.Ordinal)||video.VideoCodec=="av1"))throw Errors.Selection("WebM에 맞는 VP8/VP9/AV1 스트림을 선택해야 한다.");
        return (video, audio);
    }
    public static MediaFormat Audio(MediaMetadata meta, string? id = null, bool hls = false)
    {
        var audios = meta.Formats.Where(f => !f.HasVideo && f.HasAudio && f.Hls == hls && (id is null || f.Id == id));
        // HLS는 크기 정보가 없고 yt-dlp가 낮은 품질부터 나열하므로 마지막이 가장 좋다.
        return (hls ? audios.LastOrDefault() : audios.OrderByDescending(f => f.Bytes).FirstOrDefault()) ?? throw Errors.Selection("선택한 오디오 전용 스트림이 없다.");
    }
}
