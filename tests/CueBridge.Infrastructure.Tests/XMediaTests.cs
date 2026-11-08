using System.Net;
using System.Net.Http.Headers;
using CueBridge.Domain.Common;
using CueBridge.Domain.Media;
using CueBridge.Infrastructure.Media;

namespace CueBridge.Infrastructure.Tests;

public sealed class XMediaTests
{
    public const string MixedPost = """
        {"id_str":"1234567890123456789","text":"사진과 영상","mediaDetails":[
          {"type":"photo","media_url_https":"https://pbs.twimg.com/media/photo.jpg"},
          {"type":"video","media_url_https":"https://pbs.twimg.com/thumb.jpg","video_info":{"variants":[
            {"content_type":"application/x-mpegURL","url":"https://video.twimg.com/playlist.m3u8"},
            {"content_type":"video/mp4","bitrate":256000,"url":"https://video.twimg.com/low.mp4"},
            {"content_type":"video/mp4","bitrate":2176000,"url":"https://video.twimg.com/high.mp4"}]}},
          {"type":"animated_gif","video_info":{"variants":[{"content_type":"video/mp4","url":"https://video.twimg.com/gif.mp4"}]}},
          {"type":"photo","media_url_https":"https://pbs.twimg.com/media/second.png"}
        ],"quoted_tweet":{"mediaDetails":[{"type":"photo","media_url_https":"https://pbs.twimg.com/media/quoted.jpg"}]}}
        """;
    [Fact] public void ExtractsOnlyPostAttachmentsAndBestMp4()
    {
        var meta = XMediaAdapter.ParseMetadata(VideoUrl.Parse("https://x.com/user/status/1234567890123456789"),MixedPost);
        Assert.Equal("사진과 영상",meta.Title);
        Assert.Equal(4,meta.Attachments!.Count);
        Assert.Equal("https://pbs.twimg.com/media/photo.jpg?format=jpg&name=orig",meta.Attachments[0].Url);
        Assert.Equal("https://video.twimg.com/high.mp4",meta.Attachments[1].Url);
        Assert.Equal("animated_gif",meta.Attachments[2].Kind);
        Assert.Equal(4,meta.Attachments[3].Index);
    }
    [Theory] [InlineData("{}")]
    [InlineData("{\"mediaDetails\":[]}")]
    public void MissingMediaHasActionableError(string json) => Assert.Throws<AppException>(()=>XMediaAdapter.ParseMetadata(VideoUrl.Parse("https://x.com/user/status/123"),json));

    [Theory] [InlineData("https://evil.test/photo.jpg")]
    [InlineData("http://pbs.twimg.com/photo.jpg")]
    [InlineData("https://pbs.twimg.com.evil.test/photo.jpg")]
    public void RejectsUnexpectedMediaHosts(string url) => Assert.Throws<AppException>(()=>XMediaAdapter.ParseMetadata(VideoUrl.Parse("https://x.com/user/status/123"),MixedPost.Replace("https://pbs.twimg.com/media/photo.jpg",url)));

    [Fact] public async Task DownloadsAtomicallyAndRejectsHtmlAndRedirects()
    {
        string dir=Path.Combine(Path.GetTempPath(),"CueBridge-x-tests",Guid.NewGuid().ToString("N"));
        try
        {
            using var handler = new Handler(); using var http = new HttpClient(handler); var adapter = new XMediaAdapter(http);
            var item = new PostMedia(1,"photo","https://pbs.twimg.com/media/test.jpg","jpg");
            string path=await adapter.DownloadAsync(item,dir,default);
            Assert.Equal(new byte[]{1,2,3},await File.ReadAllBytesAsync(path)); Assert.Empty(Directory.GetFiles(dir,"*.part"));
            handler.Mime="text/html";
            await Assert.ThrowsAsync<AppException>(()=>adapter.DownloadAsync(item,dir,default));
            Assert.Equal(new byte[]{1,2,3},await File.ReadAllBytesAsync(path)); Assert.Empty(Directory.GetFiles(dir,"*.part"));
            handler.Status=HttpStatusCode.Found;
            await Assert.ThrowsAsync<AppException>(()=>adapter.DownloadAsync(item,dir,default));
            handler.Status=HttpStatusCode.TooManyRequests;
            var error=await Assert.ThrowsAsync<AppException>(()=>adapter.InspectAsync(VideoUrl.Parse("https://x.com/user/status/123"),default));
            Assert.True(error.Retryable); Assert.Equal("RateLimited",error.Code);
            using var cancel = new CancellationTokenSource(); cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>adapter.DownloadAsync(item,dir,cancel.Token));
            Assert.Empty(Directory.GetFiles(dir,"*.part"));
        }
        finally { if(Directory.Exists(dir))Directory.Delete(dir,true); }
    }
    private sealed class Handler : HttpMessageHandler
    {
        public string Mime="image/jpeg";
        public HttpStatusCode Status=HttpStatusCode.OK;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var response=new HttpResponseMessage(Status){Content=new ByteArrayContent([1,2,3])};
            response.Content.Headers.ContentType=new MediaTypeHeaderValue(Mime);
            return Task.FromResult(response);
        }
    }
}
