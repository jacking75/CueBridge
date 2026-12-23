using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Security;
using CueBridge.Infrastructure.Tools;
using CueBridge.Infrastructure.Stt;
using CueBridge.Desktop.Services;
namespace CueBridge.Desktop.ViewModels;
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ShellViewModel shell;private readonly SettingsStore store;private readonly ISecretStore secrets;private readonly IAiGateway ai;private readonly ToolRegistry tools;private readonly AppPaths paths;private readonly IArtifactStore artifacts;
    [ObservableProperty] private Provider provider=Provider.Local;
    [ObservableProperty] private string keyInput="";
    [ObservableProperty] private bool sessionOnly;
    [ObservableProperty] private string message="키 저장·삭제는 즉시 반영한다.";
    [ObservableProperty] private string outputDirectory="";
    [ObservableProperty] private string localEngine="";
    [ObservableProperty] private string localModel="";
    [ObservableProperty] private string? defaultModel;
    [ObservableProperty] private decimal budgetUsd=1;
    [ObservableProperty] private decimal inputPrice;
    [ObservableProperty] private decimal outputPrice;
    [ObservableProperty] private decimal audioPrice;
    [ObservableProperty] private string transcriptionPriceModel="whisper-1";
    [ObservableProperty] private string priceSource="https://developers.openai.com/api/docs/pricing";
    [ObservableProperty] private bool priceConfirmed;
    [ObservableProperty] private bool darkTheme;
    [ObservableProperty] private bool autoUpdateYtDlp=true;
    [ObservableProperty] private bool isUpdatingYtDlp;
    [ObservableProperty] private string toolId="yt-dlp";
    [ObservableProperty] private string toolPath="";
    [ObservableProperty] private string modelManifestPath="";
    [ObservableProperty] private string diagnosticPreview="";
    [ObservableProperty] private string localLlmStatus="설치 상태를 확인하세요. 모델은 다운로드 버튼을 눌렀을 때만 설치합니다.";
    [ObservableProperty] private bool isLocalModelInstalled;
    [ObservableProperty] private bool isCheckingLocalModel;
    [ObservableProperty] private bool isDownloadingLocalModel;
    [ObservableProperty] private bool ollamaUnavailable;
    [ObservableProperty] private double localModelDownloadPercent;
    private CancellationTokenSource? localModelDownloadCancellation;
    public bool IsLocalProvider=>Provider==Provider.Local;
    public bool IsRemoteProvider=>Provider is Provider.OpenAI or Provider.Anthropic;
    public bool CanDownloadLocalModel=>IsLocalProvider&&!IsLocalModelInstalled&&!IsCheckingLocalModel&&!IsDownloadingLocalModel&&!OllamaUnavailable;
    public bool CanRefreshLocalModel=>!IsCheckingLocalModel&&!IsDownloadingLocalModel;
    public string LocalLlmName=>LocalAiDefaults.Model;
    public bool IsLocalDownloadIndeterminate=>IsDownloadingLocalModel&&LocalModelDownloadPercent<=0;
    public string DataLocation=>paths.Data;
    public string SecretMode=>secrets.Mode;
    public AppSettings CurrentSaved=>store.Read();
    public Provider[] Providers=>[Provider.Local,Provider.OpenAI,Provider.Anthropic];
    public string[] ToolIds=>["yt-dlp","ffmpeg","ffprobe","node","deno","whisper-cli"];
    public ObservableCollection<string> Models{get;}=[];
    public ObservableCollection<ToolStatus> ToolStatuses{get;}=[];
    private readonly Dictionary<string,string> toolPaths=[];
    private readonly HashSet<string> changedToolPaths=[];
    private readonly YtDlpUpdater ytDlpUpdater;
    private readonly LocalModelManager modelManager;
    private readonly ILocalLlmService localLlm;
    public SettingsViewModel(ShellViewModel owner,SettingsStore settings,ISecretStore secretStore,IAiGateway gateway,ToolRegistry registry,AppPaths appPaths,IArtifactStore files,LocalModelManager models,ILocalLlmService localLlmService,YtDlpUpdater updater)
    {shell=owner;store=settings;secrets=secretStore;ai=gateway;tools=registry;paths=appPaths;artifacts=files;modelManager=models;localLlm=localLlmService;ytDlpUpdater=updater;ytDlpUpdater.Updated+=OnYtDlpUpdated;Load();Message="키 저장·삭제·모델 설치·캐시 정리는 즉시 반영한다. 일반 설정은 적용해야 저장한다.";}
    private void Load()
    {var s=store.Read();OutputDirectory=s.OutputDirectory;LocalEngine=s.LocalEngine;LocalModel=s.LocalModel;Provider=s.Provider;Models.Clear();if(s.Provider==Provider.Local)Models.Add(LocalAiDefaults.Model);else if(s.TranslationModel is {} model)Models.Add(model);DefaultModel=s.Provider==Provider.Local?LocalAiDefaults.Model:s.TranslationModel;BudgetUsd=s.BudgetUsd;DarkTheme=s.DarkTheme;AutoUpdateYtDlp=s.AutoUpdateYtDlp;InputPrice=s.Price?.InputPerMillion??0;OutputPrice=s.Price?.OutputPerMillion??0;AudioPrice=s.Price?.AudioPerMinute??0;TranscriptionPriceModel=s.Price?.TranscriptionModelId??"whisper-1";PriceSource=s.Price?.SourceUrl??PriceSource;PriceConfirmed=false;toolPaths.Clear();changedToolPaths.Clear();foreach(var p in s.ToolPaths??[])toolPaths[p.Key]=p.Value;}
    private void OnYtDlpUpdated(string version,string path)
    {
        void Apply(){if(!changedToolPaths.Contains("yt-dlp"))toolPaths["yt-dlp"]=path;Message=$"yt-dlp를 최신 버전 {version}으로 자동 업데이트했다.";}
        if(Avalonia.Threading.Dispatcher.UIThread.CheckAccess())Apply();else Avalonia.Threading.Dispatcher.UIThread.Post(Apply);
    }
    partial void OnProviderChanged(Provider value)
    {
        Models.Clear();if(value==Provider.Local)Models.Add(LocalAiDefaults.Model);
        DefaultModel=value==Provider.Local?LocalAiDefaults.Model:null;KeyInput="";PriceConfirmed=false;
        OnPropertyChanged(nameof(IsLocalProvider));OnPropertyChanged(nameof(IsRemoteProvider));NotifyLocalModelActions();
        SaveKeyCommand.NotifyCanExecuteChanged();DeleteKeyCommand.NotifyCanExecuteChanged();
    }
    private void NotifyLocalModelActions()
    {
        OnPropertyChanged(nameof(CanDownloadLocalModel));OnPropertyChanged(nameof(CanRefreshLocalModel));OnPropertyChanged(nameof(IsLocalDownloadIndeterminate));
        DownloadLocalModelCommand.NotifyCanExecuteChanged();RefreshLocalModelCommand.NotifyCanExecuteChanged();
    }
    partial void OnIsLocalModelInstalledChanged(bool value)=>NotifyLocalModelActions();
    partial void OnIsCheckingLocalModelChanged(bool value)=>NotifyLocalModelActions();
    partial void OnIsDownloadingLocalModelChanged(bool value)=>NotifyLocalModelActions();
    partial void OnOllamaUnavailableChanged(bool value)=>NotifyLocalModelActions();
    partial void OnLocalModelDownloadPercentChanged(double value)=>OnPropertyChanged(nameof(IsLocalDownloadIndeterminate));
    partial void OnSessionOnlyChanged(bool value){if(secrets is OsSecretStore os)os.SessionOnly=value;OnPropertyChanged(nameof(SecretMode));}
    [RelayCommand(CanExecute=nameof(IsRemoteProvider))] private async Task SaveKeyAsync()
    {try{if(!await shell.Dialogs.ConfirmAsync("키 저장",$"{Provider} 키를 {SecretMode}에 저장한다. 일반 설정의 취소로 되돌리지 않는다."))return;await secrets.WriteAsync(Provider,KeyInput,CancellationToken.None);KeyInput="";Message="키를 저장했다. 평문 파일은 만들지 않았다.";}catch(Exception ex){Message=Errors.Safe(ex);}}
    [RelayCommand(CanExecute=nameof(IsRemoteProvider))] private async Task DeleteKeyAsync()
    {try{if(!await shell.Dialogs.ConfirmAsync("키 삭제",$"{Provider} 키를 삭제한다. 대기 원격 작업은 실행 전에 키 선택이 필요해진다. 다운로드 전용 작업은 계속 사용할 수 있다."))return;await secrets.DeleteAsync(Provider,CancellationToken.None);KeyInput="";Message="키를 삭제했다.";}catch(Exception ex){Message=Errors.Safe(ex);}}
    [RelayCommand] private async Task RefreshModelsAsync()
    {if(IsLocalProvider){if(CanRefreshLocalModel)await RefreshLocalModelAsync();return;}try{var p=Provider;var list=await ai.ModelsAsync(p,CancellationToken.None);if(p!=Provider)return;Models.Clear();foreach(var m in list.Where(m=>m.Translation))Models.Add(m.Id);Message=$"모델 {Models.Count}개를 조회했다. 실제 유료 실행 권한은 미검증이다.";}catch(Exception ex){Message="이전 목록은 최신으로 간주하지 않는다. "+Errors.Safe(ex);}}
    [RelayCommand(CanExecute=nameof(CanRefreshLocalModel))] private async Task RefreshLocalModelAsync()
    {
        IsCheckingLocalModel=true;
        try
        {
            var models=await localLlm.ModelsAsync(CancellationToken.None);
            OllamaUnavailable=false;IsLocalModelInstalled=models.Any(m=>m.Id==LocalAiDefaults.Model);
            LocalLlmStatus=IsLocalModelInstalled?"설치 완료 · 로컬 번역을 사용할 수 있습니다.":"모델이 설치되지 않았습니다. 아래 버튼으로 다운로드하세요.";
        }
        catch(Exception ex){OllamaUnavailable=true;IsLocalModelInstalled=false;LocalLlmStatus=Errors.Safe(ex);}
        finally{IsCheckingLocalModel=false;}
    }
    [RelayCommand(CanExecute=nameof(CanDownloadLocalModel))] private async Task DownloadLocalModelAsync()
    {
        using var cancellation=new CancellationTokenSource();localModelDownloadCancellation=cancellation;
        IsDownloadingLocalModel=true;LocalModelDownloadPercent=0;LocalLlmStatus="모델 설치 상태를 확인하고 있습니다…";
        try
        {
            var installed=await localLlm.ModelsAsync(cancellation.Token);OllamaUnavailable=false;
            if(!installed.Any(m=>m.Id==LocalAiDefaults.Model))
            {
                var progress=new Progress<LocalModelDownloadProgress>(p=>
                {
                    if(!IsDownloadingLocalModel||cancellation.IsCancellationRequested)return;
                    LocalModelDownloadPercent=p.Total>0?Math.Clamp(100d*p.Completed/p.Total,0,100):0;
                    LocalLlmStatus=p.Total>0?$"다운로드 {LocalModelDownloadPercent:0}% · {p.Completed/1_000_000d:0} / {p.Total/1_000_000d:0} MB":p.Status=="success"?"모델 설치를 확인하고 있습니다…":"모델 준비·다운로드·검증 중…";
                });
                await localLlm.PullAsync(LocalAiDefaults.Model,progress,cancellation.Token);
            }
            IsLocalModelInstalled=true;LocalModelDownloadPercent=100;LocalLlmStatus="설치 완료 · 로컬 번역을 사용할 수 있습니다.";
        }
        catch(OperationCanceledException){LocalLlmStatus="다운로드를 취소했습니다. 다시 누르면 이어서 설치할 수 있습니다.";}
        catch(Exception ex){IsLocalModelInstalled=false;OllamaUnavailable=ex is AppException{Code:"LocalLlmUnavailable"};LocalLlmStatus=Errors.Safe(ex);}
        finally{IsDownloadingLocalModel=false;localModelDownloadCancellation=null;}
    }
    [RelayCommand] private void CancelLocalModelDownload()=>localModelDownloadCancellation?.Cancel();
    [RelayCommand] private void OpenOllamaDownload()
    {try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://ollama.com/download"){UseShellExecute=true});}catch(Exception ex){Message=Errors.Safe(ex);}}
    [RelayCommand] private async Task ChooseOutputAsync(){OutputDirectory=await shell.Dialogs.FolderAsync()??OutputDirectory;}
    [RelayCommand] private async Task ChooseToolAsync(){ToolPath=await shell.Dialogs.FileAsync($"{ToolId} 실행 파일","*")??ToolPath;}
    [RelayCommand] private async Task ChooseEngineAsync(){LocalEngine=await shell.Dialogs.FileAsync("whisper-cli 실행 파일","*")??LocalEngine;}
    [RelayCommand] private async Task ChooseModelAsync(){LocalModel=await shell.Dialogs.FileAsync("로컬 GGML 모델","*.bin")??LocalModel;}
    [RelayCommand] private async Task ApplyAsync()
    {
        try
        {
            if(!Path.IsPathFullyQualified(OutputDirectory) || BudgetUsd<=0)throw Errors.Selection("출력 절대 경로와 양수 예산이 필요하다.");
            string hash=File.Exists(LocalModel)?await artifacts.HashAsync(LocalModel,CancellationToken.None):"";
            var old=store.Read();var price=PriceConfirmed?new PriceSnapshot(InputPrice,OutputPrice,AudioPrice,PriceSource,DateTimeOffset.UtcNow,Provider,DefaultModel??"",TranscriptionPriceModel):old.Price;
            if(PriceConfirmed && price?.Valid!=true)throw Errors.Selection("가격 출처 HTTPS 링크와 올바른 단가가 필요하다.");
            var mergedTools=new Dictionary<string,string>(old.ToolPaths??[]);foreach(string id in changedToolPaths)mergedTools[id]=toolPaths[id];
            await store.WriteAsync(new(OutputDirectory,Provider,DefaultModel,LocalEngine,LocalModel,hash,BudgetUsd,price,mergedTools,DarkTheme,AutoUpdateYtDlp),CancellationToken.None);changedToolPaths.Clear();
            shell.Subtitles.ApplyTranslationDefaults(Provider,DefaultModel);
            if(Avalonia.Application.Current is {} app)app.RequestedThemeVariant=DarkTheme?Avalonia.Styling.ThemeVariant.Dark:Avalonia.Styling.ThemeVariant.Light;
            Message="새 작업의 기본값을 저장했다. 기존 큐 스냅샷은 유지한다.";
        }catch(Exception ex){Message=Errors.Safe(ex);}
    }
    [RelayCommand] private void Discard(){Load();Message="일반 설정 draft를 취소했다. 이미 수행한 키·설치·삭제는 유지한다.";}
    [RelayCommand] private void Reset(){var s=SettingsStore.Default();OutputDirectory=s.OutputDirectory;BudgetUsd=1;Provider=s.Provider;Models.Clear();Models.Add(LocalAiDefaults.Model);DefaultModel=s.TranslationModel;PriceConfirmed=false;Message="로컬 LLM 기본값으로 초기화했다. 적용해야 저장한다.";}
    [RelayCommand] private async Task CheckToolsAsync()
    {ToolStatuses.Clear();foreach(string id in ToolIds)ToolStatuses.Add(await tools.InspectAsync(id,CancellationToken.None));Message="도구 경로·버전·SHA-256을 확인했다. PATH 도구 파일은 변경하지 않는다. yt-dlp는 자동 업데이트가 켜져 있으면 낡아서 실패할 때 앱 도구 폴더에 최신 버전을 받아 전환한다.";}
    [RelayCommand] private async Task UpdateYtDlpAsync()
    {
        if(IsUpdatingYtDlp)return;IsUpdatingYtDlp=true;Message="yt-dlp 최신 버전을 확인하고 있다…";
        try{string? path=await ytDlpUpdater.UpdateIfNewerAsync(CancellationToken.None);if(path is null)Message="yt-dlp가 이미 최신 버전이다.";}
        catch(Exception ex){Message=Errors.Safe(ex);}
        finally{IsUpdatingYtDlp=false;}
    }
    [RelayCommand] private void SetToolPath(){try{tools.SetPath(ToolId,ToolPath);toolPaths[ToolId]=ToolPath;changedToolPaths.Add(ToolId);Message="실행 경로를 반영했다. 적용하면 다음 실행에도 유지한다.";}catch(Exception ex){Message=Errors.Safe(ex);}}
    [RelayCommand]private async Task InstallToolAsync()
    {
        try
        {
            string? file=await shell.Dialogs.FileAsync("고정 도구 manifest JSON","*.json");if(file is null)return;
            var manifest=JsonSerializer.Deserialize<DownloadManifest>(await File.ReadAllBytesAsync(file))??throw Errors.Selection("도구 manifest를 읽지 못했다.");
            if(manifest.Rid!=paths.Rid)throw Errors.Selection("현재 OS·아키텍처와 일치하는 도구가 필요하다.");
            if(manifest.Id is not ("yt-dlp" or "whisper.cpp"))throw Errors.Selection("이 설치 동선은 yt-dlp와 whisper.cpp manifest만 지원한다. 다른 도구는 별도로 설치하고 경로를 선택해야 한다.");
            if(!await shell.Dialogs.ConfirmAsync("도구 설치",$"{manifest.Id} {manifest.Version} · {manifest.Rid}\n{manifest.Bytes:N0} bytes\n{manifest.SourceUrl}\nSHA-256 {manifest.Sha256}\n라이선스 {manifest.License}\n앱 소유 도구 폴더에 설치한다. 시스템 PATH 도구는 변경하지 않는다."))return;
            string root=Path.Combine(paths.Data,"tools",manifest.Id,manifest.Version,manifest.Rid);using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(15)};var installer=new ToolInstaller(http);
            string downloaded=await installer.DownloadVerifiedAsync(manifest,root,manifest.Id=="yt-dlp"?"yt-dlp.exe":"whisper.zip",CancellationToken.None);
            string executable=downloaded;
            if(manifest.Id=="whisper.cpp"){ToolInstaller.ExtractZip(downloaded,Path.Combine(root,"unpacked"));executable=Directory.GetFiles(Path.Combine(root,"unpacked"),"whisper-cli.exe",SearchOption.AllDirectories).Single();}
            string id=manifest.Id=="whisper.cpp"?"whisper-cli":manifest.Id;tools.SetPath(id,executable);toolPaths[id]=executable;changedToolPaths.Add(id);
            if(id=="whisper-cli")LocalEngine=executable;Message="고정 도구를 해시 검증해 설치했다. 적용하면 경로가 유지된다. 진단 버튼으로 버전을 확인할 수 있다.";
        }catch(Exception ex){Message=Errors.Safe(ex);}
    }
    [RelayCommand] private async Task InstallModelAsync()
    {
        try
        {
            string? file=await shell.Dialogs.FileAsync("검증된 모델 manifest JSON","*.json");if(file is null)return;
            var manifest=JsonSerializer.Deserialize<DownloadManifest>(await File.ReadAllBytesAsync(file))??throw Errors.Selection("manifest를 읽지 못했다.");
            if(!await shell.Dialogs.ConfirmAsync("로컬 모델 설치",$"{manifest.Id} {manifest.Version}\n{manifest.Bytes:N0} bytes\n{manifest.SourceUrl}\nSHA-256 {manifest.Sha256}\n라이선스 {manifest.License}\n앱 모델 폴더로 다운로드하고 해시 검증 후 설치한다."))return;
            LocalModel=await modelManager.InstallAsync(manifest,CancellationToken.None);Message="모델을 검증·설치했다. 기본값 적용이 필요하다.";
        }catch(Exception ex){Message=Errors.Safe(ex);}
    }
    [RelayCommand]private async Task RemoveModelAsync()
    {
        try
        {
            if(shell.Coordinator.IsRunning)throw Errors.Selection("큐 실행 중에는 모델을 제거할 수 없다.");
            int dependent=shell.Jobs.Count(j=>!j.Terminal&&j.Snapshot.Options is SubtitleOptions s&&s.Stt?.Model==LocalModel);
            if(!await shell.Dialogs.ConfirmAsync("앱 소유 모델 제거",$"선택한 앱 모델 파일을 제거한다. 의존 대기 작업 {dependent}개는 모델 재설치 전 실행할 수 없다. 사용자 외부 모델은 이 버튼으로 삭제하지 않는다."))return;
            modelManager.Remove(LocalModel);LocalModel="";Message="앱 소유 모델을 제거했다. 기본값 변경은 적용해야 한다.";
        }catch(Exception ex){Message=Errors.Safe(ex);}
    }
    [RelayCommand] private async Task PreviewDiagnosticsAsync()
    {
        var statuses=new List<object>();foreach(string id in ToolIds){var s=await tools.InspectAsync(id,CancellationToken.None);statuses.Add(new{s.Id,s.Available,s.Sha256,Version=s.Version.StartsWith(id,StringComparison.OrdinalIgnoreCase)?s.Version.Split(' ').Take(4).Aggregate((a,b)=>a+" "+b):"available"});}
        DiagnosticPreview=JsonSerializer.Serialize(new { App="CueBridge 0.1.0",Runtime=Environment.Version.ToString(),OS=Environment.OSVersion.VersionString,RID=paths.Rid,Tools=statuses,Jobs=shell.Jobs.Select(j=>new { j.Snapshot.Kind,j.State,j.Step,j.Attempt,ErrorCode=j.Reason }) },new JsonSerializerOptions {WriteIndented=true});
    }
    [RelayCommand] private async Task ExportDiagnosticsAsync()
    {try{if(string.IsNullOrWhiteSpace(DiagnosticPreview))await PreviewDiagnosticsAsync();string? folder=await shell.Dialogs.FolderAsync();if(folder is null)return;await File.WriteAllTextAsync(Path.Combine(folder,"CueBridge-diagnostics.json"),DiagnosticPreview);Message="표시한 진단을 로컬에 저장했다.";}catch(Exception ex){Message=Errors.Safe(ex);}}
    [RelayCommand] private async Task ClearCacheAsync()
    {
        try{if(shell.Coordinator.IsRunning)throw Errors.Selection("실행 중에는 캐시를 정리할 수 없다.");if(!await shell.Dialogs.ConfirmAsync("캐시 정리","비활성 전용 cache 폴더만 정리한다. 작업 원본·결과·검토 미디어는 보존한다."))return;string root=Path.GetFullPath(paths.Cache);if(root!=Path.GetPathRoot(root)&&Directory.Exists(root))Directory.Delete(root,true);Directory.CreateDirectory(root);Message="캐시를 정리했다.";}catch(Exception ex){Message=Errors.Safe(ex);}
    }
}
