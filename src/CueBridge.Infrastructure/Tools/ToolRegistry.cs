using System.Security.Cryptography;
using CueBridge.Infrastructure.Processes;
namespace CueBridge.Infrastructure.Tools;
public record ToolStatus(string Id, string? Path, string Version, string Sha256, bool Available);
public sealed class ToolRegistry(ProcessRunner runner)
{
    private readonly Dictionary<string,string> overrides = [];
    public void SetPath(string id, string path) { if (!System.IO.Path.IsPathFullyQualified(path) || !File.Exists(path)) throw new ArgumentException("도구의 절대 파일 경로가 필요하다."); overrides[id] = path; }
    public string Resolve(string id)
    {
        if (overrides.TryGetValue(id,out string? configured)) return configured;
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(System.IO.Path.PathSeparator))
        {
            string candidate = System.IO.Path.Combine(folder.Trim('"'),id + (OperatingSystem.IsWindows() ? ".exe" : ""));
            if (File.Exists(candidate)) return System.IO.Path.GetFullPath(candidate);
        }
        throw new CueBridge.Domain.Common.AppException("ToolMissing",$"{id} 도구가 없다. 설정에서 절대 경로를 지정해야 한다.");
    }
    public async Task<ToolStatus> InspectAsync(string id, CancellationToken ct)
    {
        try
        {
            string path = Resolve(id); var result = await runner.RunAsync(path,[id is "ffmpeg" or "ffprobe" ? "-version" : "--version"],null,TimeSpan.FromSeconds(15),ct);
            await using var stream = File.OpenRead(path);
            return new(id,path,(result.Output + result.Error).Split('\n')[0].Trim(),Convert.ToHexString(await SHA256.HashDataAsync(stream,ct)),result.ExitCode == 0);
        }
        catch (CueBridge.Domain.Common.AppException) { return new(id,null,"설치 필요","",false); }
    }
}
