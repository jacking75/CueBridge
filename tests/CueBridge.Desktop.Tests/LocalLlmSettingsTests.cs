using Avalonia.Headless.XUnit;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;

namespace CueBridge.Desktop.Tests;

public sealed class LocalLlmSettingsTests
{
    private static string Profile() => Path.Combine(Path.GetTempPath(), "CueBridge-local-ui", Guid.NewGuid().ToString("N"));

    [AvaloniaFact]
    public async Task LocalIsDefaultAndMissingModelDownloadsOnlyAfterButtonPress()
    {
        var service=new LocalModels();
        await using var root=new CompositionRoot(Profile(),service);
        var settings=root.Shell.Settings;
        Assert.Equal(Provider.Local,settings.Provider);
        Assert.Equal(LocalAiDefaults.Model,settings.DefaultModel);
        Assert.Equal(Provider.Local,root.Shell.Subtitles.Provider);
        Assert.Equal(LocalAiDefaults.Model,root.Shell.Subtitles.TranslationModel);
        Assert.False(settings.SaveKeyCommand.CanExecute(null));
        await settings.RefreshLocalModelCommand.ExecuteAsync(null);
        Assert.False(settings.IsLocalModelInstalled);
        Assert.True(settings.DownloadLocalModelCommand.CanExecute(null));
        Assert.Equal(0,service.Downloads);
        await settings.DownloadLocalModelCommand.ExecuteAsync(null);
        Assert.Equal(1,service.Downloads);
        Assert.True(settings.IsLocalModelInstalled);
        Assert.False(settings.DownloadLocalModelCommand.CanExecute(null));
        Assert.False(settings.IsDownloadingLocalModel);
        Assert.Equal(100,settings.LocalModelDownloadPercent);
        await settings.DownloadLocalModelCommand.ExecuteAsync(null);
        Assert.Equal(1,service.Downloads);
    }

    [AvaloniaFact]
    public async Task InstalledModelDoesNotDownloadAgainAndResetPersistsLocalDefaults()
    {
        var service=new LocalModels{Installed=true};
        await using var root=new CompositionRoot(Profile(),service);
        var settings=root.Shell.Settings;
        await settings.RefreshLocalModelCommand.ExecuteAsync(null);
        Assert.True(settings.IsLocalModelInstalled);
        Assert.False(settings.CanDownloadLocalModel);
        settings.Provider=Provider.OpenAI;
        Assert.True(settings.IsRemoteProvider);
        Assert.True(settings.SaveKeyCommand.CanExecute(null));
        settings.ResetCommand.Execute(null);
        await settings.ApplyCommand.ExecuteAsync(null);
        Assert.Equal(Provider.Local,settings.CurrentSaved.Provider);
        Assert.Equal(LocalAiDefaults.Model,settings.CurrentSaved.TranslationModel);
        Assert.Equal(Provider.Local,root.Shell.Subtitles.Provider);
        Assert.Equal(LocalAiDefaults.Model,root.Shell.Subtitles.TranslationModel);
        Assert.Equal(0,service.Downloads);
    }

    [AvaloniaFact]
    public async Task UnavailableOllamaShowsSetupAndFailedDownloadCanRetry()
    {
        var service=new LocalModels{Offline=true};
        await using var root=new CompositionRoot(Profile(),service);
        var settings=root.Shell.Settings;
        await settings.RefreshLocalModelCommand.ExecuteAsync(null);
        Assert.True(settings.OllamaUnavailable);
        Assert.False(settings.CanDownloadLocalModel);
        service.Offline=false;
        await settings.RefreshLocalModelCommand.ExecuteAsync(null);
        Assert.False(settings.OllamaUnavailable);
        Assert.True(settings.CanDownloadLocalModel);
        service.FailDownload=true;
        await settings.DownloadLocalModelCommand.ExecuteAsync(null);
        Assert.False(settings.IsLocalModelInstalled);
        Assert.True(settings.CanDownloadLocalModel);
        service.FailDownload=false;
        await settings.DownloadLocalModelCommand.ExecuteAsync(null);
        Assert.True(settings.IsLocalModelInstalled);
    }

    [AvaloniaFact]
    public async Task DownloadCanCancelAndReenableItsButton()
    {
        var service=new LocalModels{WaitForCancellation=true};
        await using var root=new CompositionRoot(Profile(),service);
        var settings=root.Shell.Settings;
        Task download=settings.DownloadLocalModelCommand.ExecuteAsync(null);
        await service.Started.Task;
        Assert.True(settings.IsDownloadingLocalModel);
        Assert.False(settings.CanDownloadLocalModel);
        Assert.False(settings.CanRefreshLocalModel);
        settings.CancelLocalModelDownloadCommand.Execute(null);
        await download;
        Assert.False(settings.IsDownloadingLocalModel);
        Assert.False(settings.IsLocalModelInstalled);
        Assert.True(settings.CanDownloadLocalModel);
        Assert.Contains("취소",settings.LocalLlmStatus);
    }

    private sealed class LocalModels : ILocalLlmService
    {
        public bool Installed,Offline,FailDownload,WaitForCancellation;
        public int Downloads;
        public TaskCompletionSource Started{get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<IReadOnlyList<ModelDescriptor>> ModelsAsync(CancellationToken ct)
        {
            if(Offline)throw new AppException("LocalLlmUnavailable","Ollama를 설치·실행하세요.");
            return Task.FromResult<IReadOnlyList<ModelDescriptor>>(Installed?[new(Provider.Local,LocalAiDefaults.Model,true,false,"installed","test")]:[]);
        }
        public async Task PullAsync(string model,IProgress<LocalModelDownloadProgress>? progress,CancellationToken ct)
        {
            Downloads++;Started.TrySetResult();
            if(WaitForCancellation)await Task.Delay(Timeout.Infinite,ct);
            if(FailDownload)throw new AppException("LocalModelDownload","다운로드 실패");
            progress?.Report(new("pulling",50,100));Installed=true;
        }
    }
}
