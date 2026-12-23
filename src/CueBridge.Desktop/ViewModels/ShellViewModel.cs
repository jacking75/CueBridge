using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CueBridge.Application.Abstractions;
using CueBridge.Application.Analysis;
using CueBridge.Application.Queue;
using CueBridge.Application.Translation;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Subtitles;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Tools;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Stt;
using CueBridge.Desktop.Services;
namespace CueBridge.Desktop.ViewModels;
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IJobRepository repository;
    private readonly IArtifactStore artifacts;
    private readonly IRequestLedger ledger;
    private readonly OutputCommitter committer;
    public DialogService Dialogs { get; }
    public JobCoordinator Coordinator { get; }
    public SubtitlesViewModel Subtitles { get; }
    public VideoDownloadViewModel Video { get; }
    public AudioSaveViewModel Audio { get; }
    public SettingsViewModel Settings { get; }
    public SubtitleReviewViewModel Review { get; }
    [ObservableProperty] private string page="홈";
    [ObservableProperty] private Job? selectedJob;
    [ObservableProperty] private string statusText="준비";
    [ObservableProperty] private string details="선택한 작업이 없다.";
    [ObservableProperty] private string historyFilter="전체";
    public string[] HistoryFilters => ["전체","Subtitles","Video","XMedia","Audio","Completed","Failed","Cancelled"];
    public ObservableCollection<Job> Jobs { get; }=[];
    public ObservableCollection<Job> History { get; }=[];
    public string QueueMode => Coordinator.Mode;
    public string Counts => $"완료 {Jobs.Count(j=>j.State==JobState.Completed)} · 경고 {Jobs.Count(j=>j.State==JobState.CompletedWithWarnings)} · 실패 {Jobs.Count(j=>j.State==JobState.Failed)} · 취소 {Jobs.Count(j=>j.State==JobState.Cancelled)}";
    public string Title => "CueBridge — " + Page;
    public bool CanStart=>!Coordinator.IsRunning&&Jobs.Any(j=>j.State is JobState.Queued or JobState.Paused);
    public bool CanPause=>Coordinator.IsRunning;
    public bool CanCancel=>SelectedJob is {} j&&!j.Terminal;
    public bool CanRetry=>SelectedJob?.State is JobState.Paused or JobState.Failed or JobState.Cancelled or JobState.Interrupted or JobState.NeedsSelection or JobState.NeedsBudgetConfirmation or JobState.RetryWaiting;
    public bool CanMove=>SelectedJob?.State==JobState.Queued;
    public bool CanRemove=>SelectedJob is {} j&&j.State is not (JobState.Running or JobState.Preflighting or JobState.Cancelling or JobState.PauseRequested);
    public bool CanOpenFolder=>SelectedJob is {} j&&Directory.Exists(j.Snapshot.Output.Directory);
    public bool CanReview=>SelectedJob is {} j&&j.Terminal&&j.Snapshot.Options is SubtitleOptions;
    public bool IsHome=>Page=="홈"; public bool IsSubtitles=>Page=="자막"; public bool IsVideo=>Page=="영상"; public bool IsAudio=>Page=="오디오";
    public bool IsQueue=>Page=="큐"; public bool IsHistory=>Page=="이력"; public bool IsSettings=>Page=="설정"; public bool IsReview=>Page=="검토";
    public ShellViewModel(IJobRepository repo,IArtifactStore files,IRequestLedger requests,IOutputCommitter output,JobCoordinator coordinator,DialogService dialogs,
        AnalyzeLinksHandler analyzer,SettingsStore settings,IAiGateway ai,ISecretStore secrets,ToolRegistry tools,AppPaths paths,MediaPreviewService preview,CleanupService cleanup,TranslationService translation,IMetadataSource metadataSource,IMediaDownloader downloader,IMediaProcessor mediaProcessor,SemaphoreSlim executionGate,LocalModelManager models,ILocalLlmService localLlm,YtDlpUpdater ytDlpUpdater)
    {
        repository=repo;artifacts=files;ledger=requests;committer=(OutputCommitter)output;Coordinator=coordinator;Dialogs=dialogs;
        Subtitles=new(this,analyzer,repo,settings,files,ai);Video=new(this,analyzer,repo,settings,files);Audio=new(this,analyzer,repo,settings,files);
        Settings=new(this,settings,secrets,ai,tools,paths,files,models,localLlm,ytDlpUpdater);Review=new(this,files,preview,cleanup,translation,output);
        Review.MetadataSource=metadataSource;Review.Downloader=downloader;Review.MediaProcessor=mediaProcessor;Review.ExecutionGate=executionGate;
        coordinator.Changed+=()=>Dispatcher.UIThread.Post(async ()=>await RefreshAsync());
        coordinator.Notice+=message=>Dispatcher.UIThread.Post(()=>StatusText=message);
    }
    public async Task InitializeAsync()
    { try { await repository.RecoverAsync();await committer.RecoverAsync(CancellationToken.None);await RefreshAsync(); if(Jobs.Any(j=>j.State==JobState.Interrupted)) StatusText="중단된 작업이 있다. 선택 후 복구 확인·재시도를 눌러야 한다. 자동 재개하지 않는다."; }catch(Exception ex){StatusText=Errors.Safe(ex);} if(Settings.IsLocalProvider)await Settings.RefreshLocalModelCommand.ExecuteAsync(null); }
    partial void OnPageChanged(string value)
    { foreach(string p in new[]{nameof(IsHome),nameof(IsSubtitles),nameof(IsVideo),nameof(IsAudio),nameof(IsQueue),nameof(IsHistory),nameof(IsSettings),nameof(IsReview),nameof(Title)})OnPropertyChanged(p); }
    partial void OnHistoryFilterChanged(string value)=>UpdateHistory();
    partial void OnSelectedJobChanged(Job? value){_=LoadDetailsAsync(value);NotifyActions();}
    private void NotifyActions(){StartCommand.NotifyCanExecuteChanged();PauseCommand.NotifyCanExecuteChanged();CancelCommand.NotifyCanExecuteChanged();RetryCommand.NotifyCanExecuteChanged();MoveUpCommand.NotifyCanExecuteChanged();MoveDownCommand.NotifyCanExecuteChanged();RemoveCommand.NotifyCanExecuteChanged();OpenFolderCommand.NotifyCanExecuteChanged();OpenReviewCommand.NotifyCanExecuteChanged();}
    private async Task LoadDetailsAsync(Job? job)
    {
        if(job is null){Details="선택한 작업이 없다.";return;}
        var outputs=await artifacts.ReadJsonAsync<List<string>>(job.Id,"outputs.json",CancellationToken.None) ?? [];
        var validation=await artifacts.ReadJsonAsync<ValidationReport>(job.Id,"validation/report.json",CancellationToken.None);
        decimal cost=await ledger.TotalAsync(job.Id,CancellationToken.None);
        string model=job.Snapshot.Options is SubtitleOptions s?$"공급사 {s.Provider} · 번역 {s.TranslationModel??"생략"} · 전사 {s.Stt?.Mode} {Path.GetFileName(s.Stt?.Model)}\n":"AI 호출 없음\n";
        Details=$"{job.Title}\n{StatusLabelConverter.Label(job.Snapshot.Kind)} · {StatusLabelConverter.Label(job.State)}\n단계 {job.Step} · 시도 {job.Attempt} · {job.Reason}\n"+model+$"예상·예약·불명 포함 ${cost:0.######}\n"+string.Join("\n",outputs.Select(p=>$"{(File.Exists(p)?$"파일 있음 · {new FileInfo(p).Length:N0} bytes":"파일 없음")} · {p}"))+"\n"+(validation?.Summary??"자막 검사 미실행")+"\n실제 청취 동기·의미·사용자 수용은 별도 확인이다.";
    }
    public async Task RefreshAsync()
    {
        try
        {
            var latest=await repository.ListAsync();Guid? id=SelectedJob?.Id;Jobs.Clear();foreach(var j in latest)Jobs.Add(j);SelectedJob=Jobs.FirstOrDefault(j=>j.Id==id);
            UpdateHistory();OnPropertyChanged(nameof(Counts));OnPropertyChanged(nameof(QueueMode));NotifyActions();
        }
        catch(Exception ex){StatusText=Errors.Safe(ex);}
    }
    private void UpdateHistory() { History.Clear();foreach(var j in Jobs.Where(j=>HistoryFilter=="전체" || j.Snapshot.Kind.ToString()==HistoryFilter || j.State.ToString()==HistoryFilter))History.Add(j); }
    [RelayCommand] private void Navigate(string destination)=>Page=destination;
    [RelayCommand]private void NewCurrent()
    {switch(Page){case "영상":Video.LinksText="";break;case "오디오":Audio.LinksText="";break;default:Subtitles.LinksText="";Page="자막";break;}}
    [RelayCommand]private async Task OpenLocalMediaAsync(){Page="검토";await Review.LoadLocalMediaCommand.ExecuteAsync(null);}
    [RelayCommand]private async Task RefreshCurrentAsync()
    {switch(Page){case "자막":if(Subtitles.AnalyzeCommand.CanExecute(null))await Subtitles.AnalyzeCommand.ExecuteAsync(null);break;case "영상":if(Video.AnalyzeCommand.CanExecute(null))await Video.AnalyzeCommand.ExecuteAsync(null);break;case "오디오":if(Audio.AnalyzeCommand.CanExecute(null))await Audio.AnalyzeCommand.ExecuteAsync(null);break;case "검토":Review.RevalidateCommand.Execute(null);break;default:await RefreshAsync();break;}}
    [RelayCommand(CanExecute=nameof(CanStart))] private async Task StartAsync()
    {
        try
        {
            foreach(var j in Jobs.Where(j=>j.State==JobState.Paused).ToArray()) await Coordinator.RetryAsync(j.Id);
            await Coordinator.StartAsync();
        }catch(Exception ex){StatusText=Errors.Safe(ex);}
    }
    [RelayCommand(CanExecute=nameof(CanPause))] private void Pause()=>Coordinator.Pause();
    [RelayCommand(CanExecute=nameof(CanCancel))] private void Cancel(){if(SelectedJob is not null)Coordinator.Cancel(SelectedJob.Id);}
    [RelayCommand(CanExecute=nameof(CanRetry))] private async Task RetryAsync()
    {
        if(SelectedJob is not {} job)return;
        try
        {
            bool unknown=await ledger.HasUnknownAsync(job.Id,CancellationToken.None);
            if(!await Dialogs.ConfirmAsync("복구 확인",$"{job.Title}\n완료 파일과 SHA-256이 일치하는 단계·성공 청크를 재사용한다. 미완료 단계는 다시 실행한다.\n"+(unknown?"과금 여부를 알 수 없는 요청이 있다. 다시 보내면 중복 과금될 수 있다. 기존 예약액을 유지하며 추가 비용 한도를 검사한다.":"새로운 요청은 원래 공급사·모델·동의·비용 한도를 따른다.")))return;
            if(unknown && ledger is SqliteRequestLedger sql)await sql.AcknowledgeUnknownAsync(job.Id,CancellationToken.None);
            await Coordinator.RetryAsync(job.Id,unknown);await Coordinator.StartAsync();
        }catch(Exception ex){StatusText=Errors.Safe(ex);}
    }
    [RelayCommand(CanExecute=nameof(CanRemove))] private async Task RemoveAsync()
    {
        if(SelectedJob is not {} job)return;
        if(!await Dialogs.ConfirmAsync("이력·대기 항목 제거","선택한 DB 이력만 제거한다. 출력·작업 파일·캐시는 보존한다. 실행 중 작업은 먼저 취소해야 한다."))return;
        try{await repository.RemoveAsync(job.Id);await RefreshAsync();}catch(Exception ex){StatusText=Errors.Safe(ex);}
    }
    [RelayCommand(CanExecute=nameof(CanMove))] private async Task MoveUpAsync()=>await MoveAsync(-1);
    [RelayCommand(CanExecute=nameof(CanMove))] private async Task MoveDownAsync()=>await MoveAsync(1);
    private async Task MoveAsync(int direction){if(SelectedJob is null)return;try{await repository.ReorderAsync(SelectedJob.Id,direction);await RefreshAsync();}catch(Exception ex){StatusText=Errors.Safe(ex);}}
    [RelayCommand(CanExecute=nameof(CanOpenFolder))] private void OpenFolder(){try{if(SelectedJob is not null)DialogsOpen(SelectedJob.Snapshot.Output.Directory);}catch(Exception ex){StatusText=Errors.Safe(ex);}}
    private static void DialogsOpen(string path)=>DialogService.Open(path);
    [RelayCommand] private async Task OpenFileAsync()
    {try{if(SelectedJob is null)return;var files=await artifacts.ReadJsonAsync<List<string>>(SelectedJob.Id,"outputs.json",CancellationToken.None);if(files?.FirstOrDefault() is {} file)DialogService.Open(file);}catch(Exception ex){StatusText=Errors.Safe(ex);}}
    [RelayCommand(CanExecute=nameof(CanReview))] private async Task OpenReviewAsync()
    {try{if(SelectedJob is null)return;await Review.OpenAsync(SelectedJob);Page="검토";}catch(Exception ex){StatusText=Errors.Safe(ex);}}
    [RelayCommand]private async Task ResolveBudgetAsync()
    {
        try
        {
            if(SelectedJob is not {} job || job.Snapshot.Options is not SubtitleOptions options)return;
            var settings=Settings.CurrentSaved;
            var next=options with{BudgetUsd=settings.BudgetUsd,Price=settings.Price};var snapshot=job.Snapshot with{Options=next};snapshot.Validate();
            if(!await Dialogs.ConfirmAsync("선택 작업의 가격·상한 재확인",$"원래 공급사 {options.Provider} · 번역 {options.TranslationModel} · 전사 {options.Stt?.Model}를 유지한다.\n설정에 저장한 가격과 USD {next.BudgetUsd} 상한을 이 작업의 새 revision에 적용한다. 기존 요청 비용·불명 예약액은 보존한다. 텍스트·음성 동의 범위는 유지한다."))return;
            await repository.ReplaceSnapshotAsync(job.Id,snapshot,job.Revision);await RefreshAsync();StatusText="가격·상한을 갱신했다. 큐 시작으로 다시 실행할 수 있다.";
        }catch(Exception ex){StatusText=Errors.Safe(ex);}
    }
    [RelayCommand]private async Task ApplyDraftToSelectedAsync()
    {
        try
        {
            if(SelectedJob is not {} job)return;
            JobDraftViewModel draft=job.Snapshot.Kind switch{JobKind.Subtitles=>Subtitles,JobKind.Video or JobKind.XMedia=>Video,_=>Audio};
            var row=draft.Rows.FirstOrDefault(r=>r.Analysis.Source?.VideoId==job.Snapshot.Source.VideoId&&r.Analysis.Status=="Ready")??throw Errors.Selection("먼저 새 draft로 복제하고 해당 목적 화면에서 분석·트랙·포맷·모델을 선택해야 한다.");
            var options=await draft.PreparedOptionsAsync(row);var snapshot=job.Snapshot with{Output=new(draft.OutputDirectory,draft.ConflictPolicy),Options=options};snapshot.Validate();
            if(!await Dialogs.ConfirmAsync("선택 작업 옵션 revision 확인",$"{job.Title}\n분석한 draft의 경로·출력·모델·동의·예산을 이 작업의 새 revision에 적용한다. 공급사 변경은 새 작업으로만 가능하다. 영향이 없는 유효 단계만 재사용한다. 원래 Attempt·요청 비용은 보존한다."))return;
            await draft.SaveInputsAsync(job.Id,options);await repository.ReplaceSnapshotAsync(job.Id,snapshot,job.Revision);await RefreshAsync();StatusText="선택 작업 옵션을 갱신했다. 큐 시작으로 재개한다.";
        }catch(Exception ex){StatusText=Errors.Safe(ex);}
    }
    [RelayCommand]private async Task DeferAndContinueAsync()
    {
        if(SelectedJob?.State is not (JobState.NeedsSelection or JobState.NeedsBudgetConfirmation or JobState.Interrupted))return;
        if(!await Dialogs.ConfirmAsync("선택 작업 보류","선택·예산·복구 문제를 해결하지 않은 이 작업은 보류한다. 다른 Queued 작업만 순서대로 계속한다. 보류 작업은 자동 재개하지 않는다."))return;
        await Coordinator.StartAsync();
    }
    [RelayCommand] private void Clone()
    {
        if(SelectedJob is not {} j)return;
        switch(j.Snapshot.Options)
        {
            case XMediaOptions x:Video.LinksText=j.Snapshot.Source.CanonicalUrl;Video.XImages=x.Images;Video.XVideos=x.Videos;Page="영상";break;
            case SubtitleOptions s:Subtitles.LinksText=j.Snapshot.Source.CanonicalUrl;Subtitles.Provider=s.Provider;Subtitles.TargetLanguage=s.TargetLanguage;Subtitles.SourceLanguage=s.SourceLanguage;Subtitles.TranslationModel=s.TranslationModel;Page="자막";break;
            case VideoOptions v:Video.LinksText=j.Snapshot.Source.CanonicalUrl;Video.Container=v.Container;Video.RequestedHeight=v.Height??0;Video.AllowTranscode=v.AllowTranscode;Video.SectionStart=v.StartSeconds is int from?VideoOptions.FormatTime(from):"";Video.SectionEnd=v.EndSeconds is int to?VideoOptions.FormatTime(to):"";Page="영상";break;
            case AudioOptions a:Audio.LinksText=j.Snapshot.Source.CanonicalUrl;Audio.Format=a.Format;Audio.Bitrate=a.BitrateKbps;Page="오디오";break;
        }
    }
}
