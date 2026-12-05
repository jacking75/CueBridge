using Microsoft.Extensions.DependencyInjection;
using CueBridge.Application.Abstractions;
using CueBridge.Application.Analysis;
using CueBridge.Application.Pipelines;
using CueBridge.Application.Queue;
using CueBridge.Application.Translation;
using CueBridge.Application.Transcription;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Tools;
using CueBridge.Infrastructure.YouTube;
using CueBridge.Infrastructure.Media;
using CueBridge.Infrastructure.Stt;
using CueBridge.Infrastructure.Security;
using CueBridge.Infrastructure.Ai;
using CueBridge.Desktop.Services;
using CueBridge.Desktop.ViewModels;
namespace CueBridge.Desktop;
public sealed class CompositionRoot : IAsyncDisposable
{
    private readonly ServiceProvider services;
    private readonly SingleInstanceGuard guard;
    public ShellViewModel Shell => services.GetRequiredService<ShellViewModel>();
    public JobCoordinator Coordinator => services.GetRequiredService<JobCoordinator>();
    public CompositionRoot(string? profile=null,ILocalLlmService? localLlm=null)
    {
        var paths=new AppPaths(profile); guard=new SingleInstanceGuard(paths);
        var sc=new ServiceCollection(); sc.AddSingleton(paths); sc.AddSingleton(new SemaphoreSlim(1,1));
        sc.AddSingleton<SqliteConnectionFactory>(); sc.AddSingleton<IJobRepository,SqliteJobRepository>(); sc.AddSingleton<IRequestLedger,SqliteRequestLedger>();
        sc.AddSingleton<IArtifactStore,ArtifactStore>(); sc.AddSingleton<IOutputCommitter,OutputCommitter>(); sc.AddSingleton<CleanupService>(); sc.AddSingleton<ProcessRunner>(); sc.AddSingleton<ToolRegistry>(); sc.AddSingleton<SettingsStore>();
        sc.AddSingleton<IContentCache,ContentCache>();
        sc.AddSingleton<YtDlpAdapter>(); sc.AddSingleton<XMediaAdapter>(); sc.AddSingleton<IMetadataSource,PlatformMetadataSource>();
        sc.AddSingleton<IPostMediaDownloader>(s=>s.GetRequiredService<XMediaAdapter>());
        sc.AddSingleton<ISubtitleSource>(s=>s.GetRequiredService<YtDlpAdapter>()); sc.AddSingleton<IMediaDownloader>(s=>s.GetRequiredService<YtDlpAdapter>());
        sc.AddSingleton<IMediaProcessor,FfmpegAdapter>(); sc.AddSingleton<ILocalTranscriber,WhisperCppAdapter>(); sc.AddSingleton<ISecretStore,OsSecretStore>();
        sc.AddSingleton(new HttpClient(new HttpClientHandler { AllowAutoRedirect=false }) { Timeout=TimeSpan.FromMinutes(5) });
        sc.AddSingleton(s=>new YtDlpUpdater(YtDlpUpdater.CreateHttpClient(),s.GetRequiredService<ToolRegistry>(),s.GetRequiredService<ProcessRunner>(),paths,s.GetRequiredService<SettingsStore>()));
        sc.AddSingleton<ToolInstaller>();sc.AddSingleton<LocalModelManager>();
        sc.AddSingleton<OllamaClient>();sc.AddSingleton<ILocalLlmService>(s=>localLlm??s.GetRequiredService<OllamaClient>());
        sc.AddSingleton<IAiGateway,AiGateway>(); sc.AddSingleton<RemoteCallGate>(); sc.AddSingleton<TranslationService>(); sc.AddSingleton<TranscriptionService>();
        sc.AddSingleton<IExecutionPreflight,ExecutionPreflight>();
        sc.AddSingleton<IJobPipeline,JobPipeline>(); sc.AddSingleton<JobCoordinator>(); sc.AddSingleton<AnalyzeLinksHandler>();
        sc.AddSingleton<DialogService>(); sc.AddSingleton<MediaPreviewService>(); sc.AddSingleton<ShellViewModel>();
        services=sc.BuildServiceProvider(); services.GetRequiredService<SqliteConnectionFactory>().Initialize();
        var settings=services.GetRequiredService<SettingsStore>().Read();
        foreach(var (id,path) in settings.ToolPaths ?? []) { if(File.Exists(path)) services.GetRequiredService<ToolRegistry>().SetPath(id,path); }
    }
    public async ValueTask DisposeAsync() { Shell.Settings.CancelLocalModelDownloadCommand.Execute(null);await Coordinator.DisposeAsync(); services.GetRequiredService<MediaPreviewService>().Dispose(); guard.Dispose(); await services.DisposeAsync(); }
}
