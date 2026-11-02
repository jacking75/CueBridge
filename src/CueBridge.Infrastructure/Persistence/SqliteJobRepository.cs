using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Common;
using Microsoft.Data.Sqlite;
namespace CueBridge.Infrastructure.Persistence;
public sealed class SqliteJobRepository(SqliteConnectionFactory factory) : IJobRepository
{
    public async Task ReplaceSnapshotAsync(Guid id,JobOptionsSnapshot snapshot,int expectedRevision,CancellationToken ct=default)
    {
        snapshot.Validate();using var db=factory.Open();using var tx=db.BeginTransaction();using var cmd=db.CreateCommand();cmd.Transaction=tx;
        cmd.CommandText="SELECT options_json,state FROM jobs WHERE id=$id AND revision=$rev";SqliteConnectionFactory.Parameters(cmd,("$id",id.ToString()),("$rev",expectedRevision));
        JobOptionsSnapshot old;string state;
        using(var reader=await cmd.ExecuteReaderAsync(ct)){if(!await reader.ReadAsync(ct))throw Errors.Selection("작업 revision이 변경되었다.");old=JsonSerializer.Deserialize<JobOptionsSnapshot>(reader.GetString(0))!;state=reader.GetString(1);}
        if(state is not ("Queued" or "Paused" or "NeedsSelection" or "NeedsBudgetConfirmation" or "Failed" or "Interrupted"))throw Errors.Selection("실행 중·완료 작업 옵션은 변경할 수 없다.");
        if(old.Kind!=snapshot.Kind || old.Source!=snapshot.Source || old.Options is SubtitleOptions previous && snapshot.Options is SubtitleOptions next && previous.Provider!=next.Provider)throw Errors.Selection("목적·원본·공급사 변경은 새 작업으로 복제해야 한다.");
        cmd.Parameters.Clear();cmd.CommandText="UPDATE jobs SET options_json=$options,options_hash=$hash,revision=revision+1,state='Queued',reason_code=NULL WHERE id=$id AND revision=$rev";
        SqliteConnectionFactory.Parameters(cmd,("$options",JsonSerializer.Serialize(snapshot)),("$hash",snapshot.Hash),("$id",id.ToString()),("$rev",expectedRevision));await cmd.ExecuteNonQueryAsync(ct);
        if(snapshot.Options is SubtitleOptions s&&s.NeedsRemote)
        {
            cmd.Parameters.Clear();cmd.CommandText="INSERT INTO consents VALUES($id,$hash,$provider,$text,$audio,$now) ON CONFLICT(job_id) DO UPDATE SET scope_hash=$hash,provider=$provider,text_data=$text,audio_data=$audio,confirmed_at=$now";
            SqliteConnectionFactory.Parameters(cmd,("$id",id.ToString()),("$hash",snapshot.Hash),("$provider",s.Provider.ToString()),("$text",s.TextConsent),("$audio",s.AudioConsent),("$now",DateTimeOffset.UtcNow.ToString("O")));await cmd.ExecuteNonQueryAsync(ct);
        }
        tx.Commit();
    }
    public async Task<IReadOnlyList<Job>> ListAsync(CancellationToken ct = default)
    {
        using var db = factory.Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,queue_order,state,revision,options_json,display_title,reason_code,(SELECT step_id FROM job_steps WHERE job_id=jobs.id ORDER BY updated_at DESC LIMIT 1),(SELECT COALESCE(MAX(attempt_no),0) FROM job_attempts WHERE job_id=jobs.id),updated_at FROM jobs ORDER BY queue_order";
        using var r = await cmd.ExecuteReaderAsync(ct); var jobs = new List<Job>();
        while (await r.ReadAsync(ct)) jobs.Add(new(Guid.Parse(r.GetString(0)), r.GetInt64(1), Enum.Parse<JobState>(r.GetString(2)), r.GetInt32(3), JsonSerializer.Deserialize<JobOptionsSnapshot>(r.GetString(4))!, r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6), r.IsDBNull(7) ? null : r.GetString(7), r.GetInt32(8), DateTimeOffset.Parse(r.GetString(9))));
        return jobs;
    }
    public async Task AddAsync(Job job, CancellationToken ct = default)
    {
        job.Snapshot.Validate();
        using var db = factory.Open(); using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO jobs VALUES($id,$video,$url,$title,$kind,$state,NULL,(SELECT COALESCE(MAX(queue_order),0)+1 FROM jobs),$rev,$options,$hash,$now)";
        SqliteConnectionFactory.Parameters(cmd, ("$id", job.Id.ToString()), ("$video", job.Snapshot.Source.VideoId), ("$url", job.Snapshot.Source.CanonicalUrl), ("$title", job.Title), ("$kind", job.Snapshot.Kind.ToString()), ("$state", job.State.ToString()), ("$rev", job.Revision), ("$options", JsonSerializer.Serialize(job.Snapshot)), ("$hash", job.Snapshot.Hash), ("$now", DateTimeOffset.UtcNow.ToString("O")));
        await cmd.ExecuteNonQueryAsync(ct);
        if (job.Snapshot.Options is SubtitleOptions s && s.NeedsRemote)
        {
            cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO consents VALUES($id,$hash,$provider,$text,$audio,$now)";
            SqliteConnectionFactory.Parameters(cmd, ("$id",job.Id.ToString()),("$hash",job.Snapshot.Hash),("$provider",s.Provider.ToString()),("$text",s.TextConsent),("$audio",s.AudioConsent),("$now",DateTimeOffset.UtcNow.ToString("O"))); await cmd.ExecuteNonQueryAsync(ct);
        }
        tx.Commit();
    }
    public async Task SaveAsync(Job job, int expectedRevision, CancellationToken ct = default)
    {
        using var db = factory.Open(); using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "UPDATE jobs SET state=$state,revision=$rev,reason_code=$reason,updated_at=$now WHERE id=$id AND revision=$expected";
        SqliteConnectionFactory.Parameters(cmd, ("$state", job.State.ToString()), ("$rev",job.Revision), ("$reason",job.Reason), ("$now",DateTimeOffset.UtcNow.ToString("O")), ("$id",job.Id.ToString()), ("$expected",expectedRevision));
        if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw Errors.Selection("작업이 변경되었다. 목록을 새로 고쳐야 한다.");
        cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO job_events VALUES($id,$state,$reason,$step,$now);";
        SqliteConnectionFactory.Parameters(cmd, ("$id",job.Id.ToString()),("$state",job.State.ToString()),("$reason",job.Reason), ("$step",job.Step), ("$now",DateTimeOffset.UtcNow.ToString("O"))); await cmd.ExecuteNonQueryAsync(ct);
        if (job.Attempt > 0)
        {
            cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO job_attempts VALUES($attempt,$id,$no,$state,$now,NULL) ON CONFLICT(job_id,attempt_no) DO UPDATE SET state=$state,ended_at=$end; INSERT INTO job_steps VALUES($id,$no,$step,$state,$now) ON CONFLICT(job_id,attempt_no,step_id) DO UPDATE SET state=$state,updated_at=$now";
            SqliteConnectionFactory.Parameters(cmd, ("$attempt",Guid.NewGuid().ToString()),("$id",job.Id.ToString()),("$no",job.Attempt),("$state",job.State.ToString()),("$now",DateTimeOffset.UtcNow.ToString("O")),("$end",job.Terminal ? DateTimeOffset.UtcNow.ToString("O") : null),("$step",job.Step ?? "Preflight")); await cmd.ExecuteNonQueryAsync(ct);
        }
        tx.Commit();
    }
    public async Task RecoverAsync(CancellationToken ct = default)
    {
        foreach (var job in await ListAsync(ct))
            if (job.State is JobState.Running or JobState.Preflighting or JobState.PauseRequested or JobState.Cancelling or JobState.RetryWaiting) await SaveAsync(job.Transition(JobState.Interrupted,"RecoveryRequired"),job.Revision,ct);
        using var db = factory.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "UPDATE api_requests SET status='Unknown' WHERE status='Sent'; UPDATE api_requests SET status='NotSent' WHERE status='Prepared'"; await cmd.ExecuteNonQueryAsync(ct);
    }
    public async Task RemoveAsync(Guid id, CancellationToken ct = default)
    {
        using var db = factory.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "DELETE FROM jobs WHERE id=$id AND state NOT IN ('Running','Preflighting','Cancelling','PauseRequested') AND NOT EXISTS(SELECT 1 FROM api_requests WHERE job_id=$id AND status IN ('Sent','Unknown','Prepared'))"; cmd.Parameters.AddWithValue("$id", id.ToString());
        if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw Errors.Selection("실행·불명 요청이 있는 작업은 삭제할 수 없다.");
    }
    public async Task ReorderAsync(Guid id, int direction, CancellationToken ct = default)
    {
        using var db = factory.Open(); using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        var jobs = (await ListAsync(ct)).Where(j => j.State == JobState.Queued).ToList(); int index = jobs.FindIndex(j => j.Id == id), other = index + Math.Sign(direction);
        if (index >= 0 && other >= 0 && other < jobs.Count)
        {
            cmd.CommandText = "UPDATE jobs SET queue_order=CASE id WHEN $a THEN $bo ELSE $ao END,revision=revision+1 WHERE id IN ($a,$b) AND state='Queued'";
            SqliteConnectionFactory.Parameters(cmd,("$a",id.ToString()),("$b",jobs[other].Id.ToString()),("$ao",jobs[index].QueueOrder),("$bo",jobs[other].QueueOrder)); await cmd.ExecuteNonQueryAsync(ct);
        }
        tx.Commit();
    }
}
