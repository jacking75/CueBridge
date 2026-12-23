using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CueBridge.Application.Abstractions;
using CueBridge.Application.Translation;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Subtitles;
using CueBridge.Infrastructure.Files;
using CueBridge.Desktop.Services;
namespace CueBridge.Desktop.ViewModels;
public sealed partial class SubtitleReviewViewModel : ObservableObject
{
    private readonly ShellViewModel shell;private readonly IArtifactStore artifacts;private readonly MediaPreviewService preview;private readonly CleanupService cleanup;private readonly TranslationService translator;private readonly IOutputCommitter output;
    private Job? job;private SubtitleDocument? document;private IDisposable? lease;private string? mediaPath;private readonly Stack<SubtitleDocument> undo=[];private readonly Stack<SubtitleDocument> redo=[];
    [ObservableProperty] private SubtitleCue? selectedCue;
    [ObservableProperty] private string sourceDraft="";
    [ObservableProperty] private string translationDraft="";
    [ObservableProperty] private string summary="작업을 선택하고 자막 검토를 열어야 한다.";
    [ObservableProperty] private string filter="";
    [ObservableProperty] private long offsetMs;
    [ObservableProperty] private bool hasUnexportedChanges;
    [ObservableProperty] private string mediaState="미디어 미선택 · 실제 청취 동기 미실행";
    [ObservableProperty] private string playbackPosition="00:00:00";
    [ObservableProperty] private string activeCueText="";
    public LibVLCSharp.Shared.MediaPlayer? Player=>preview.Player;
    public ObservableCollection<SubtitleCue> Cues{get;}=[];
    public ObservableCollection<ValidationIssue> Issues{get;}=[];
    public int DocumentRevision=>document?.Revision??0;
    private Avalonia.Threading.DispatcherTimer? timer;
    public IMetadataSource? MetadataSource{get;set;}
    public IMediaDownloader? Downloader{get;set;}
    public IMediaProcessor? MediaProcessor{get;set;}
    public SemaphoreSlim? ExecutionGate{get;set;}
    public SubtitleReviewViewModel(ShellViewModel owner,IArtifactStore files,MediaPreviewService player,CleanupService cleaner,TranslationService translation,IOutputCommitter committer)
    {shell=owner;artifacts=files;preview=player;cleanup=cleaner;translator=translation;output=committer;}
    public async Task OpenAsync(Job selected)
    {
        if(!selected.Terminal)throw Errors.Selection("실행 중 문서는 편집할 수 없다. 작업을 종료해야 한다.");
        if(selected.Snapshot.Options is not SubtitleOptions)throw Errors.Selection("자막 작업을 선택해야 한다.");
        var doc=await artifacts.ReadJsonAsync<SubtitleDocument>(selected.Id,"documents/draft.json",CancellationToken.None)??await artifacts.ReadJsonAsync<SubtitleDocument>(selected.Id,"documents/current.json",CancellationToken.None)??await artifacts.ReadJsonAsync<SubtitleDocument>(selected.Id,"documents/source.json",CancellationToken.None);
        if(doc is null)throw Errors.Selection("검토할 자막 문서가 없다.");
        Unload();job=selected;document=doc;undo.Clear();redo.Clear();Refresh();HasUnexportedChanges=File.Exists(Path.Combine(artifacts.Workspace(selected.Id),"documents/draft.json"));
        string mediaFolder=Path.Combine(artifacts.Workspace(selected.Id),"media");string? media=Directory.Exists(mediaFolder)?Directory.GetFiles(mediaFolder).FirstOrDefault(p=>!p.EndsWith(".part",StringComparison.Ordinal)):null;
        if(media is not null)try{LoadMedia(media);}catch(Exception ex){MediaState=Errors.Safe(ex);}
    }
    partial void OnSelectedCueChanged(SubtitleCue? value)
    {SourceDraft=value?.SourceText??"";TranslationDraft=value?.TranslatedText??"";if(value is not null)preview.Seek(value.StartMs);}
    partial void OnFilterChanged(string value)=>Refresh();
    private void Refresh()
    {
        if(document is null)return;string? id=SelectedCue?.Id;
        var options=job?.Snapshot.Options as SubtitleOptions;var report=SubtitleValidator.Validate(document with{Language=options?.NeedsTranslation==true?options.TargetLanguage:document.Language},requireTranslation:options?.NeedsTranslation==true);
        Issues.Clear();foreach(var issue in report.Issues)Issues.Add(issue);Summary=$"문서 r{document.Revision} · {report.Summary}";
        Cues.Clear();foreach(var cue in document.Cues.Where(c=>string.IsNullOrEmpty(Filter)||c.SourceText.Contains(Filter,StringComparison.OrdinalIgnoreCase)||(c.TranslatedText?.Contains(Filter,StringComparison.OrdinalIgnoreCase)??false)||report.Issues.Any(i=>i.CueId==c.Id&&i.Rule.Contains(Filter,StringComparison.OrdinalIgnoreCase))))Cues.Add(cue);
        SelectedCue=Cues.FirstOrDefault(c=>c.Id==id)??Cues.FirstOrDefault();OnPropertyChanged(nameof(DocumentRevision));
    }
    private async Task CommitEditAsync(SubtitleDocument updated)
    {undo.Push(document!);redo.Clear();document=updated;HasUnexportedChanges=true;await SaveDraftAsync();Refresh();}
    [RelayCommand] private async Task SaveEditAsync()
    {try{if(document is null||SelectedCue is null)return;await CommitEditAsync(document.Edit(SelectedCue.Id,SourceDraft,string.IsNullOrWhiteSpace(TranslationDraft)?null:TranslationDraft,document.Revision));}catch(Exception ex){Summary=Errors.Safe(ex);}}
    [RelayCommand] private async Task SaveDraftAsync(){if(document is not null&&job is not null)await artifacts.WriteJsonAsync(job.Id,"documents/draft.json",document,CancellationToken.None);}
    [RelayCommand] private async Task UndoAsync(){if(undo.Count==0)return;redo.Push(document!);document=undo.Pop();HasUnexportedChanges=true;Refresh();await SaveDraftAsync();}
    [RelayCommand] private async Task RedoAsync(){if(redo.Count==0)return;undo.Push(document!);document=redo.Pop();HasUnexportedChanges=true;Refresh();await SaveDraftAsync();}
    [RelayCommand] private void Revalidate()=>Refresh();
    [RelayCommand] private async Task ApplyOffsetAsync()
    {
        try{if(document is null)return;if(!await shell.Dialogs.ConfirmAsync("전체 시간 오프셋",$"전체 {document.Cues.Count}개 cue에 {OffsetMs:+0;-0;0}ms를 적용한다.\n최소 시작 {document.Cues.Min(c=>c.StartMs)+OffsetMs}ms · 최대 종료 {document.Cues.Max(c=>c.EndMs)+OffsetMs}ms다. 음수는 차단한다. 점진적 밀림은 단일 오프셋으로 해결되지 않는다."))return;await CommitEditAsync(document.Offset(OffsetMs,null));}catch(Exception ex){Summary=Errors.Safe(ex);}
    }
    [RelayCommand] private async Task RetranslateAsync()
    {
        try
        {
            if(document is null||job is null||SelectedCue is null)return;
            if(!await shell.Dialogs.ConfirmAsync("선택 cue 재번역",$"{SelectedCue.Id}를 원래 공급사·모델·예산으로 재번역한다. 사용자 편집이 있어도 적용 확인 후 교체한다. 텍스트와 주변 문맥을 전송하며 추가 비용이 발생한다."))return;
            using var operation=await AcquireOperationAsync();
            var proposal=await translator.TranslateAsync(job,document,_=>Task.CompletedTask,CancellationToken.None,new HashSet<string>{SelectedCue.Id});
            var translated=proposal.Cues.Single(c=>c.Id==SelectedCue.Id).TranslatedText;
            if(!await shell.Dialogs.ConfirmAsync("재번역 제안 적용",translated??"번역 없음"))return;await CommitEditAsync(proposal);
        }catch(Exception ex){Summary=Errors.Safe(ex);}
    }
    [RelayCommand] private async Task ReviewMeaningAsync()
    {
        try
        {
            if(document is null||job is null||SelectedCue is null)return;
            if(!await shell.Dialogs.ConfirmAsync("선택 cue 의미 검토",$"{SelectedCue.Id} 원문·기존 번역·주변 문맥을 원래 공급사에 전송한다. 추가 비용과 원래 예산을 적용하며 제안은 확인 후 적용한다."))return;
            using var operation=await AcquireOperationAsync();
            var proposal=await translator.TranslateAsync(job,document,_=>Task.CompletedTask,CancellationToken.None,new HashSet<string>{SelectedCue.Id},true);
            await artifacts.WriteJsonAsync(job.Id,"review/semantic-sample.json",new{CueId=SelectedCue.Id,DocumentRevision=document.Revision,Provider=((SubtitleOptions)job.Snapshot.Options).Provider,Model=((SubtitleOptions)job.Snapshot.Options).TranslationModel,At=DateTimeOffset.UtcNow},CancellationToken.None);
            if(await shell.Dialogs.ConfirmAsync("의미 검토 제안 적용",proposal.Cues.Single(c=>c.Id==SelectedCue.Id).TranslatedText??"제안 없음"))await CommitEditAsync(proposal);
        }catch(Exception ex){Summary=Errors.Safe(ex);}
    }
    [RelayCommand] private async Task LoadLocalMediaAsync(){try{string? file=await shell.Dialogs.FileAsync("로컬 검토 미디어","*.mp4","*.mkv","*.webm","*.wav","*.mp3","*.m4a");if(file is not null)LoadMedia(file);}catch(Exception ex){MediaState=Errors.Safe(ex);}}
    [RelayCommand]private async Task DownloadReviewMediaAsync()
    {
        if(job is null||MetadataSource is null||Downloader is null||MediaProcessor is null||ExecutionGate is null)return;
        if(!await shell.Dialogs.ConfirmAsync("검사용 전체 영상 받기","실제 음성 동기 확인을 위해 전체 영상과 음성을 다운로드한다. 부분 샘플만 받는 기능이 아니다. 영상 다운로드 권한과 저장 공간을 확인해야 한다. 원래 자막 처리 결과는 유지한다. AI 호출은 없다."))return;
        if(!await ExecutionGate.WaitAsync(0)){MediaState="큐 또는 분석이 실행 중이다. 안전 지점에서 멈춘 뒤 다시 시도해야 한다.";return;}
        try
        {
            var meta=await MetadataSource.InspectAsync(job.Snapshot.Source,CancellationToken.None);
            string file=await Downloader.DownloadVideoAsync(meta,new(480,"mkv",MissingQualityPolicy.BestBelow),Path.Combine(artifacts.Workspace(job.Id),"media","review"),CancellationToken.None);
            var probe=await MediaProcessor.ProbeAsync(file,CancellationToken.None);if(!probe.Audio||!probe.Video)throw Errors.Selection("검사용 영상·음성 스트림이 필요하다.");LoadMedia(file);
        }catch(Exception ex){MediaState=Errors.Safe(ex);}finally{ExecutionGate.Release();}
    }
    [RelayCommand]private async Task ConfirmSampleAsync()
    {
        if(job is null||document is null||SelectedCue is null||preview.LoadedPath is null){Summary="미디어와 확인할 cue를 선택해야 한다.";return;}
        if(!await shell.Dialogs.ConfirmAsync("선택 샘플 청취 확인",$"{SelectedCue.Id}의 {SelectedCue.StartMs}~{SelectedCue.EndMs}ms 구간을 직접 듣고 자막 동기를 확인했다는 기록을 남긴다. 다른 구간과 의미 검토는 미검증으로 유지한다."))return;
        await artifacts.WriteJsonAsync(job.Id,$"review/listening-{SelectedCue.Id}.json",new{DocumentRevision=document.Revision,SelectedCue.Id,SelectedCue.StartMs,SelectedCue.EndMs,State="UserConfirmedSample",At=DateTimeOffset.UtcNow},CancellationToken.None);Summary="선택 샘플의 사용자 청취 확인을 기록했다. 전 구간 검증은 아니다.";
    }
    private void LoadMedia(string file)
    {
        mediaPath=file;lease?.Dispose();if(job is not null)lease=cleanup.Lease(job.Id);preview.Load(file);OnPropertyChanged(nameof(Player));MediaState="로컬 미디어 준비 · 재생만으로 청취 동기를 통과 처리하지 않는다.";
        timer?.Stop();timer=new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(250),Avalonia.Threading.DispatcherPriority.Background,(_,_)=>{long position=Math.Max(0,preview.Position);PlaybackPosition=SubtitleWriter.Time(position);var active=document?.Cues.LastOrDefault(c=>c.StartMs<=position&&position<c.EndMs);ActiveCueText=active is null?"":$"{active.Id} · {active.SourceText}\n{active.TranslatedText}";});timer.Start();
    }
    [RelayCommand] private void Play()=>preview.Play();
    [RelayCommand] private void Pause()=>preview.Pause();
    [RelayCommand] private void First(){if(document is not null)SelectedCue=Cues.FirstOrDefault();}
    [RelayCommand] private void Middle(){if(Cues.Count>0)SelectedCue=Cues[Cues.Count/2];}
    [RelayCommand] private void Last(){if(Cues.Count>0)SelectedCue=Cues[^1];}
    [RelayCommand] private void Next(){int i=SelectedCue is null?-1:Cues.IndexOf(SelectedCue);if(i+1<Cues.Count)SelectedCue=Cues[i+1];}
    [RelayCommand] private void Previous(){int i=SelectedCue is null?0:Cues.IndexOf(SelectedCue);if(i>0)SelectedCue=Cues[i-1];}
    [RelayCommand] private void OpenExternal(){try{if(mediaPath is not null)DialogService.Open(mediaPath);}catch(Exception ex){MediaState=Errors.Safe(ex);}}
    [RelayCommand] private async Task ExportAsync()
    {
        try
        {
            if(document is null||job is null)return;var s=(SubtitleOptions)job.Snapshot.Options;
            var files=await artifacts.ReadJsonAsync<List<string>>(job.Id,"outputs.json",CancellationToken.None)??[];
            foreach(bool vtt in new[]{false,true}.Where(v=>v?s.Vtt:s.Srt))
            {
                var variants=new List<(string Lang,bool Translate,bool Bilingual)>();
                if(s.KeepOriginal||!s.NeedsTranslation)variants.Add((s.SourceLanguage,false,false));if(s.NeedsTranslation)variants.Add((s.TargetLanguage,true,false));if(s.Bilingual&&s.NeedsTranslation)variants.Add(($"{s.SourceLanguage}-{s.TargetLanguage}.bilingual",false,true));
                foreach(var variant in variants)
                {
                    string ext=vtt?"vtt":"srt",path=Path.Combine(artifacts.Workspace(job.Id),$"export/review.{variant.Lang}.{ext}");Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    await File.WriteAllTextAsync(path,SubtitleWriter.Write(document,vtt,variant.Translate,variant.Bilingual),SubtitleParser.StrictUtf8);
                    string? target=await output.CommitAsync(job.Id,path,$"{CueBridge.Application.Pipelines.JobPipeline.FileStem(job.Title,job.Snapshot.Source.VideoId)}.{variant.Lang}.{ext}",job.Snapshot.Output,CancellationToken.None);if(target is not null)files.Add(target);
                }
            }
            await artifacts.WriteJsonAsync(job.Id,"outputs.json",files,CancellationToken.None);HasUnexportedChanges=false;Summary="검토 문서를 내보냈다. 실제 청취·의미 확인은 별도다.";
        }catch(Exception ex){Summary=Errors.Safe(ex);}
    }
    private void Unload(){timer?.Stop();preview.Unload();mediaPath=null;lease?.Dispose();lease=null;OnPropertyChanged(nameof(Player));MediaState="미디어 미선택 · 실제 동기 미실행";}
    private async Task<IDisposable> AcquireOperationAsync()
    {
        if(ExecutionGate is null||!await ExecutionGate.WaitAsync(0))throw Errors.Selection("큐·분석·다른 검토 작업을 멈춘 뒤 실행해야 한다.");
        return new OperationLease(()=>ExecutionGate.Release());
    }
    private sealed class OperationLease(Action release):IDisposable{public void Dispose()=>release();}
    [RelayCommand] private async Task CloseReviewAsync(){await SaveDraftAsync();Unload();shell.Page="이력";}
    [RelayCommand] private async Task CleanupMediaAsync()
    {try{if(job is null)return;if(!await shell.Dialogs.ConfirmAsync("검토 마침·임시 미디어 정리","플레이어를 해제하고 이 작업의 임시 영상·음성만 삭제한다. 최종 출력과 사용자 선택 미디어는 보존한다. 다시 전사하려면 다운로드가 필요할 수 있다."))return;Unload();cleanup.DeleteOwnedMedia(job.Id,true,job.Terminal);MediaState="검토를 마치고 임시 미디어를 정리했다.";}catch(Exception ex){Summary=Errors.Safe(ex);}}
}
