using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CueBridge.Application.Abstractions;
using CueBridge.Application.Analysis;
using CueBridge.Application.Queue;
using CueBridge.Application.Translation;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Desktop.Services;
namespace CueBridge.Desktop.ViewModels;
public sealed partial class LinkRowViewModel : ObservableObject
{
    public AnalysisRow Analysis { get; }
    [ObservableProperty] private bool include;
    [ObservableProperty] private SubtitleTrack? selectedTrack;
    public ObservableCollection<SubtitleTrack> Tracks { get; }
    public int Line => Analysis.Line;
    public string Title => Analysis.Metadata?.Title ?? Analysis.Source?.VideoId ?? "잘못된 링크";
    public string Status => Analysis.Status;
    public string Route => Analysis.Metadata is null ? "조회 실패·실행 불가" : Analysis.Metadata.Attachments is not null ? "X 첨부 미디어" : Analysis.Metadata.Tracks.Count==0 ? "영상 → STT" : "기존 자막만";
    public string Details => Analysis.Error ?? (Analysis.Metadata?.Attachments is { } attachments ? $"이미지 {attachments.Count(a=>a.Kind=="photo")}개 · 동영상 {attachments.Count(a=>a.Kind!="photo")}개" : $"{Analysis.Metadata?.DurationMs/1000}초 · 영상/음성 포맷 {Analysis.Metadata?.Formats.Count}개");
    public LinkRowViewModel(AnalysisRow row) { Analysis=row; include=row.Status=="Ready"; Tracks=new(row.Metadata?.Tracks ?? []); selectedTrack=Tracks.FirstOrDefault(t=>!t.PlatformTranslated); }
}
public abstract partial class JobDraftViewModel : ObservableObject
{
    protected readonly ShellViewModel Shell;
    protected readonly AnalyzeLinksHandler Analyzer;
    protected readonly IJobRepository Jobs;
    protected readonly SettingsStore Settings;
    protected readonly IArtifactStore Artifacts;
    private CancellationTokenSource? analysisCancellation;
    [ObservableProperty] private string linksText="";
    [ObservableProperty] private string outputDirectory;
    [ObservableProperty] private string message="링크를 입력하고 분석해야 한다. 재생목록은 확장하지 않는다.";
    [ObservableProperty] private LinkRowViewModel? selectedRow;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private ConflictPolicy conflictPolicy=ConflictPolicy.Rename;
    public ConflictPolicy[] ConflictPolicies => Enum.GetValues<ConflictPolicy>();
    public ObservableCollection<LinkRowViewModel> Rows { get; }=[];
    public bool CanAnalyze=>!IsBusy&&!string.IsNullOrWhiteSpace(LinksText);
    public bool CanEnqueue=>!IsBusy&&Rows.Any(r=>r.Analysis.Status=="Ready");
    protected JobDraftViewModel(ShellViewModel shell,AnalyzeLinksHandler analyzer,IJobRepository jobs,SettingsStore settings,IArtifactStore artifacts)
    { Shell=shell;Analyzer=analyzer;Jobs=jobs;Settings=settings;Artifacts=artifacts;outputDirectory=settings.Read().OutputDirectory;Rows.CollectionChanged+=(_,_)=>{AnalyzeCommand.NotifyCanExecuteChanged();EnqueueCommand.NotifyCanExecuteChanged();}; }
    partial void OnLinksTextChanged(string value) { analysisCancellation?.Cancel(); Rows.Clear(); Message="링크가 변경되었다. 다시 분석해야 한다.";AnalyzeCommand.NotifyCanExecuteChanged();EnqueueCommand.NotifyCanExecuteChanged(); }
    partial void OnIsBusyChanged(bool value){AnalyzeCommand.NotifyCanExecuteChanged();EnqueueCommand.NotifyCanExecuteChanged();}
    partial void OnSelectedRowChanged(LinkRowViewModel? value) { OnPropertyChanged(nameof(FormatsSummary)); }
    public string FormatsSummary => SelectedRow?.Analysis.Metadata is { } meta ? meta.Attachments is { } attachments ? string.Join("\n",attachments.Select(a=>$"{a.Index}. {a.Kind} · {a.Extension}")) : string.Join("\n",meta.Formats.Where(f=>f.HasVideo || f.HasAudio).Select(f=>f.ToString())) : "분석 행을 선택하면 실제 가용 포맷을 표시한다.";
    [RelayCommand(CanExecute=nameof(CanAnalyze))] private async Task AnalyzeAsync()
    {
        analysisCancellation?.Cancel(); analysisCancellation=new(); IsBusy=true; Rows.Clear(); Message="순차 분석 중이다. 큐 실행 중에는 대기한다.";
        try
        {
            var rows=await Analyzer.AnalyzeAsync(LinksText,analysisCancellation.Token);
            foreach(var row in rows) Rows.Add(new(row)); SelectedRow=Rows.FirstOrDefault(); Message=$"분석 {Rows.Count}행 · 실행 가능 {Rows.Count(r=>r.Include)}행이다. 제외할 행은 체크를 해제해야 한다.";
        }
        catch(Exception ex) { Message=Errors.Safe(ex); }
        finally { IsBusy=false; }
    }
    [RelayCommand] private void CancelAnalysis() => analysisCancellation?.Cancel();
    [RelayCommand] private async Task ChooseOutputAsync() { string? folder=await Shell.Dialogs.FolderAsync(); if(folder is not null) OutputDirectory=folder; }
    protected abstract Task<PurposeOptions> OptionsAsync(LinkRowViewModel row);
    public Task<PurposeOptions> PreparedOptionsAsync(LinkRowViewModel row)=>OptionsAsync(row);
    public virtual Task SaveInputsAsync(Guid id,PurposeOptions options) => Task.CompletedTask;
    [RelayCommand(CanExecute=nameof(CanEnqueue))] private async Task EnqueueAsync()
    {
        IsBusy=true;
        try
        {
            var selected=Rows.Where(r=>r.Include).ToArray();
            if(selected.Length==0 || selected.Any(r=>r.Analysis.Status!="Ready")) throw Errors.Selection("분석 완료된 행을 명시적으로 선택해야 한다.");
            var prepared=new List<(Guid Id,LinkRowViewModel Row,JobOptionsSnapshot Snapshot)>();
            foreach(var row in selected)
            {
                var snapshot=new JobOptionsSnapshot(row.Analysis.Source!,new OutputOptions(OutputDirectory,ConflictPolicy),await OptionsAsync(row)); snapshot.Validate(); prepared.Add((Guid.NewGuid(),row,snapshot));
                Message=snapshot.Options switch
                {
                    XMediaOptions x=>$"X 이미지 {x.Images} · 동영상 {x.Videos} · 게시물 첨부 전체",
                    VideoOptions v=>$"실제 선택 영상 {v.VideoFormat} + 음성 {v.AudioFormat??"영상에 포함"} · {v.Container} · 재인코딩 허용 {v.AllowTranscode} · {v.SectionText}",
                    AudioOptions a=>$"실제 오디오 전용 선택 {a.AudioFormat} · 출력 {a.Format} · 재인코딩 {a.AllowTranscode}",
                    SubtitleOptions s=>$"{s.Route} · 원본 {s.SourceLanguage} → {s.TargetLanguage} · {s.Stt?.Mode}",_=>""
                };
            }
            string summary=string.Join("\n",prepared.Select(p=>$"• {p.Row.Title}\n  {p.Snapshot.Kind} · {(p.Snapshot.Options is SubtitleOptions s ? s.Route + (s.NeedsRemote ? $" · {s.Provider} · 번역 {s.TranslationModel} · STT {s.Stt?.Model} · 한도 ${s.BudgetUsd} · 텍스트 {s.TextConsent}/음성 {s.AudioConsent} · 가격 {s.Price?.VerifiedAt:yyyy-MM-dd}" : s.Provider==Provider.Local&&s.NeedsTranslation?$" · 로컬 LLM {s.TranslationModel} · 외부 API 호출 없음":" · 유료 API 없음") : "AI 사용 없음 · API 키 불필요")}"));
            summary+="\n\n실제 선택:\n"+string.Join("\n",prepared.Select(p=>p.Snapshot.Options switch
            {
                XMediaOptions x=>$"X 이미지 {x.Images}, 동영상 {x.Videos} · 원본 크기 이미지/최고 비트레이트 MP4 · 첨부 전체 저장",
                VideoOptions v=>$"영상 {v.VideoFormat}, 음성 {v.AudioFormat??"영상에 포함"}, {v.Container}, 재인코딩 허용 {v.AllowTranscode}, {v.SectionText}",
                AudioOptions a=>$"오디오 스트림 {a.AudioFormat}, 출력 {a.Format}, 변환 {a.AllowTranscode}",
                SubtitleOptions s=>$"자막 {s.TrackId??"영상에서 새 전사"}, {s.SourceLanguage} → {s.TargetLanguage}, 원문 보관 {s.KeepOriginal}, 이중 언어 {s.Bilingual}",_=>""
            }));
            if(!await Shell.Dialogs.ConfirmAsync("실행 전 확인",summary + "\n\n출력: " + OutputDirectory + "\n동일 이름 정책: " + ConflictPolicy + "\n권한이 있는 콘텐츠만 처리한다. 선택한 전송 범위와 비용 상한을 확인하고 큐에 추가한다.")) return;
            foreach(var p in prepared)
            { await SaveInputsAsync(p.Id,p.Snapshot.Options); await Jobs.AddAsync(new Job(p.Id,0,JobState.Queued,1,p.Snapshot,p.Row.Title)); }
            Message=$"{prepared.Count}개 작업을 추가했다."; await Shell.RefreshAsync(); Shell.Page="큐"; await Shell.Coordinator.StartAsync();
        }
        catch(Exception ex) { Message=Errors.Safe(ex); }
        finally { IsBusy=false; }
    }
}
public sealed partial class VideoDownloadViewModel : JobDraftViewModel
{
    [ObservableProperty] private bool xImages = true;
    [ObservableProperty] private bool xVideos = true;
    [ObservableProperty] private string container="mkv";
    [ObservableProperty] private int requestedHeight;
    [ObservableProperty] private bool allowTranscode;
    [ObservableProperty] private string sectionStart="";
    [ObservableProperty] private string sectionEnd="";
    [ObservableProperty] private MissingQualityPolicy missingQuality=MissingQualityPolicy.Ask;
    public string[] Containers => ["mkv","mp4","webm"];
    public int[] Heights => [0,2160,1440,1080,720,480,360];
    public MissingQualityPolicy[] MissingPolicies => Enum.GetValues<MissingQualityPolicy>();
    public VideoDownloadViewModel(ShellViewModel s,AnalyzeLinksHandler a,IJobRepository j,SettingsStore st,IArtifactStore f):base(s,a,j,st,f) { }
    protected override Task<PurposeOptions> OptionsAsync(LinkRowViewModel row)
    {
        if (row.Analysis.Metadata?.Attachments is { } attachments)
        {
            if (!attachments.Any(a=>a.Kind=="photo" ? XImages : XVideos)) throw Errors.Selection("선택한 종류의 X 첨부 미디어가 없다.");
            return Task.FromResult<PurposeOptions>(new XMediaOptions(XImages,XVideos));
        }
        var options=new VideoOptions(RequestedHeight==0 ? null : RequestedHeight,Container,MissingQuality,AllowTranscode,StartSeconds:VideoOptions.ParseTime(SectionStart),EndSeconds:VideoOptions.ParseTime(SectionEnd));
        var selected=MediaSelectionResolver.Video(row.Analysis.Metadata!,options);
        return Task.FromResult<PurposeOptions>(options with { VideoFormat=selected.Video.Id,AudioFormat=selected.Audio?.Id });
    }
}
public sealed partial class AudioSaveViewModel : JobDraftViewModel
{
    [ObservableProperty] private string format="source";
    [ObservableProperty] private int bitrate=192;
    [ObservableProperty] private int sampleRate=48000;
    [ObservableProperty] private int channels=2;
    public string[] Formats => ["source","mp3","m4a","wav"];
    public int[] Bitrates => [128,192,256,320];
    public int[] SampleRates => [16000,44100,48000];
    public bool ConvertEnabled => Format!="source";
    partial void OnFormatChanged(string value)=>OnPropertyChanged(nameof(ConvertEnabled));
    public AudioSaveViewModel(ShellViewModel s,AnalyzeLinksHandler a,IJobRepository j,SettingsStore st,IArtifactStore f):base(s,a,j,st,f) { }
    protected override Task<PurposeOptions> OptionsAsync(LinkRowViewModel row) => Task.FromResult<PurposeOptions>(new AudioOptions(Format,Bitrate,SampleRate,Channels,Format!="source",MediaSelectionResolver.Audio(row.Analysis.Metadata!).Id));
}
public sealed partial class SubtitlesViewModel : JobDraftViewModel
{
    private readonly IAiGateway ai;
    [ObservableProperty] private Provider provider;
    [ObservableProperty] private string? translationModel;
    [ObservableProperty] private string sourceLanguage="en";
    [ObservableProperty] private string targetLanguage="ko";
    [ObservableProperty] private SttMode sttMode;
    [ObservableProperty] private string apiSttModel="whisper-1";
    [ObservableProperty] private bool apiTimestampVerified;
    [ObservableProperty] private bool srt=true;
    [ObservableProperty] private bool vtt;
    [ObservableProperty] private bool keepOriginal=true;
    [ObservableProperty] private bool bilingual;
    [ObservableProperty] private bool keepMedia;
    [ObservableProperty] private bool textConsent;
    [ObservableProperty] private bool audioConsent;
    [ObservableProperty] private bool regenerate;
    [ObservableProperty] private string glossary="";
    public ObservableCollection<string> Models { get; }=[];
    public Provider[] Providers => [Provider.Local,Provider.None,Provider.OpenAI,Provider.Anthropic];
    public bool IsLocalProvider=>Provider==Provider.Local;
    public bool IsRemoteProvider=>Provider is Provider.OpenAI or Provider.Anthropic;
    public SttMode[] SttModes => Enum.GetValues<SttMode>();
    public SubtitlesViewModel(ShellViewModel s,AnalyzeLinksHandler a,IJobRepository j,SettingsStore st,IArtifactStore f,IAiGateway gateway):base(s,a,j,st,f)
    { ai=gateway;var d=st.Read();ApplyTranslationDefaults(d.Provider,d.TranslationModel); }
    public void ApplyTranslationDefaults(Provider provider,string? model)
    {
        Provider=provider;Models.Clear();
        string? selected=provider==Provider.Local?LocalAiDefaults.Model:model;
        if(selected is not null)Models.Add(selected);TranslationModel=selected;
    }
    partial void OnProviderChanged(Provider value)
    {
        Models.Clear();if(value==Provider.Local)Models.Add(LocalAiDefaults.Model);
        TranslationModel=value==Provider.Local?LocalAiDefaults.Model:null;
        OnPropertyChanged(nameof(IsLocalProvider));OnPropertyChanged(nameof(IsRemoteProvider));
    }
    [RelayCommand]private void OpenLocalLlmSettings()=>Shell.Page="설정";
    [RelayCommand] private async Task RefreshModelsAsync()
    { try { var generation=Provider;var list=await ai.ModelsAsync(generation,CancellationToken.None);if(generation!=Provider)return;if(generation==Provider.Local){Message=list.Any(m=>m.Id==LocalAiDefaults.Model)?"로컬 LLM 설치 확인 완료. API 키 없이 번역할 수 있습니다.":"로컬 LLM이 없습니다. 설정에서 기본 모델 다운로드를 눌러 설치하세요.";return;}Models.Clear();foreach(var m in list.Where(m=>m.Translation))Models.Add(m.Id); Message="목록 조회 완료다. 실제 유료 실행 권한 검증과는 다르다."; }catch(Exception ex){Message=Errors.Safe(ex);} }
    protected override async Task<PurposeOptions> OptionsAsync(LinkRowViewModel row)
    {
        var defaults=Settings.Read();var track=Regenerate ? null : row.SelectedTrack;
        string language=track?.Language ?? SourceLanguage;
        SttOptions? stt=null;
        if(track is null)
        {
            if(row.Analysis.Metadata!.Tracks.Count>0 && !Regenerate) throw Errors.Selection("기존 트랙을 선택하거나 명시적으로 새 전사를 선택해야 한다.");
            string hash=defaults.LocalModelHash;
            if(SttMode==SttMode.Local && File.Exists(defaults.LocalModel)) hash=await Artifacts.HashAsync(defaults.LocalModel,CancellationToken.None);
            stt=new(SttMode,SttMode==SttMode.Local ? defaults.LocalModel : ApiSttModel,hash,defaults.LocalEngine,ApiTimestampVerified);
        }
        var glossaryMap=GlossaryService.Parse(Glossary);string glossaryHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(glossaryMap)));
        return new SubtitleOptions(track is null ? SubtitleRoute.NewTranscription : SubtitleRoute.ExistingTrack,language,TargetLanguage,track?.Id,Provider,TranslationModel,stt,Srt,Vtt,KeepOriginal,Bilingual,defaults.BudgetUsd,defaults.Price,TextConsent,AudioConsent,KeepMedia,glossaryHash);
    }
    public override Task SaveInputsAsync(Guid id,PurposeOptions options)
    {
        var terms=GlossaryService.Parse(Glossary);string hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(terms)));
        if(options is not SubtitleOptions s||s.GlossaryHash!=hash)throw Errors.Selection("확인 중 용어집이 변경되었다. 실행 요약을 다시 확인해야 한다.");
        return Artifacts.WriteJsonAsync(id,$"input/glossary-{hash}.json",terms,CancellationToken.None);
    }
}
