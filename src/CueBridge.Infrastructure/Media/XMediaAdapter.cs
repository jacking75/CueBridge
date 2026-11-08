using System.Globalization;
using System.Net;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Infrastructure.YouTube;

namespace CueBridge.Infrastructure.Media;

// X's public embed endpoint exposes photos and direct MP4 variants without account credentials.
public sealed class XMediaAdapter(HttpClient http) : IMetadataSource, IPostMediaDownloader
{
    public async Task<MediaMetadata> InspectAsync(SourceVideo source, CancellationToken ct)
    {
        var canonical = VideoUrl.Parse(source.CanonicalUrl);
        if (!canonical.VideoId.StartsWith("x-", StringComparison.Ordinal)) throw Errors.Selection("X 게시물 링크가 필요하다.");
        string id = canonical.VideoId[2..];
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://cdn.syndication.twimg.com/tweet-result?id={id}&lang=en&token={Token(id)}");
        request.Headers.UserAgent.ParseAdd("Googlebot");
        using var response = await http.SendAsync(request, ct);
        RequireSuccess(response);
        return ParseMetadata(canonical, await response.Content.ReadAsStringAsync(ct));
    }

    private static string Token(string id)
    {
        // Same public embed token formula used by the X widget: ((Number(id)/1e15)*PI).toString(36).
        const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        double number = double.Parse(id, CultureInfo.InvariantCulture) / 1e15 * Math.PI;
        long whole = (long)number;
        string token = "";
        do { token = digits[(int)(whole % 36)] + token; whole /= 36; } while (whole > 0);
        double fraction = number - Math.Floor(number);
        for (int i = 0; i < 10 && fraction > 0; i++)
        {
            fraction *= 36; int digit = (int)fraction; token += digits[digit]; fraction -= digit;
        }
        return token.Replace("0", "", StringComparison.Ordinal);
    }

    public static MediaMetadata ParseMetadata(SourceVideo source, string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("mediaDetails", out var details) || details.ValueKind != JsonValueKind.Array || details.GetArrayLength() == 0)
            throw Errors.Selection("공개 게시물의 첨부 미디어를 조회할 수 없다. 삭제·비공개·로그인 제한 또는 미디어 없는 게시물인지 확인해야 한다.");
        var attachments = new List<PostMedia>();
        int index = 0;
        foreach (var item in details.EnumerateArray())
        {
            index++;
            string? type = item.GetProperty("type").GetString();
            if (type == "photo")
            {
                var url = MediaUri(item.GetProperty("media_url_https").GetString()!, true);
                string ext = Path.GetExtension(url.AbsolutePath).TrimStart('.').ToLowerInvariant();
                if (ext is not ("jpg" or "jpeg" or "png" or "webp")) throw Errors.Selection("지원하지 않는 X 이미지 형식이다.");
                var original = new UriBuilder(url) { Query = $"format={ext}&name=orig" };
                attachments.Add(new(index,"photo",original.Uri.AbsoluteUri,ext));
            }
            else if (type is "video" or "animated_gif")
            {
                var variants = item.GetProperty("video_info").GetProperty("variants").EnumerateArray()
                    .Where(v => v.TryGetProperty("content_type", out var mime) && mime.GetString() == "video/mp4")
                    .OrderByDescending(v => v.TryGetProperty("bitrate",out var rate) ? rate.GetInt64() : 0).ToArray();
                if (variants.Length == 0) throw Errors.Selection("X 게시물에 직접 저장할 수 있는 MP4가 없다.");
                string url = MediaUri(variants[0].GetProperty("url").GetString()!,false).AbsoluteUri;
                attachments.Add(new(index,type,url,"mp4"));
            }
            else throw Errors.Selection("지원하지 않는 X 첨부 미디어 종류다.");
        }
        string title = root.TryGetProperty("text", out var text) ? text.GetString() ?? source.VideoId : source.VideoId;
        return new(source,title,0,[],[],attachments);
    }

    private static Uri MediaUri(string url, bool image)
    {
        if (!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            uri.IdnHost != (image ? "pbs.twimg.com" : "video.twimg.com"))
            throw Errors.Selection("X 미디어 주소가 올바르지 않다.");
        return uri;
    }

    public async Task<string> DownloadAsync(PostMedia attachment, string workspace, CancellationToken ct)
    {
        var uri = MediaUri(attachment.Url, attachment.Kind == "photo");
        if (attachment.Index < 1 || attachment.Extension is not ("jpg" or "jpeg" or "png" or "webp" or "mp4")) throw Errors.Selection("X 미디어 파일 정보가 올바르지 않다.");
        Directory.CreateDirectory(workspace);
        string target = Path.Combine(workspace,$"post-{attachment.Index:00}.{attachment.Extension}");
        string partial = target + ".part";
        try
        {
            using var response = await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct);
            RequireSuccess(response);
            string? mime = response.Content.Headers.ContentType?.MediaType;
            if (attachment.Kind == "photo" ? mime?.StartsWith("image/",StringComparison.Ordinal) != true : mime != "video/mp4")
                throw new AppException("MediaInvalid","X가 요청한 이미지·동영상 대신 다른 콘텐츠를 반환했다.");
            await using (var file = new FileStream(partial,FileMode.Create,FileAccess.Write,FileShare.None,81920,true))
            {
                await response.Content.CopyToAsync(file,ct);
                if (file.Length == 0 || response.Content.Headers.ContentLength is long length && file.Length != length)
                    throw new AppException("MediaInvalid","X 미디어 파일이 비어 있거나 전송이 완료되지 않았다.");
            }
            File.Move(partial,target,true);
            return target;
        }
        finally { if (File.Exists(partial)) File.Delete(partial); }
    }

    private static void RequireSuccess(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests) throw new AppException("RateLimited","X 요청이 너무 많다. 잠시 후 재시도해야 한다.",true,TimeSpan.FromMinutes(1));
        if (!response.IsSuccessStatusCode) throw new AppException("XUnavailable","X 미디어에 접근할 수 없다. 게시물 공개 여부와 네트워크를 확인해야 한다.");
    }
}

public sealed class PlatformMetadataSource(YtDlpAdapter youtube, XMediaAdapter x) : IMetadataSource
{
    public Task<MediaMetadata> InspectAsync(SourceVideo source, CancellationToken ct) =>
        VideoUrl.Parse(source.CanonicalUrl).VideoId.StartsWith("x-",StringComparison.Ordinal) ? x.InspectAsync(source,ct) : youtube.InspectAsync(source,ct);
}
