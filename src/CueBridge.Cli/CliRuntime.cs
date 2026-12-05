using CueBridge.Application.Abstractions;
using CueBridge.Application.Pipelines;
using CueBridge.Application.Transcription;
using CueBridge.Application.Translation;
using CueBridge.Infrastructure.Ai;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Media;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Security;
using CueBridge.Infrastructure.Stt;
using CueBridge.Infrastructure.Tools;
using CueBridge.Infrastructure.YouTube;

namespace CueBridge.Cli;

public sealed class CliRuntime : IDisposable
{
    private readonly HttpClient http;
    private readonly HttpClient updateHttp = YtDlpUpdater.CreateHttpClient();
    public AppPaths Paths { get; }
    public SqliteJobRepository Jobs { get; }
    public SqliteRequestLedger Ledger { get; }
    public ArtifactStore Artifacts { get; }
    public OutputCommitter Output { get; }
    public ToolRegistry Tools { get; }
    public IMetadataSource Metadata { get; }
    public IJobPipeline Pipeline { get; }

    public CliRuntime(string profile, HttpClient? client = null)
    {
        Paths = new(profile);
        var database = new SqliteConnectionFactory(Paths); database.Initialize();
        Jobs = new(database); Ledger = new(database); Artifacts = new(Paths); Output = new(database,Artifacts);
        var runner = new ProcessRunner(); Tools = new(runner);
        foreach (var (id,path) in new SettingsStore(Paths).Read().ToolPaths ?? []) if(File.Exists(path)) Tools.SetPath(id,path);
        http = client ?? new HttpClient(new HttpClientHandler { AllowAutoRedirect=false }) { Timeout=TimeSpan.FromMinutes(5) };
        var youtube = new YtDlpAdapter(runner,Tools,new YtDlpUpdater(updateHttp,Tools,runner,Paths,new SettingsStore(Paths))); var x = new XMediaAdapter(http);
        Metadata = new PlatformMetadataSource(youtube,x);
        var processor = new FfmpegAdapter(runner,Tools);
        var secrets = new AgentSecretStore(new OsSecretStore(runner)); var ai = new AiGateway(http,secrets);
        var gate = new RemoteCallGate(Ledger);
        Pipeline = new JobPipeline(Metadata,youtube,youtube,processor,Artifacts,Output,
            new TranslationService(ai,Artifacts,gate,new ContentCache(Paths)),
            new TranscriptionService(processor,new WhisperCppAdapter(runner,Artifacts),ai,Artifacts,gate),
            new ExecutionPreflight(Tools,ai,secrets,Artifacts),x);
    }
    public void Dispose() { http.Dispose(); updateHttp.Dispose(); }
}
