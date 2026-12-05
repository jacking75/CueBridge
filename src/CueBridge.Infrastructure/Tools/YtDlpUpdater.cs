using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using CueBridge.Domain.Common;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Processes;
namespace CueBridge.Infrastructure.Tools;

public sealed record YtDlpRelease(string Version, string AssetName, string DownloadUrl, long Bytes, string Sha256);

/// <summary>
/// yt-dlp가 낡아 추출에 실패했을 때 GitHub 최신 릴리스를 받아 앱 소유 도구 폴더에 설치하고 경로를 전환한다.
/// 같은 릴리스의 SHA2-256SUMS와 API 크기로 검증하며, 시스템 PATH의 yt-dlp는 건드리지 않는다.
/// </summary>
public sealed partial class YtDlpUpdater(HttpClient http, ToolRegistry tools, ProcessRunner runner, AppPaths paths, SettingsStore settings)
{
    public const string ReleasesApi = "https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest";
    private static readonly TimeSpan RecheckInterval = TimeSpan.FromHours(1);
    private readonly SemaphoreSlim gate = new(1,1);
    private DateTimeOffset nextCheck = DateTimeOffset.MinValue;
    public Func<DateTimeOffset> Clock { get; init; } = () => DateTimeOffset.UtcNow;
    /// <summary>업데이트로 yt-dlp 경로가 바뀌었을 때 (버전, 실행 파일 경로)로 알린다.</summary>
    public event Action<string,string>? Updated;

    [GeneratedRegex(@"yt-dlp -U|Unable to extract|Unable to download (?:API page|webpage)|nsig extraction failed|Signature extraction failed|n challenge|Requested format is not available|HTTP Error 403|Precondition check failed|Did not get any data blocks|outdated|out of date|update yt-dlp",RegexOptions.IgnoreCase)]
    private static partial Regex OutdatedPattern();
    [GeneratedRegex(@"^\d{4}\.\d{2}\.\d{2}(?:\.\d+)?$")]
    private static partial Regex VersionPattern();

    /// <summary>yt-dlp 실패 출력이 구버전 때문일 수 있는 오류인지 판단한다. 최신 버전이 실제로 있을 때만 교체하므로 넓게 잡는다.</summary>
    public static bool LooksOutdated(string error) => !string.IsNullOrEmpty(error) && OutdatedPattern().IsMatch(error);

    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new(0,0);
        string candidate = (text ?? "").Trim().Split('\n')[0].Trim();
        if (!VersionPattern().IsMatch(candidate) || !Version.TryParse(candidate,out var parsed)) return false;
        version = parsed; return true;
    }

    /// <summary>현재 OS·아키텍처에 맞는 단일 실행 파일 릴리스 asset 이름. 지원하지 않으면 null.</summary>
    public static string? AssetName(OSPlatform? os = null, Architecture? arch = null)
    {
        Architecture a = arch ?? RuntimeInformation.OSArchitecture;
        bool Is(OSPlatform p) => os is { } o ? o == p : RuntimeInformation.IsOSPlatform(p);
        if (Is(OSPlatform.Windows)) return a switch { Architecture.X64 => "yt-dlp.exe", Architecture.X86 => "yt-dlp_x86.exe", Architecture.Arm64 => "yt-dlp_arm64.exe", _ => null };
        if (Is(OSPlatform.OSX)) return "yt-dlp_macos";
        if (Is(OSPlatform.Linux)) return a switch { Architecture.X64 => "yt-dlp_linux", Architecture.Arm64 => "yt-dlp_linux_aarch64", Architecture.Arm => "yt-dlp_linux_armv7l", _ => null };
        return null;
    }

    public async Task<string?> CurrentVersionAsync(CancellationToken ct)
    {
        string path;
        try { path = tools.Resolve("yt-dlp"); } catch (AppException) { return null; }
        var result = await runner.RunAsync(path,["--version"],null,TimeSpan.FromSeconds(30),ct);
        return result.ExitCode == 0 ? result.Output.Trim().Split('\n')[0].Trim() : null;
    }

    public async Task<YtDlpRelease> LatestAsync(CancellationToken ct)
    {
        string asset = AssetName() ?? throw Errors.Selection("현재 OS·아키텍처용 yt-dlp 단일 실행 파일이 없다.");
        using var request = new HttpRequestMessage(HttpMethod.Get,ReleasesApi);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("CueBridge","1.0"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await http.SendAsync(request,ct); response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        string tag = json.RootElement.GetProperty("tag_name").GetString() ?? "";
        if (!TryParseVersion(tag,out _)) throw new AppException("UpdateMetadata","yt-dlp 최신 릴리스 버전 형식을 확인하지 못했다.");
        JsonElement? binary = null, sums = null;
        foreach (var item in json.RootElement.GetProperty("assets").EnumerateArray())
        {
            string? name = item.GetProperty("name").GetString();
            if (name == asset) binary = item; else if (name == "SHA2-256SUMS") sums = item;
        }
        if (binary is not { } bin || sums is not { } sum) throw new AppException("UpdateMetadata","yt-dlp 최신 릴리스에서 실행 파일·SHA2-256SUMS를 찾지 못했다.");
        string binaryUrl = bin.GetProperty("browser_download_url").GetString() ?? "", sumsUrl = sum.GetProperty("browser_download_url").GetString() ?? "";
        RequireGitHubHttps(binaryUrl); RequireGitHubHttps(sumsUrl);
        string sumsText = await http.GetStringAsync(sumsUrl,ct);
        string? sha = ParseSha256Sums(sumsText,asset) ?? throw new AppException("UpdateMetadata","SHA2-256SUMS에 실행 파일 해시가 없다.");
        if (bin.TryGetProperty("digest",out var digest) && digest.GetString() is { } d && d.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase) && !d[7..].Equals(sha,StringComparison.OrdinalIgnoreCase))
            throw new AppException("DownloadHash","GitHub asset digest와 SHA2-256SUMS가 일치하지 않는다.");
        return new(tag,asset,binaryUrl,bin.GetProperty("size").GetInt64(),sha);
    }

    public static string? ParseSha256Sums(string text, string asset)
    {
        foreach (string line in text.Split('\n'))
        {
            var parts = line.Trim().Split(' ',2,StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[1].TrimStart('*') == asset && parts[0].Length == 64 && parts[0].All(Uri.IsHexDigit)) return parts[0].ToLowerInvariant();
        }
        return null;
    }

    private static void RequireGitHubHttps(string url)
    {
        if (!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "github.com" || !uri.AbsolutePath.StartsWith("/yt-dlp/yt-dlp/releases/download/",StringComparison.Ordinal))
            throw new AppException("UpdateMetadata","yt-dlp 공식 GitHub 릴리스 주소가 아니다.");
    }

    /// <summary>
    /// 설정이 허용하고 더 새로운 릴리스가 있으면 설치하고 경로를 전환한다. 교체했으면 true.
    /// 실패해도 원래 오류를 가리지 않도록 예외를 던지지 않는다(취소 제외).
    /// </summary>
    public async Task<bool> TryUpdateAsync(CancellationToken ct)
    {
        if (!settings.Read().AutoUpdateYtDlp) return false;
        await gate.WaitAsync(ct);
        try
        {
            if (Clock() < nextCheck) return false;
            nextCheck = Clock() + RecheckInterval;
            return await UpdateIfNewerAsync(ct) is not null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return false; }
        finally { gate.Release(); }
    }

    /// <summary>최신 릴리스가 현재보다 새로우면 설치하고 새 경로를 반환한다. 이미 최신이면 null.</summary>
    public async Task<string?> UpdateIfNewerAsync(CancellationToken ct)
    {
        string? current = await CurrentVersionAsync(ct);
        var latest = await LatestAsync(ct);
        if (TryParseVersion(current,out var have) && TryParseVersion(latest.Version,out var want) && want <= have) return null;
        string root = Path.Combine(paths.Data,"tools","yt-dlp",latest.Version,paths.Rid);
        string executable = Path.Combine(root,latest.AssetName);
        if (!File.Exists(executable))
            executable = await new ToolInstaller(http).DownloadVerifiedAsync(new DownloadManifest("yt-dlp",latest.Version,paths.Rid,latest.DownloadUrl,latest.Bytes,latest.Sha256,"Unlicense"),root,latest.AssetName,ct);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(executable,UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        var check = await runner.RunAsync(executable,["--version"],null,TimeSpan.FromSeconds(60),ct);
        if (check.ExitCode != 0) throw new AppException("ToolFailed","새로 받은 yt-dlp를 실행하지 못했다.");
        tools.SetPath("yt-dlp",executable);
        var saved = settings.Read();
        var toolPaths = new Dictionary<string,string>(saved.ToolPaths ?? []) { ["yt-dlp"] = executable };
        await settings.WriteAsync(saved with { ToolPaths = toolPaths },ct);
        Updated?.Invoke(latest.Version,executable);
        return executable;
    }

    /// <summary>앱 공용 HttpClient는 리다이렉트를 끄므로, GitHub 릴리스 다운로드용 전용 클라이언트를 만든다.</summary>
    public static HttpClient CreateHttpClient() => new(new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 5 }) { Timeout = TimeSpan.FromMinutes(15) };
}
