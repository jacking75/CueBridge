using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using CueBridge.Infrastructure.Platform;
using CueBridge.Domain.Common;
namespace CueBridge.Infrastructure.Persistence;
public sealed class SqliteConnectionFactory(AppPaths paths)
{
    public string DatabasePath => Path.Combine(paths.Data, "cuebridge.db");
    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, ForeignKeys = true, DefaultTimeout = 10 }.ToString());
        connection.Open();
        return connection;
    }
    public void Initialize()
    {
        using var db = Open();
        using var check = db.CreateCommand(); check.CommandText = "PRAGMA user_version";
        int version = Convert.ToInt32(check.ExecuteScalar());
        if (version > 1) throw new AppException("SchemaTooNew", "새 버전 앱의 데이터다. 호환 버전으로 열어야 한다.");
        if (version == 1) return;
        if (new FileInfo(DatabasePath).Length > 0) File.Copy(DatabasePath, DatabasePath + ".pre-v1.bak", true);
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CueBridge.Infrastructure.Persistence.Migrations.001_initial.sql")!;
        using var reader = new StreamReader(stream); string sql = reader.ReadToEnd();
        using var tx = db.BeginTransaction(); using var command = db.CreateCommand(); command.Transaction = tx;
        command.CommandText = sql; command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO schema_migrations VALUES(1,$date,$hash); PRAGMA user_version=1";
        command.Parameters.AddWithValue("$date", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$hash", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sql))));
        command.ExecuteNonQuery(); tx.Commit();
    }
    public static void Parameters(SqliteCommand command, params (string Name, object? Value)[] args)
    { foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value ?? DBNull.Value); }
}
