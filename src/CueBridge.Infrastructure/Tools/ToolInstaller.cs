using System.Security.Cryptography;
using System.IO.Compression;
using CueBridge.Domain.Common;
using CueBridge.Infrastructure.Files;
namespace CueBridge.Infrastructure.Tools;
public record DownloadManifest(string Id, string Version, string Rid, string SourceUrl, long Bytes, string Sha256, string License);
public sealed class ToolInstaller(HttpClient http)
{
    public async Task<string> DownloadVerifiedAsync(DownloadManifest manifest, string root, string filename, CancellationToken ct)
    {
        if (!Uri.TryCreate(manifest.SourceUrl,UriKind.Absolute,out var uri) || uri.Scheme != "https" || manifest.Sha256.Length != 64 || manifest.Bytes <= 0) throw Errors.Selection("고정된 HTTPS 출처·크기·SHA-256 manifest가 필요하다.");
        Directory.CreateDirectory(root); string target = SafePath.Under(root,filename), partial = target + ".partial";
        using var response = await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct); response.EnsureSuccessStatusCode();
        await using (var input = await response.Content.ReadAsStreamAsync(ct)) await using (var output = new FileStream(partial,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            var buffer = new byte[65536]; long total = 0; int read;
            while ((read = await input.ReadAsync(buffer,ct)) > 0) { total += read; if (total > manifest.Bytes) throw new AppException("DownloadSize","manifest 크기를 초과했다."); await output.WriteAsync(buffer.AsMemory(0,read),ct); }
            await output.FlushAsync(ct); output.Flush(true);
        }
        await using (var stream = File.OpenRead(partial))
            if (stream.Length != manifest.Bytes || !Convert.ToHexString(await SHA256.HashDataAsync(stream,ct)).Equals(manifest.Sha256,StringComparison.OrdinalIgnoreCase)) throw new AppException("DownloadHash","다운로드 크기·SHA-256 확인이 실패했다.");
        File.Move(partial,target,true); return target;
    }
    public static void ExtractZip(string archive, string root)
    {
        using var zip = ZipFile.OpenRead(archive);
        foreach (var entry in zip.Entries)
        {
            string relative = entry.FullName.Replace('/',Path.DirectorySeparatorChar);
            string path = SafePath.Under(root,relative);
            if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000) throw Errors.Selection("도구 archive의 심볼릭 링크를 허용하지 않는다.");
            if (entry.Name.Length == 0) Directory.CreateDirectory(path); else { Directory.CreateDirectory(Path.GetDirectoryName(path)!); entry.ExtractToFile(path,true); }
        }
    }
}
