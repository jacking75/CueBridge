using System.Text;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.YouTube;
using CueBridge.Infrastructure.Ai;
using CueBridge.Infrastructure.Security;
using CueBridge.Infrastructure.Tools;
namespace CueBridge.Infrastructure.Tests;
public sealed class StorageTests : IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"CueBridge-tests",Guid.NewGuid().ToString("N"));
    private readonly AppPaths paths;private readonly SqliteConnectionFactory factory;private readonly SqliteJobRepository repo;private readonly ArtifactStore artifacts;
    public StorageTests(){paths=new(root);factory=new(paths);factory.Initialize();repo=new(factory);artifacts=new(paths);}
    private Job Job()=>new(Guid.NewGuid(),0,JobState.Queued,1,new(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.Combine(root,"output")),new VideoOptions()),"test");
    [Fact]public async Task JobsSurviveRestartAndCasRejectsStale()
    {var j=Job();await repo.AddAsync(j);var first=j.Transition(JobState.Preflighting);await repo.SaveAsync(first,j.Revision);await Assert.ThrowsAsync<AppException>(()=>repo.SaveAsync(j.Transition(JobState.Preflighting),j.Revision));var list=await new SqliteJobRepository(factory).ListAsync();Assert.Equal(first.State,list[0].State);}
    [Fact]public async Task RecoveryNeverAutoRunsInterrupted()
    {var j=Job();await repo.AddAsync(j);await repo.SaveAsync(j.Transition(JobState.Preflighting),j.Revision);await repo.RecoverAsync();Assert.Equal(JobState.Interrupted,(await repo.ListAsync()).Single().State);}
    [Fact]public void TwoInstancesCannotOwnOneProfile(){using var guard=new SingleInstanceGuard(paths);Assert.Throws<IOException>(()=>new SingleInstanceGuard(paths));}
    [Fact]public async Task CheckpointChecksActualHashAndMissingFile()
    {var j=Job();string file=Path.Combine(artifacts.Workspace(j.Id),"result.txt");await File.WriteAllTextAsync(file,"original");await artifacts.CheckpointAsync(j.Id,"test","v1",[file],default);Assert.True(await artifacts.CheckpointValidAsync(j.Id,"test","v1",default));await File.WriteAllTextAsync(file,"changed");Assert.False(await artifacts.CheckpointValidAsync(j.Id,"test","v1",default));File.Delete(file);Assert.False(await artifacts.CheckpointValidAsync(j.Id,"test","v1",default));}
    [Theory][InlineData("../escape.txt")][InlineData("nested/../../escape.txt")]
    public void ArtifactTraversalRejected(string path)=>Assert.Throws<AppException>(()=>SafePath.Under(root,path));
    [Theory][InlineData("CON")][InlineData("NUL.txt")][InlineData("../한글\".txt")][InlineData("trailing.")]
    public void SafeFilenameCannotEscapeOrReserveDevice(string name){string safe=SafePath.FileName(name);Assert.DoesNotContain('/',safe);Assert.DoesNotContain('\\',safe);Assert.DoesNotContain('"',safe);Assert.False(safe.EndsWith('.'));Assert.NotEqual("CON",safe);}
    [Fact]public async Task CommitRenamePreservesOldAndDetectsCopy()
    {var j=Job();await repo.AddAsync(j);string src=Path.Combine(root,"source.txt");await File.WriteAllTextAsync(src,"hello");var commit=new OutputCommitter(factory,artifacts);string first=(await commit.CommitAsync(j.Id,src,"test.txt",j.Snapshot.Output,default))!;await File.WriteAllTextAsync(src,"new");string second=(await commit.CommitAsync(j.Id,src,"test.txt",j.Snapshot.Output,default))!;Assert.NotEqual(first,second);Assert.Equal("hello",await File.ReadAllTextAsync(first));Assert.Equal("new",await File.ReadAllTextAsync(second));}
    [Fact]public async Task LedgerKeepsUnknownReservationAcrossRestart()
    {var j=Job();await repo.AddAsync(j);var l=new SqliteRequestLedger(factory);var r=new RemoteReservation(Guid.NewGuid(),j.Id,Provider.OpenAI,"model","translation","chunk",.8m);await l.ReserveAsync(r,1,default);await l.SetStatusAsync(r.Id,"Sent",null,default);await repo.RecoverAsync();Assert.True(await l.HasUnknownAsync(j.Id,default));Assert.Equal(.8m,await l.TotalAsync(j.Id,default));await Assert.ThrowsAsync<AppException>(()=>l.ReserveAsync(r with{Id=Guid.NewGuid()},1,default));await l.AcknowledgeUnknownAsync(j.Id,default);await Assert.ThrowsAsync<AppException>(()=>l.ReserveAsync(r with{Id=Guid.NewGuid()},1,default));}
    [Fact]public async Task LeaseProtectsReviewMedia()
    {var j=Job();string dir=Path.Combine(artifacts.Workspace(j.Id),"media");Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"test"),"x");var c=new CleanupService(artifacts);using(var lease=c.Lease(j.Id))Assert.Throws<AppException>(()=>c.DeleteOwnedMedia(j.Id,true,true));c.DeleteOwnedMedia(j.Id,true,true);Assert.False(Directory.Exists(dir));}
    [Fact]public async Task IdenticalContentDifferentLanguageOutputsRemainDistinct()
    {var j=Job();await repo.AddAsync(j);string source=Path.Combine(root,"source.txt");await File.WriteAllTextAsync(source,"API\n");var commit=new OutputCommitter(factory,artifacts);string? en=await commit.CommitAsync(j.Id,source,"test.en.srt",j.Snapshot.Output,default);string? ko=await commit.CommitAsync(j.Id,source,"test.ko.srt",j.Snapshot.Output,default);Assert.NotEqual(en,ko);Assert.Equal(en,await commit.CommitAsync(j.Id,source,"test.en.srt",j.Snapshot.Output,default));}
    [Fact]public async Task CacheRejectsTamperedEnvelope()
    {var cache=new ContentCache(paths);string key=new('A',64);await cache.WriteAsync("translation",key,new Dictionary<string,string>{{"cue","text"}},default);Assert.NotNull(await cache.ReadAsync<Dictionary<string,string>>("translation",key,default));string file=Path.Combine(paths.Cache,"translation",key+".json");string content=await File.ReadAllTextAsync(file);await File.WriteAllTextAsync(file,content.Replace("text","tampered"));Assert.Null(await cache.ReadAsync<Dictionary<string,string>>("translation",key,default));}
    [Fact]public async Task CrashAfterOutputRenameRecoversOnlyMatchingHash()
    {
        var j=Job();await repo.AddAsync(j);string target=Path.Combine(root,"crashed.srt");await File.WriteAllTextAsync(target,"verified result");string hash=await artifacts.HashAsync(target,default);
        using(var db=factory.Open())using(var cmd=db.CreateCommand()){cmd.CommandText="INSERT INTO output_commits VALUES('recover',$job,$target,$staging,$hash,'Prepared')";SqliteConnectionFactory.Parameters(cmd,("$job",j.Id.ToString()),("$target",target),("$staging",target+".partial"),("$hash",hash));await cmd.ExecuteNonQueryAsync();}
        await new OutputCommitter(factory,artifacts).RecoverAsync(default);
        using(var db=factory.Open())using(var cmd=db.CreateCommand()){cmd.CommandText="SELECT state FROM output_commits WHERE id='recover'";Assert.Equal("Committed",await cmd.ExecuteScalarAsync());}
    }
    [Fact]public async Task SucceededBillWithoutResultCannotBeResentAutomatically()
    {var j=Job();await repo.AddAsync(j);var l=new SqliteRequestLedger(factory);var r=new RemoteReservation(Guid.NewGuid(),j.Id,Provider.OpenAI,"model","translation","chunk",.1m);await l.ReserveAsync(r,1,default);await l.SetStatusAsync(r.Id,"Sent",null,default);await l.SetStatusAsync(r.Id,"Succeeded",.05m,default);var error=await Assert.ThrowsAsync<AppException>(()=>l.ReserveAsync(r with{Id=Guid.NewGuid()},1,default));Assert.Equal("UnknownRemoteOutcome",error.Code);Assert.Equal(.05m,await l.TotalAsync(j.Id,default));}
    [Fact]public void MetadataEmptyIsDifferentFromFailure()
    {var m=YtDlpAdapter.ParseMetadata(VideoUrl.Parse("https://youtu.be/abcdefghijk"),"{\"title\":\"test\",\"duration\":10,\"formats\":[],\"subtitles\":{},\"automatic_captions\":{}}");Assert.Empty(m.Tracks);Assert.ThrowsAny<JsonException>(()=>YtDlpAdapter.ParseMetadata(m.Source,"invalid"));}
    [Fact]public async Task ProcessDrainsBothStreamsAndCancelsOnlyOwnedTree()
    {
        if(!OperatingSystem.IsWindows())return;
        var runner=new ProcessRunner();var r=await runner.RunAsync("powershell",["-NoProfile","-Command","1..500 | ForEach-Object { [Console]::Out.WriteLine('out'); [Console]::Error.WriteLine('err') }"],null,TimeSpan.FromSeconds(30),default);Assert.Equal(0,r.ExitCode);Assert.Contains("out",r.Output);Assert.Contains("err",r.Error);
        using var cts=new CancellationTokenSource(400);await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>runner.RunAsync("powershell",["-NoProfile","-Command","Start-Sleep -Seconds 30"],null,TimeSpan.FromSeconds(40),cts.Token));
    }
    [Fact]public async Task UnixProcessDrainsBothStreamsAndReportsInterruptAsCancellation()
    {
        if(OperatingSystem.IsWindows())return;
        var runner=new ProcessRunner();var r=await runner.RunAsync("/bin/sh",["-c","i=0; while [ $i -lt 5000 ]; do echo out$i; echo err$i >&2; i=$((i+1)); done"],null,TimeSpan.FromSeconds(30),default);Assert.Equal(0,r.ExitCode);Assert.Contains("out4999",r.Output);Assert.Contains("err4999",r.Error);
        Assert.Equal(3,(await runner.RunAsync("/bin/sh",["-c","exit 3"],null,TimeSpan.FromSeconds(30),default)).ExitCode);
        using var running=new CancellationTokenSource(400);await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>runner.RunAsync("/bin/sh",["-c","sleep 30"],null,TimeSpan.FromSeconds(40),running.Token));
        // 자식이 신호로 먼저 끝나고 취소 토큰이 조금 늦게 도착하는 Ctrl+C 순서를 재현한다.
        using var late=new CancellationTokenSource();string marker=Path.Combine(root,"interrupted");
        var interrupted=runner.RunAsync("/bin/sh",["-c","touch \"$0\"; exit 130",marker],null,TimeSpan.FromSeconds(30),late.Token);
        while(!File.Exists(marker))await Task.Delay(5);
        late.CancelAfter(30);await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>interrupted);
    }
    [Fact]public void OnlyMacSystemAliasesMayAppearAsLinksInPaths()
    {
        if(OperatingSystem.IsWindows())return;
        string real=Path.Combine(root,"real"),link=Path.Combine(root,"link");Directory.CreateDirectory(real);Directory.CreateSymbolicLink(link,real);
        Assert.Throws<AppException>(()=>SafePath.Under(link,"file.txt"));Assert.Throws<AppException>(()=>SafePath.Under(root,"link/file.txt"));
        if(!OperatingSystem.IsMacOS())return;
        Assert.Equal("/tmp/cuebridge/file.txt",SafePath.Under("/tmp/cuebridge","file.txt"));Assert.Equal("/var/tmp/file.txt",SafePath.Under("/var/tmp","file.txt"));
    }
    [Fact]public void ToolSearchSkipsNonExecutableFilesAndCoversHomebrew()
    {
        if(OperatingSystem.IsWindows())return;
        string tool=Path.Combine(root,"tool");File.WriteAllText(tool,"#!/bin/sh\n");File.SetUnixFileMode(tool,UnixFileMode.UserRead|UnixFileMode.UserWrite);
        Assert.False(ToolRegistry.IsExecutable(tool));File.SetUnixFileMode(tool,UnixFileMode.UserRead|UnixFileMode.UserExecute);Assert.True(ToolRegistry.IsExecutable(tool));
        var folders=ToolRegistry.SearchFolders("/usr/bin:/bin").ToArray();Assert.Equal(["/usr/bin","/bin"],folders[..2]);
        Assert.Equal(OperatingSystem.IsMacOS(),folders.Contains("/opt/homebrew/bin"));
    }
    [Fact]public async Task SecretStoreCanaryNeverEntersSettingsOrDatabase()
    {var secret=new OsSecretStore(new ProcessRunner()){SessionOnly=true};string canary="secret-canary-"+Guid.NewGuid();await secret.WriteAsync(Provider.OpenAI,canary,default);Assert.Equal(canary,await secret.ReadAsync(Provider.OpenAI,default));await new SettingsStore(paths).WriteAsync(SettingsStore.Default(),default);Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Assert.DoesNotContain(canary,Encoding.UTF8.GetString(await File.ReadAllBytesAsync(factory.DatabasePath)));Assert.DoesNotContain(canary,await File.ReadAllTextAsync(Path.Combine(paths.Config,"settings.json")));await secret.DeleteAsync(Provider.OpenAI,default);Assert.Null(await secret.ReadAsync(Provider.OpenAI,default));}
    public void Dispose(){Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
}
