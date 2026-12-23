using System.Security.Cryptography;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Persistence;
namespace CueBridge.Infrastructure.Files;
public static class SafePath
{
    public static string Under(string root, string relative)
    {
        string fullRoot = Path.GetFullPath(root), full = Path.GetFullPath(Path.Combine(fullRoot,relative));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.StartsWith(Path.TrimEndingDirectorySeparator(fullRoot) + Path.DirectorySeparatorChar,comparison)) throw Errors.Selection("출력 폴더 밖 경로는 허용하지 않는다.");
        for (DirectoryInfo? d = new(Path.GetDirectoryName(full)!); d is not null; d = d.Parent)
            if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0 && !IsMacSystemAlias(d)) throw Errors.Selection("연결·심볼릭 링크를 포함한 경로는 사용할 수 없다.");
        if (File.Exists(full) && (File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0) throw Errors.Selection("연결 파일은 사용할 수 없다.");
        return full;
    }
    // macOS의 /tmp·/var는 읽기 전용 시스템 볼륨에 있는 /private 하위 폴더의 별칭이다. 기본 임시 폴더도 /var 아래이므로 이 둘만 허용한다.
    private static bool IsMacSystemAlias(DirectoryInfo d) =>
        OperatingSystem.IsMacOS() && d.FullName is "/tmp" or "/var" && d.LinkTarget?.TrimStart('/') == "private" + d.FullName;
    public static string FileName(string text)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").ToHashSet();
        string result = new(text.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray());
        result = result.Trim().TrimEnd('.', ' ');
        if (result.Length > 100) result = result[..100];
        if (string.IsNullOrWhiteSpace(result) || System.Text.RegularExpressions.Regex.IsMatch(result,"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])($|\\.)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)) result = "_" + result;
        return result;
    }
}
public sealed class ArtifactStore(AppPaths paths,SqliteConnectionFactory? factory=null) : IArtifactStore
{
    private record Checkpoint(string Signature, Dictionary<string,string> Files);
    public string Workspace(Guid id) { string root = Path.Combine(paths.Data,"jobs",id.ToString("N")); Directory.CreateDirectory(root); return root; }
    public async Task WriteJsonAsync<T>(Guid id, string relative, T value, CancellationToken ct)
    {
        string path = SafePath.Under(Workspace(id),relative); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await AtomicWriteAsync(path,JsonSerializer.SerializeToUtf8Bytes(value),ct);
    }
    public static async Task AtomicWriteAsync(string path, byte[] bytes, CancellationToken ct)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            await using (var f = new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous)) { await f.WriteAsync(bytes,ct); await f.FlushAsync(ct); f.Flush(true); }
            ct.ThrowIfCancellationRequested(); File.Move(temporary,path,true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public async Task<T?> ReadJsonAsync<T>(Guid id, string relative, CancellationToken ct)
    {
        string file = SafePath.Under(Workspace(id),relative);
        if (!File.Exists(file)) return default;
        try { return JsonSerializer.Deserialize<T>(await File.ReadAllBytesAsync(file,ct)); } catch (JsonException) { throw new AppException("ArtifactCorrupt","작업 파일이 손상되었다."); }
    }
    public async Task<string> HashAsync(string path, CancellationToken ct)
    { await using var stream = File.OpenRead(path); return Convert.ToHexString(await SHA256.HashDataAsync(stream,ct)); }
    public async Task<bool> CheckpointValidAsync(Guid jobId, string step, string signature, CancellationToken ct)
    {
        var checkpoint = await ReadJsonAsync<Checkpoint>(jobId,$"checkpoints/{step}.json",ct);
        if (checkpoint?.Signature != signature) return false;
        foreach (var (file,hash) in checkpoint.Files)
        { string path = SafePath.Under(Workspace(jobId),file); if (!File.Exists(path) || await HashAsync(path,ct) != hash) return false; }
        return checkpoint.Files.Count > 0;
    }
    public async Task CheckpointAsync(Guid jobId, string step, string signature, IReadOnlyList<string> files, CancellationToken ct)
    {
        var hashes = new Dictionary<string,string>();
        foreach (string file in files)
        {
            string relative = Path.GetRelativePath(Workspace(jobId),file);
            _ = SafePath.Under(Workspace(jobId),relative); hashes.Add(relative,await HashAsync(file,ct));
        }
        await WriteJsonAsync(jobId,$"checkpoints/{step}.json",new Checkpoint(signature,hashes),ct);
        if(factory is not null)
        {
            using var db=factory.Open();using var tx=db.BeginTransaction();using var cmd=db.CreateCommand();cmd.Transaction=tx;
            cmd.CommandText="SELECT COUNT(*) FROM jobs WHERE id=$job";cmd.Parameters.AddWithValue("$job",jobId.ToString());
            if(Convert.ToInt32(await cmd.ExecuteScalarAsync(ct))==0)return;
            foreach(var(file,hash)in hashes)
            {
                cmd.Parameters.Clear();cmd.CommandText="INSERT INTO artifacts VALUES($id,$job,$path,$hash,$size)";
                SqliteConnectionFactory.Parameters(cmd,("$id",Guid.NewGuid().ToString()),("$job",jobId.ToString()),("$path",file),("$hash",hash),("$size",new FileInfo(SafePath.Under(Workspace(jobId),file)).Length));await cmd.ExecuteNonQueryAsync(ct);
            }
            cmd.Parameters.Clear();cmd.CommandText="INSERT INTO checkpoints VALUES($job,$step,$signature,$manifest) ON CONFLICT(job_id,step_id) DO UPDATE SET signature=$signature,manifest_json=$manifest";
            SqliteConnectionFactory.Parameters(cmd,("$job",jobId.ToString()),("$step",step),("$signature",signature),("$manifest",JsonSerializer.Serialize(hashes)));await cmd.ExecuteNonQueryAsync(ct);tx.Commit();
        }
    }
}
