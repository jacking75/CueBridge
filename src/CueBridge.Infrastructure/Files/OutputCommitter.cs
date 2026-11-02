using CueBridge.Application.Abstractions;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Common;
using CueBridge.Infrastructure.Persistence;
namespace CueBridge.Infrastructure.Files;
public sealed class OutputCommitter(SqliteConnectionFactory factory, IArtifactStore artifacts) : IOutputCommitter
{
    public async Task<string?> CommitAsync(Guid jobId, string source, string name, OutputOptions output, CancellationToken ct)
    {
        string sourceHash=await artifacts.HashAsync(source,ct);
        using(var previousDb=factory.Open())using(var previous=previousDb.CreateCommand())
        {
            previous.CommandText="SELECT target_path FROM output_commits WHERE job_id=$job AND expected_hash=$hash AND state='Committed'";
            SqliteConnectionFactory.Parameters(previous,("$job",jobId.ToString()),("$hash",sourceHash));
            using var r=await previous.ExecuteReaderAsync(ct);
            while(await r.ReadAsync(ct))
            {
                string old=r.GetString(0),oldName=Path.GetFileName(old),safeName=SafePath.FileName(name);
                bool matchingName=oldName==safeName||System.Text.RegularExpressions.Regex.IsMatch(oldName,"^"+System.Text.RegularExpressions.Regex.Escape(Path.GetFileNameWithoutExtension(safeName))+@" \(\d+\)"+System.Text.RegularExpressions.Regex.Escape(Path.GetExtension(safeName))+"$");
                if(matchingName&&Path.GetDirectoryName(old)==Path.GetFullPath(output.Directory)&&File.Exists(old)&&await artifacts.HashAsync(old,ct)==sourceHash)return old;
            }
        }
        Directory.CreateDirectory(output.Directory); string target = SafePath.Under(output.Directory,SafePath.FileName(name));
        if (File.Exists(target))
        {
            if (output.Conflict == ConflictPolicy.Skip) return null;
            if (output.Conflict == ConflictPolicy.Ask) throw Errors.Selection("같은 이름의 파일이 있다. 새 이름·건너뛰기·교체를 선택해야 한다.");
            if (output.Conflict == ConflictPolicy.Rename)
            { int number = 2; string stem = Path.GetFileNameWithoutExtension(target), extension = Path.GetExtension(target); while (File.Exists(target)) target = SafePath.Under(output.Directory,$"{stem} ({number++}){extension}"); }
        }
        string staging = target + "." + Guid.NewGuid().ToString("N") + ".partial";
        await using (var input = File.OpenRead(source)) await using (var destination = new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous))
        { await input.CopyToAsync(destination,ct); await destination.FlushAsync(ct); destination.Flush(true); }
        string hash = await artifacts.HashAsync(source,ct);
        if (hash != await artifacts.HashAsync(staging,ct)) throw new AppException("OutputHash","출력 복사 검증이 실패했다.");
        using var db = factory.Open(); using var cmd = db.CreateCommand(); string id = Guid.NewGuid().ToString();
        cmd.CommandText = "INSERT INTO output_commits VALUES($id,$job,$target,$staging,$hash,'Prepared')";
        SqliteConnectionFactory.Parameters(cmd,("$id",id),("$job",jobId.ToString()),("$target",target),("$staging",staging),("$hash",hash)); await cmd.ExecuteNonQueryAsync(ct);
        ct.ThrowIfCancellationRequested(); File.Move(staging,target,output.Conflict == ConflictPolicy.Overwrite);
        cmd.Parameters.Clear(); cmd.CommandText = "UPDATE output_commits SET state='Committed' WHERE id=$id"; cmd.Parameters.AddWithValue("$id",id); await cmd.ExecuteNonQueryAsync(CancellationToken.None);
        return target;
    }
    public async Task RecoverAsync(CancellationToken ct)
    {
        using var db = factory.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT id,target_path,expected_hash FROM output_commits WHERE state='Prepared'";
        var pending = new List<(string Id,string Target,string Hash)>(); using (var reader = await cmd.ExecuteReaderAsync(ct)) while (await reader.ReadAsync(ct)) pending.Add((reader.GetString(0),reader.GetString(1),reader.GetString(2)));
        foreach (var item in pending)
            if (File.Exists(item.Target) && await artifacts.HashAsync(item.Target,ct) == item.Hash)
            { using var update = db.CreateCommand(); update.CommandText = "UPDATE output_commits SET state='Committed' WHERE id=$id"; update.Parameters.AddWithValue("$id",item.Id); await update.ExecuteNonQueryAsync(ct); }
    }
}
