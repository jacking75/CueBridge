using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using CueBridge.Application.Planning;
using CueBridge.Application.Translation;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Infrastructure.Platform;

namespace CueBridge.Cli;

public sealed record AgentRequest(string Url, string OutputDirectory, PurposeOptions Options,
    string? Title = null, Dictionary<string,string>? Glossary = null, ConflictPolicy Conflict = ConflictPolicy.Rename, int SchemaVersion = 1)
{
    public JobOptionsSnapshot Snapshot()
    {
        if (SchemaVersion != 1 || string.IsNullOrWhiteSpace(Url) || string.IsNullOrWhiteSpace(OutputDirectory) || Options is null)
            throw new AppException("InvalidRequest","schemaVersion=1, url, outputDirectory, options가 필요하다.");
        PurposeOptions options = Options;
        if (Glossary is not null)
        {
            if (options is not SubtitleOptions s) throw new AppException("InvalidRequest","glossary는 자막 작업에서만 지원한다.");
            if (Glossary.Any(p=>p.Value is null || p.Key.Contains('\n') || p.Key.Contains('\t') || p.Value.Contains('\n') || p.Value.Contains('\t')))
                throw new AppException("InvalidRequest","용어집 항목에 탭·줄바꿈을 사용할 수 없다.");
            _ = GlossaryService.Parse(string.Join('\n',Glossary.Select(p=>$"{p.Key}\t{p.Value}")));
            options = s with { GlossaryHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(Glossary))) };
        }
        else if (options is SubtitleOptions { GlossaryHash: not null }) throw new AppException("InvalidRequest","glossaryHash 대신 glossary 객체를 제공해야 한다.");
        var snapshot = new JobOptionsSnapshot(VideoUrl.Parse(Url),new(OutputDirectory,Conflict),options);
        snapshot.Validate(); return snapshot;
    }
}

public sealed class CliHost(Func<string,CliRuntime>? runtimeFactory = null)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented=true, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter(allowIntegerValues:false)}
    };
    private static readonly Dictionary<string,string[]> Allowed = new()
    {
        ["help"]=[], ["inspect"]=["url"], ["validate"]=["request"], ["run"]=["request","id"],
        ["retry"]=["id","acknowledge-unknown"], ["status"]=["id"], ["list"]=[], ["doctor"]=[]
    };

    public async Task<int> RunAsync(string[] args, TextReader input, TextWriter stdout, TextWriter stderr, CancellationToken ct=default)
    {
        Guid? jobId=null; CliRuntime? runtime=null; CancellationTokenSource? deadline=null;
        object? data=null; string? state=null;
        try
        {
            string command=args.Length==0 || args[0] is "--help" or "-h" ? "help" : args[0];
            if (!Allowed.TryGetValue(command,out var permitted)) throw new AppException("InvalidArguments","알 수 없는 명령이다. help를 실행해야 한다.");
            var flags=Parse(args.Skip(1).ToArray(),permitted);
            if (command=="help")
            {
                data=new { commands=Allowed.Keys, protocolVersion=1,
                    usage="CueBridge.Cli <command> [--profile absolute-path] [--tools tools.json] [--timeout-seconds 3600]",
                    request="run|validate --request file.json|-; inspect --url URL; status|retry --id GUID",
                    manual="docs/코딩-에이전트-매뉴얼.md" };
            }
            else
            {
                int seconds=flags.TryGetValue("timeout-seconds",out var time) && int.TryParse(time,out var parsed) && parsed is >0 and <=86400 ? parsed : 3600;
                if (flags.ContainsKey("timeout-seconds") && (!int.TryParse(time,out parsed) || parsed is <=0 or >86400)) throw new AppException("InvalidArguments","timeout-seconds는 1~86400 정수여야 한다.");
                deadline=CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
                var token=deadline.Token;
                if (command=="validate")
                {
                    var request=await RequestAsync(Required(flags,"request"),input,token);
                    var snapshot=request.Snapshot(); data=new { snapshot,plan=ExecutionPlanBuilder.Build(snapshot) };
                }
                else
                {
                    string profile=flags.GetValueOrDefault("profile") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CueBridge.Agent");
                    if (!Path.IsPathFullyQualified(profile)) throw new AppException("InvalidArguments","profile은 절대 경로여야 한다.");
                    // Acquire before initializing or recovering a shared profile. Read commands may poll a running job.
                    using var guard=command is "run" or "retry" ? Lock(profile) : null;
                    runtime=(runtimeFactory ?? (p=>new CliRuntime(p)))(profile);
                    if (flags.TryGetValue("tools",out var toolFile))
                    {
                        var paths=JsonSerializer.Deserialize<Dictionary<string,string>>(await File.ReadAllTextAsync(toolFile,token),Json) ?? throw new JsonException();
                        foreach(var (id,path) in paths) runtime.Tools.SetPath(id,path);
                    }
                    switch(command)
                    {
                        case "inspect": data=await runtime.Metadata.InspectAsync(VideoUrl.Parse(Required(flags,"url")),token); break;
                        case "doctor":
                            var tools=new List<object>();
                            foreach(string id in new[]{"yt-dlp","ffmpeg","ffprobe","node","whisper-cli"}) tools.Add(await runtime.Tools.InspectAsync(id,token));
                            data=new { profile=runtime.Paths.Data,tools }; break;
                        case "list": data=await runtime.Jobs.ListAsync(token); break;
                        case "status":
                            jobId=Id(Required(flags,"id")); var found=await FindAsync(runtime,jobId.Value,token);
                            state=found.State.ToString(); data=await DetailsAsync(runtime,found,token); break;
                        case "run":
                            var request=await RequestAsync(Required(flags,"request"),input,token); var snapshot=request.Snapshot();
                            jobId=flags.TryGetValue("id",out var explicitId) ? Id(explicitId) : Guid.NewGuid();
                            await runtime.Jobs.RecoverAsync(token); await runtime.Output.RecoverAsync(token);
                            var existing=(await runtime.Jobs.ListAsync(token)).FirstOrDefault(j=>j.Id==jobId);
                            if(existing is not null)
                            {
                                if(existing.Snapshot.Hash!=snapshot.Hash || existing.Title!=(request.Title ?? snapshot.Source.VideoId))
                                    throw new AppException("IdConflict","이 작업 ID는 다른 요청에 사용되었다.");
                                state=existing.State.ToString(); data=await DetailsAsync(runtime,existing,token);
                                if(existing.State is not (JobState.Completed or JobState.CompletedWithWarnings))
                                    throw new AppException("ExistingJob","이미 있는 작업이다. status 확인 후 retry를 명시적으로 실행해야 한다.");
                                break;
                            }
                            var job=new Job(jobId.Value,0,JobState.Queued,1,snapshot,request.Title ?? snapshot.Source.VideoId);
                            if(request.Glossary is not null && snapshot.Options is SubtitleOptions s)
                                await runtime.Artifacts.WriteJsonAsync(job.Id,$"input/glossary-{s.GlossaryHash}.json",request.Glossary,token);
                            await runtime.Jobs.AddAsync(job,token);
                            job=await FindAsync(runtime,job.Id,token);
                            job=await ExecuteAsync(runtime,job,stderr,token);
                            state=job.State.ToString(); data=await DetailsAsync(runtime,job,CancellationToken.None); break;
                        case "retry":
                            jobId=Id(Required(flags,"id"));
                            await runtime.Jobs.RecoverAsync(token); await runtime.Output.RecoverAsync(token);
                            var retry=await FindAsync(runtime,jobId.Value,token);
                            if(retry.State is not (JobState.Interrupted or JobState.Paused or JobState.Failed or JobState.Cancelled or JobState.NeedsSelection or JobState.NeedsBudgetConfirmation or JobState.RetryWaiting or JobState.Queued))
                                throw new AppException("InvalidState","이 상태의 작업은 재시도할 수 없다.");
                            if(await runtime.Ledger.HasUnknownAsync(retry.Id,token))
                            {
                                if(!flags.ContainsKey("acknowledge-unknown")) throw new AppException("UnknownRemoteOutcome","중복 과금 가능성을 확인한 뒤 --acknowledge-unknown을 명시해야 한다.");
                                await runtime.Ledger.AcknowledgeUnknownAsync(retry.Id,token);
                            }
                            var queued=retry.Transition(JobState.Queued); await runtime.Jobs.SaveAsync(queued,retry.Revision,token);
                            var finished=await ExecuteAsync(runtime,queued,stderr,token);
                            state=finished.State.ToString(); data=await DetailsAsync(runtime,finished,CancellationToken.None); break;
                    }
                }
            }
            await WriteAsync(stdout,new { schemaVersion=1,ok=true,command,jobId,state,data,error=(object?)null }); return 0;
        }
        catch(Exception ex)
        {
            int exit=ex is OperationCanceledException ? ct.IsCancellationRequested ? 130 : 124 : ex is AppException { Code:"InvalidArguments" or "InvalidRequest" } or JsonException or ArgumentException ? 2 : ex is AppException { Code:"NeedsSelection" or "Budget" or "UnknownRemoteOutcome" or "ExistingJob" or "IdConflict" or "InvalidState" or "ProfileBusy" } ? 3 : 1;
            string code=ex is OperationCanceledException ? exit==130 ? "Cancelled" : "Timeout" : ex is AppException app ? app.Code : ex is JsonException or ArgumentException ? "InvalidRequest" : ex is IOException or UnauthorizedAccessException ? "FileError" : "Unexpected";
            if(runtime is not null && jobId is not null)
            {
                try
                {
                    var job=(await runtime.Jobs.ListAsync(CancellationToken.None)).FirstOrDefault(j=>j.Id==jobId);
                    if(job is not null) { state=job.State.ToString(); data=await DetailsAsync(runtime,job,CancellationToken.None); }
                }
                catch(Exception) { /* Preserve the original error and JSON envelope even if stored artifacts are corrupt. */ }
            }
            await WriteAsync(stdout,new { schemaVersion=1,ok=false,command=args.FirstOrDefault(),jobId,state,data,
                error=new { code,message=ex is AppException appError ? appError.Message : code=="InvalidRequest" ? "요청 JSON·옵션 형식을 확인해야 한다." : Errors.Safe(ex),retryable=ex is AppException { Retryable:true } } });
            return exit;
        }
        finally { deadline?.Dispose(); runtime?.Dispose(); }
    }

    private static async Task<Job> ExecuteAsync(CliRuntime runtime,Job job,TextWriter progress,CancellationToken ct)
    {
        async Task Save(Job next) { await runtime.Jobs.SaveAsync(next,job.Revision,CancellationToken.None); job=next; }
        try
        {
            await Save(job.Transition(JobState.Preflighting) with { Attempt=job.Attempt+1 });
            ct.ThrowIfCancellationRequested(); job.Snapshot.Validate();
            if(await runtime.Ledger.HasUnknownAsync(job.Id,ct)) throw new AppException("UnknownRemoteOutcome","과금 불명 요청이 있다.");
            await Save(job.Transition(JobState.Running));
            var result=await runtime.Pipeline.RunAsync(job,async step=>
            {
                ct.ThrowIfCancellationRequested(); await Save(job with { Revision=job.Revision+1,Step=step });
                await progress.WriteLineAsync(JsonSerializer.Serialize(new { jobId=job.Id,step }));
            },ct);
            await Save(job.Transition(result.Warnings ? JobState.CompletedWithWarnings : JobState.Completed)); return job;
        }
        catch(OperationCanceledException)
        {
            await Save(job.Transition(JobState.Cancelling)); await Save(job.Transition(JobState.Cancelled)); throw;
        }
        catch(Exception ex)
        {
            string code=ex is AppException app ? app.Code : "Unexpected";
            var state=code=="Budget" ? JobState.NeedsBudgetConfirmation : code is "NeedsSelection" or "ProviderAuth" or "ModelUnavailable" or "UnknownRemoteOutcome" or "SecretStore" ? JobState.NeedsSelection : JobState.Failed;
            await Save(job.Transition(state,code)); throw;
        }
    }
    private static FileStream Lock(string profile)
    {
        Directory.CreateDirectory(profile);
        try { return new FileStream(Path.Combine(profile,".instance.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
        catch(IOException) { throw new AppException("ProfileBusy","이 프로필에서 다른 GUI/CLI가 실행 중이다. 별도 프로필을 사용하거나 완료를 기다려야 한다."); }
    }
    private static async Task<object> DetailsAsync(CliRuntime runtime,Job job,CancellationToken ct)
    {
        var outputs=await runtime.Artifacts.ReadJsonAsync<List<string>>(job.Id,"outputs.json",ct) ?? [];
        var files=new List<object>();
        foreach(string path in outputs)
        {
            bool exists=File.Exists(path);
            files.Add(new { path,exists,bytes=exists ? new FileInfo(path).Length : (long?)null,sha256=exists ? await runtime.Artifacts.HashAsync(path,ct) : null });
        }
        return new { job,outputs=files,estimatedUsd=await runtime.Ledger.TotalAsync(job.Id,ct),unknownRemoteOutcome=await runtime.Ledger.HasUnknownAsync(job.Id,ct),workspace=runtime.Artifacts.Workspace(job.Id) };
    }
    private static async Task<Job> FindAsync(CliRuntime runtime,Guid id,CancellationToken ct) =>
        (await runtime.Jobs.ListAsync(ct)).FirstOrDefault(j=>j.Id==id) ?? throw new AppException("JobNotFound","작업 ID를 찾을 수 없다.");
    private static async Task<AgentRequest> RequestAsync(string path,TextReader input,CancellationToken ct)
    {
        string text=path=="-" ? await input.ReadToEndAsync(ct) : await File.ReadAllTextAsync(path,ct);
        return JsonSerializer.Deserialize<AgentRequest>(text,Json) ?? throw new AppException("InvalidRequest","요청 JSON이 비어 있다.");
    }
    private static Guid Id(string value) => Guid.TryParse(value,out var id) && id!=Guid.Empty ? id : throw new AppException("InvalidArguments","유효한 작업 GUID가 필요하다.");
    private static string Required(Dictionary<string,string> flags,string key) => flags.GetValueOrDefault(key) ?? throw new AppException("InvalidArguments",$"--{key}가 필요하다.");
    private static Dictionary<string,string> Parse(string[] args,string[] permitted)
    {
        var flags=new Dictionary<string,string>(StringComparer.Ordinal);
        for(int i=0;i<args.Length;i++)
        {
            if(!args[i].StartsWith("--",StringComparison.Ordinal)) throw new AppException("InvalidArguments","옵션은 --name value 형식이어야 한다.");
            string name=args[i][2..];
            if(!permitted.Contains(name) && name is not ("profile" or "tools" or "timeout-seconds")) throw new AppException("InvalidArguments",$"지원하지 않는 옵션: --{name}");
            string value="true";
            if(name!="acknowledge-unknown")
            {
                if(++i==args.Length || args[i].StartsWith("--",StringComparison.Ordinal)) throw new AppException("InvalidArguments",$"--{name} 값이 필요하다.");
                value=args[i];
            }
            if(!flags.TryAdd(name,value)) throw new AppException("InvalidArguments",$"중복 옵션: --{name}");
        }
        return flags;
    }
    private static Task WriteAsync(TextWriter writer,object response)=>writer.WriteLineAsync(JsonSerializer.Serialize(response,Json));
}
