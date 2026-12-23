using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CueBridge.Cli;
using CueBridge.Domain.Jobs;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;

namespace CueBridge.Cli.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string profile=Path.Combine(Path.GetTempPath(),"CueBridge-cli-tests",Guid.NewGuid().ToString("N"));
    private readonly Handler handler=new();
    private CliHost Host=>new(p=>new CliRuntime(p,new HttpClient(handler,false)));
    private string Request=>JsonSerializer.Serialize(new AgentRequest("https://x.com/user/status/123",Path.Combine(profile,"output"),new XMediaOptions(true,false)),CliHost.Json);
    private async Task<(int Exit,JsonElement Json,string Progress)> Invoke(string[] args,string? request=null,CancellationToken ct=default)
    {
        using var output=new StringWriter();using var progress=new StringWriter();
        int exit=await Host.RunAsync([..args,"--profile",profile],new StringReader(request ?? ""),output,progress,ct);
        using var doc=JsonDocument.Parse(output.ToString());
        Assert.Equal(1,doc.RootElement.GetProperty("schemaVersion").GetInt32());
        return (exit,doc.RootElement.Clone(),progress.ToString());
    }
    [Theory]
    [InlineData("nonsense")][InlineData("run","--requset","-")][InlineData("inspect","--url")]
    [InlineData("run","--request","-","--id","bad-id")]
    [InlineData("inspect","--url","https://x.com/user/status/123","--timeout-seconds","0")]
    public async Task InvalidArgumentsAlwaysReturnJson(params string[] args)
    {
        var result=await Invoke(args,Request);Assert.Equal(2,result.Exit);Assert.False(result.Json.GetProperty("ok").GetBoolean());
    }
    [Fact] public async Task ValidateIsOfflineAndRejectsUnknownFieldsAndMissingOptions()
    {
        var good=await Invoke(["validate","--request","-"],Request);
        Assert.Equal(0,good.Exit);Assert.Equal(0,handler.Calls);
        Assert.Equal("DownloadPostMedia",good.Json.GetProperty("data").GetProperty("plan")[1].GetString());
        foreach(string invalid in new[]{"{}",Request.Replace("\"images\"","\"imagse\""),Request.Replace("\"x-media\"","\"unknown\"")})
        {
            var result=await Invoke(["validate","--request","-"],invalid);Assert.Equal(2,result.Exit);
        }
    }
    [Fact] public async Task ValidateAcceptsVideoSectionAndRejectsReversedRange()
    {
        string Section(int start,int end)=>$$$"""{"url":"https://youtu.be/abcdefghijk","outputDirectory":{{{JsonSerializer.Serialize(Path.Combine(profile,"output"))}}},"options":{"kind":"video","startSeconds":{{{start}}},"endSeconds":{{{end}}}}}""";
        var good=await Invoke(["validate","--request","-"],Section(60,90));
        Assert.Equal(0,good.Exit);
        var options=good.Json.GetProperty("data").GetProperty("snapshot").GetProperty("options");
        Assert.Equal(60,options.GetProperty("startSeconds").GetInt32());Assert.Equal(90,options.GetProperty("endSeconds").GetInt32());
        var reversed=await Invoke(["validate","--request","-"],Section(90,60));
        Assert.Equal(3,reversed.Exit);Assert.Equal("NeedsSelection",reversed.Json.GetProperty("error").GetProperty("code").GetString());
    }
    [Fact] public async Task RunPersistsAndIdempotencyDoesNotDownloadAgain()
    {
        string id=Guid.NewGuid().ToString();
        var first=await Invoke(["run","--request","-","--id",id],Request);
        Assert.Equal(0,first.Exit);Assert.Equal("Completed",first.Json.GetProperty("state").GetString());
        Assert.Equal(id,first.Json.GetProperty("jobId").GetString());
        var file=first.Json.GetProperty("data").GetProperty("outputs")[0];
        Assert.True(file.GetProperty("exists").GetBoolean());Assert.Equal(3,file.GetProperty("bytes").GetInt64());
        Assert.Equal(64,file.GetProperty("sha256").GetString()!.Length);
        Assert.Contains("DownloadPostMedia",first.Progress);
        int calls=handler.Calls;
        var second=await Invoke(["run","--request","-","--id",id],Request);Assert.Equal(0,second.Exit);Assert.Equal(calls,handler.Calls);
        var conflict=await Invoke(["run","--request","-","--id",id],Request.Replace("\"images\": true","\"images\": false").Replace("\"videos\": false","\"videos\": true"));
        Assert.Equal(3,conflict.Exit);Assert.Equal("IdConflict",conflict.Json.GetProperty("error").GetProperty("code").GetString());
        var status=await Invoke(["status","--id",id]);Assert.Equal(0,status.Exit);
        var list=await Invoke(["list"]);Assert.Single(list.Json.GetProperty("data").EnumerateArray());
    }
    [Fact] public async Task FailureAndRetryOnlyExecuteRequestedJob()
    {
        string id=Guid.NewGuid().ToString();handler.FailMedia=true;
        var failed=await Invoke(["run","--request","-","--id",id],Request);
        Assert.Equal(1,failed.Exit);Assert.Equal("Failed",failed.Json.GetProperty("state").GetString());
        var repeated=await Invoke(["run","--request","-","--id",id],Request);Assert.Equal(3,repeated.Exit);
        using(var runtime=new CliRuntime(profile,new HttpClient(handler,false)))
            await runtime.Jobs.AddAsync(new Job(Guid.NewGuid(),0,JobState.Queued,1,new AgentRequest("https://x.com/user/status/456",Path.Combine(profile,"output"),new XMediaOptions(true,false)).Snapshot(),"unrelated"));
        handler.FailMedia=false;
        var retry=await Invoke(["retry","--id",id]);Assert.Equal(0,retry.Exit);
        using(var runtime=new CliRuntime(profile,new HttpClient(handler,false)))
            Assert.Equal(JobState.Queued,(await runtime.Jobs.ListAsync()).Single(j=>j.Title=="unrelated").State);
    }
    [Fact] public async Task ProfileLockPreventsAnotherWriterButStatusCanPoll()
    {
        var paths=new AppPaths(profile);using var guard=new SingleInstanceGuard(paths);
        var locked=await Invoke(["run","--request","-"],Request);
        Assert.Equal(3,locked.Exit);Assert.Equal("ProfileBusy",locked.Json.GetProperty("error").GetProperty("code").GetString());
        var list=await Invoke(["list"]);Assert.Equal(0,list.Exit);
    }
    [Fact] public async Task CancellationPersistsAndRemovesPartialFiles()
    {
        handler.CancelMedia=true;using var cancel=new CancellationTokenSource();handler.Cancel=cancel;
        var result=await Invoke(["run","--request","-"],Request,cancel.Token);
        Assert.Equal(130,result.Exit);Assert.Equal("Cancelled",result.Json.GetProperty("state").GetString());
        Assert.Empty(Directory.GetFiles(profile,"*.part",SearchOption.AllDirectories));
    }
    [Fact] public async Task TimeoutPersistsCancellation()
    {
        handler.BlockMedia=true;
        var result=await Invoke(["run","--request","-","--timeout-seconds","1"],Request);
        Assert.Equal(124,result.Exit);Assert.Equal("Cancelled",result.Json.GetProperty("state").GetString());
    }
    [Fact] public async Task InterruptedRemoteRequestNeedsExplicitAcknowledgment()
    {
        var id=Guid.NewGuid();
        using(var runtime=new CliRuntime(profile,new HttpClient(handler,false)))
        {
            var job=new Job(id,0,JobState.Queued,1,new AgentRequest("https://x.com/user/status/123",Path.Combine(profile,"output"),new XMediaOptions(true,false)).Snapshot(),"recovered");
            await runtime.Jobs.AddAsync(job);
            var running=job.Transition(JobState.Preflighting);await runtime.Jobs.SaveAsync(running,job.Revision);
            var request=new CueBridge.Application.Abstractions.RemoteReservation(Guid.NewGuid(),id,Provider.OpenAI,"model","translation","chunk",0.01m);
            await runtime.Ledger.ReserveAsync(request,1,default);await runtime.Ledger.SetStatusAsync(request.Id,"Sent",null,default);
        }
        var blocked=await Invoke(["retry","--id",id.ToString()]);Assert.Equal(3,blocked.Exit);
        Assert.Equal("UnknownRemoteOutcome",blocked.Json.GetProperty("error").GetProperty("code").GetString());
        var retry=await Invoke(["retry","--id",id.ToString(),"--acknowledge-unknown"]);Assert.Equal(0,retry.Exit);
    }
    [Fact] public async Task CorruptArtifactsStillProduceJsonErrors()
    {
        var id=Guid.NewGuid();
        Assert.Equal(0,(await Invoke(["run","--request","-","--id",id.ToString()],Request)).Exit);
        using(var runtime=new CliRuntime(profile,new HttpClient(handler,false)))
            await File.WriteAllTextAsync(Path.Combine(runtime.Artifacts.Workspace(id),"outputs.json"),"broken json");
        var result=await Invoke(["status","--id",id.ToString()]);
        Assert.Equal(1,result.Exit);Assert.Equal("ArtifactCorrupt",result.Json.GetProperty("error").GetProperty("code").GetString());
    }
    [Fact] public async Task AgentKeysPreferEnvironmentAndNeverWriteToFallback()
    {
        var fallback=new MemorySecrets();
        var keys=new AgentSecretStore(fallback,name=>name=="CUEBRIDGE_OPENAI_API_KEY"?"test-environment-canary":null);
        Assert.Equal("test-environment-canary",await keys.ReadAsync(Provider.OpenAI,default));
        Assert.Equal("test-os-canary",await keys.ReadAsync(Provider.Anthropic,default));
        Assert.Equal(0,fallback.Writes);
    }
    private sealed class MemorySecrets : CueBridge.Application.Abstractions.ISecretStore
    {
        public int Writes;public string Mode=>"test";
        public Task<string?> ReadAsync(Provider provider,CancellationToken ct)=>Task.FromResult<string?>("test-os-canary");
        public Task WriteAsync(Provider provider,string key,CancellationToken ct){Writes++;return Task.CompletedTask;}
        public Task DeleteAsync(Provider provider,CancellationToken ct)=>Task.CompletedTask;
    }
    private sealed class Handler : HttpMessageHandler
    {
        public int Calls;public bool FailMedia,CancelMedia,BlockMedia;public CancellationTokenSource? Cancel;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Calls++;
            if(request.RequestUri!.Host=="cdn.syndication.twimg.com") return new(HttpStatusCode.OK){Content=new StringContent("""
                {"text":"test","mediaDetails":[{"type":"photo","media_url_https":"https://pbs.twimg.com/media/test.jpg"}]}
                """)};
            if(BlockMedia)await Task.Delay(10000,ct);
            if(CancelMedia){Cancel!.Cancel();ct.ThrowIfCancellationRequested();}
            var response=new HttpResponseMessage(FailMedia?HttpStatusCode.ServiceUnavailable:HttpStatusCode.OK){Content=new ByteArrayContent([1,2,3])};
            response.Content.Headers.ContentType=new MediaTypeHeaderValue("image/jpeg");return response;
        }
    }
    public void Dispose(){handler.Dispose();Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(profile))Directory.Delete(profile,true);}
}
