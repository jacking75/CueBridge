using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using CueBridge.Domain.Common;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Tools;

namespace CueBridge.Infrastructure.Tests;

public sealed class YtDlpUpdaterTests
{
    private const string Sha = "f5389d3698ecde4ef06f4e6b1ce0294fe9ac1396228c8990b8d3416d6d177a7d";

    [Theory]
    [InlineData("ERROR: [youtube] abc: Unable to extract uploader id; please report this issue ... Confirm you are on the latest version using  yt-dlp -U")]
    [InlineData("ERROR: [youtube] abc: nsig extraction failed: Some formats may be missing")]
    [InlineData("ERROR: unable to download video data: HTTP Error 403: Forbidden")]
    [InlineData("ERROR: [youtube] abc: Requested format is not available. Use --list-formats for a list of available formats")]
    public void DetectsOutdatedFailures(string error) => Assert.True(YtDlpUpdater.LooksOutdated(error));

    [Theory]
    [InlineData("")]
    [InlineData("ERROR: [youtube] abc: Private video. Sign in if you've been granted access to this video")]
    [InlineData("ERROR: Unable to rename file: [WinError 32] in use")]
    public void IgnoresUnrelatedFailures(string error) => Assert.False(YtDlpUpdater.LooksOutdated(error));

    [Fact]
    public void ComparesDateVersions()
    {
        Assert.True(YtDlpUpdater.TryParseVersion("2026.10.26\n",out var current));
        Assert.True(YtDlpUpdater.TryParseVersion("2026.11.04.1",out var hotfix));
        Assert.True(YtDlpUpdater.TryParseVersion("2026.11.04",out var latest));
        Assert.True(latest > current);
        Assert.True(hotfix > latest);
        Assert.False(YtDlpUpdater.TryParseVersion("yt-dlp 2026.10.26",out _));
        Assert.False(YtDlpUpdater.TryParseVersion(null,out _));
    }

    [Fact]
    public void ParsesShaSumsForExactAsset()
    {
        string sums = $"{new string('a',64)}  yt-dlp.exe.zip\n{Sha}  yt-dlp.exe\n{new string('b',64)}  yt-dlp_x86.exe\n";
        Assert.Equal(Sha,YtDlpUpdater.ParseSha256Sums(sums,"yt-dlp.exe"));
        Assert.Null(YtDlpUpdater.ParseSha256Sums(sums,"yt-dlp_macos"));
    }

    [Fact]
    public void MapsPlatformAssets()
    {
        Assert.Equal("yt-dlp.exe",YtDlpUpdater.AssetName(OSPlatform.Windows,Architecture.X64));
        Assert.Equal("yt-dlp_arm64.exe",YtDlpUpdater.AssetName(OSPlatform.Windows,Architecture.Arm64));
        Assert.Equal("yt-dlp_macos",YtDlpUpdater.AssetName(OSPlatform.OSX,Architecture.Arm64));
        Assert.Equal("yt-dlp_linux_aarch64",YtDlpUpdater.AssetName(OSPlatform.Linux,Architecture.Arm64));
    }

    [Fact]
    public async Task ReadsLatestReleaseAndVerifiesDigest()
    {
        string asset = YtDlpUpdater.AssetName()!;
        using var updater = Create(out _,ReleaseJson(asset,"sha256:" + Sha),$"{Sha}  {asset}\n");
        var release = await updater.Instance.LatestAsync(CancellationToken.None);
        Assert.Equal("2026.11.04",release.Version);
        Assert.Equal(Sha,release.Sha256);
        Assert.Equal(1234,release.Bytes);
    }

    [Fact]
    public async Task RejectsDigestMismatchAndForeignHosts()
    {
        string asset = YtDlpUpdater.AssetName()!;
        using (var mismatch = Create(out _,ReleaseJson(asset,"sha256:" + new string('c',64)),$"{Sha}  {asset}\n"))
            Assert.Equal("DownloadHash",(await Assert.ThrowsAsync<AppException>(() => mismatch.Instance.LatestAsync(CancellationToken.None))).Code);
        using var foreign = Create(out _,ReleaseJson(asset,null,"https://example.com/yt-dlp/yt-dlp/releases/download/2026.11.04/"),$"{Sha}  {asset}\n");
        Assert.Equal("UpdateMetadata",(await Assert.ThrowsAsync<AppException>(() => foreign.Instance.LatestAsync(CancellationToken.None))).Code);
    }

    [Fact]
    public async Task SkipsWhenAutoUpdateDisabled()
    {
        string asset = YtDlpUpdater.AssetName()!;
        using var updater = Create(out var paths,ReleaseJson(asset,null),$"{Sha}  {asset}\n");
        var store = new SettingsStore(paths);
        await store.WriteAsync(SettingsStore.Default() with { AutoUpdateYtDlp = false },CancellationToken.None);
        Assert.False(await updater.Instance.TryUpdateAsync(CancellationToken.None));
        Assert.Equal(0,updater.Handler.Calls);
    }

    private static string ReleaseJson(string asset, string? digest, string prefix = "https://github.com/yt-dlp/yt-dlp/releases/download/2026.11.04/")
    {
        string digestJson = digest is null ? "" : $",\"digest\":\"{digest}\"";
        return $$"""
            {"tag_name":"2026.11.04","assets":[
              {"name":"{{asset}}","size":1234,"browser_download_url":"{{prefix}}{{asset}}"{{digestJson}}},
              {"name":"SHA2-256SUMS","size":100,"browser_download_url":"{{prefix}}SHA2-256SUMS"}]}
            """;
    }

    private static TestUpdater Create(out AppPaths paths, string release, string sums)
    {
        paths = new AppPaths(Path.Combine(Path.GetTempPath(),"cuebridge-ytdlp-" + Guid.NewGuid().ToString("N")));
        var handler = new StubHandler(release,sums); var http = new HttpClient(handler); var runner = new ProcessRunner();
        return new(new YtDlpUpdater(http,new ToolRegistry(runner),runner,paths,new SettingsStore(paths)),handler,http);
    }

    private sealed record TestUpdater(YtDlpUpdater Instance, StubHandler Handler, HttpClient Http) : IDisposable
    { public void Dispose() => Http.Dispose(); }

    private sealed class StubHandler(string release, string sums) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            string body = request.RequestUri!.AbsoluteUri == YtDlpUpdater.ReleasesApi ? release : request.RequestUri.AbsolutePath.EndsWith("SHA2-256SUMS",StringComparison.Ordinal) ? sums : "";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body,Encoding.UTF8) });
        }
    }
}
