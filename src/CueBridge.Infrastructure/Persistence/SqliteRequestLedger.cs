using System.Globalization;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
namespace CueBridge.Infrastructure.Persistence;
public sealed class SqliteRequestLedger(SqliteConnectionFactory factory) : IRequestLedger
{
    private static string Money(decimal amount) => amount.ToString(CultureInfo.InvariantCulture);
    public async Task ReserveAsync(RemoteReservation r, decimal limit, CancellationToken ct)
    {
        using var db = factory.Open(); using var tx = db.BeginTransaction(); using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText="SELECT COUNT(*) FROM api_requests WHERE job_id=$job AND chunk_id=$chunk AND operation=$operation AND status='Succeeded'";
        SqliteConnectionFactory.Parameters(cmd,("$job",r.JobId.ToString()),("$chunk",r.Chunk),("$operation",r.Operation));
        if(Convert.ToInt32(await cmd.ExecuteScalarAsync(ct))>0)throw new AppException("UnknownRemoteOutcome","성공 과금 기록은 있지만 재사용할 결과가 없다. 자동 재전송하지 않는다. 결과 복구 또는 명시 재번역이 필요하다.");
        cmd.Parameters.Clear();
        cmd.CommandText = "SELECT status,reserved_cost,estimated_cost FROM api_requests WHERE job_id=$id"; cmd.Parameters.AddWithValue("$id",r.JobId.ToString());
        decimal used = 0; using (var reader = await cmd.ExecuteReaderAsync(ct)) while (await reader.ReadAsync(ct))
        {
            string status = reader.GetString(0);
            if (status == "Unknown") throw new AppException("UnknownRemoteOutcome", "과금 불명 요청이 있다. 요청 기록을 확인하고 명시적으로 처리해야 한다.");
            if (status is "Prepared" or "Sent" or "Succeeded" or "AcknowledgedUnknown") used += decimal.Parse(reader.IsDBNull(2) ? reader.GetString(1) : reader.GetString(2),CultureInfo.InvariantCulture);
        }
        if (used + r.MaximumUsd > limit) throw new AppException("Budget", "다음 요청이 작업 USD 상한을 초과한다. 한도를 확인해야 한다.");
        cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO api_requests VALUES($request,$job,$provider,$model,$op,$chunk,'Prepared',$cost,NULL,$now)";
        SqliteConnectionFactory.Parameters(cmd,("$request",r.Id.ToString()),("$job",r.JobId.ToString()),("$provider",r.Provider.ToString()),("$model",r.Model),("$op",r.Operation),("$chunk",r.Chunk),("$cost",Money(r.MaximumUsd)),("$now",DateTimeOffset.UtcNow.ToString("O"))); await cmd.ExecuteNonQueryAsync(ct); tx.Commit();
    }
    public async Task SetStatusAsync(Guid id, string status, decimal? estimated, CancellationToken ct)
    {
        if (status is not ("Sent" or "Succeeded" or "Unknown" or "NotSent" or "Rejected" or "AcknowledgedUnknown")) throw new ArgumentOutOfRangeException(nameof(status));
        using var db = factory.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "UPDATE api_requests SET status=$status,estimated_cost=$cost,updated_at=$now WHERE id=$id";
        SqliteConnectionFactory.Parameters(cmd,("$id",id.ToString()),("$status",status),("$cost",estimated.HasValue ? Money(estimated.Value) : null),("$now",DateTimeOffset.UtcNow.ToString("O"))); await cmd.ExecuteNonQueryAsync(ct);
    }
    public async Task<bool> HasUnknownAsync(Guid jobId, CancellationToken ct)
    {
        using var db = factory.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT COUNT(*) FROM api_requests WHERE job_id=$id AND status='Unknown'"; cmd.Parameters.AddWithValue("$id",jobId.ToString()); return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) > 0;
    }
    public async Task<decimal> TotalAsync(Guid jobId, CancellationToken ct)
    {
        using var db = factory.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT reserved_cost,estimated_cost FROM api_requests WHERE job_id=$id AND status IN ('Prepared','Sent','Unknown','Succeeded','AcknowledgedUnknown')"; cmd.Parameters.AddWithValue("$id",jobId.ToString()); using var r = await cmd.ExecuteReaderAsync(ct);
        decimal total = 0; while (await r.ReadAsync(ct)) total += decimal.Parse(r.IsDBNull(1) ? r.GetString(0) : r.GetString(1),CultureInfo.InvariantCulture); return total;
    }
    public async Task AcknowledgeUnknownAsync(Guid jobId, CancellationToken ct)
    {
        using var db = factory.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "UPDATE api_requests SET status='AcknowledgedUnknown' WHERE job_id=$id AND status='Unknown'"; cmd.Parameters.AddWithValue("$id",jobId.ToString()); await cmd.ExecuteNonQueryAsync(ct);
    }
}
