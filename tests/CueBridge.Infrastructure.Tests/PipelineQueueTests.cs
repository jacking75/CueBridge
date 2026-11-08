using CueBridge.Application.Abstractions;
using CueBridge.Application.Pipelines;
using CueBridge.Application.Queue;
using CueBridge.Application.Translation;
using CueBridge.Application.Transcription;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;
namespace CueBridge.Infrastructure.Tests;
public sealed class PipelineQueueTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"CueBridge-pipeline-tests",Guid.NewGuid().ToString("N"));
    private readonly SqliteJobRepository repo;private readonly ArtifactStore artifacts;private readonly SqliteRequestLedger ledger;private readonly OutputCommitter output;
    public PipelineQueueTests(){var factory=new SqliteConnectionFactory(new(root));factory.Initialize();repo=new(factory);artifacts=new(new(root));ledger=new(factory);output=new(factory,artifacts);}
    private Job Job(PurposeOptions o)=>new(Guid.NewGuid(),0,JobState.Queued,1,new(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.Combine(root,"output")),o),"test");
    [Theory][InlineData(true,true,4)][InlineData(true,false,2)][InlineData(false,true,2)]
    public async Task XPipelineCommitsSelectedAttachmentsAndReusesDownloads(bool images,bool videos,int count)
    {
        var source=VideoUrl.Parse("https://x.com/user/status/1234567890123456789");
        var fake=new Ports{Metadata=CueBridge.Infrastructure.Media.XMediaAdapter.ParseMetadata(source,XMediaTests.MixedPost)};
        var remote=new RemoteCallGate(ledger);
        var pipeline=new JobPipeline(fake,fake,fake,fake,artifacts,output,new(fake,artifacts,remote),new(fake,fake,fake,artifacts,remote),postDownload:fake);
        var job=new Job(Guid.NewGuid(),0,JobState.Queued,1,new(source,new(Path.Combine(root,"output")),new XMediaOptions(images,videos)),"X post");
        await repo.AddAsync(job);
        Assert.IsType<XMediaOptions>((await repo.ListAsync()).Single().Snapshot.Options);
        var result=await pipeline.RunAsync(job,_=>Task.CompletedTask,default);
        Assert.Equal(count,result.Outputs.Count); Assert.All(result.Outputs,p=>Assert.True(File.Exists(p)));
        Assert.Equal(0,fake.AiCalls+fake.VideoCalls+fake.AudioCalls+fake.TrackCalls);
        Assert.Equal(videos?2:0,fake.Calls.Count(c=>c=="probe"));
        var repeated=await pipeline.RunAsync(job,_=>Task.CompletedTask,default);
        Assert.Equal(count,fake.PostCalls); Assert.Equal(result.Outputs,repeated.Outputs);
        Assert.Equal(count,Directory.GetFiles(job.Snapshot.Output.Directory).Length);
    }
    [Theory][InlineData("existing")][InlineData("new")][InlineData("video")][InlineData("audio")]
    public async Task RealPipelineEnforcesPurposeIsolation(string kind)
    {
        var fake=new Ports();var remote=new RemoteCallGate(ledger);var p=new JobPipeline(fake,fake,fake,fake,artifacts,output,new(fake,artifacts,remote),new(fake,fake,fake,artifacts,remote));
        PurposeOptions options=kind switch{"existing"=>new SubtitleOptions(SubtitleRoute.ExistingTrack,"en","en","manual:en",Vtt:true),"new"=>new SubtitleOptions(SubtitleRoute.NewTranscription,"en","en",Stt:new()),"video"=>new VideoOptions(),_=>new AudioOptions()};
        var j=Job(options);await repo.AddAsync(j);var result=await p.RunAsync(j,_=>Task.CompletedTask,default);Assert.NotEmpty(result.Outputs);Assert.Equal(0,fake.AiCalls);
        Assert.Equal(kind is "new" or "video"?1:0,fake.VideoCalls);Assert.Equal(kind=="audio"?1:0,fake.AudioCalls);
        if(kind=="new"){Assert.True(fake.Calls.IndexOf("video")<fake.Calls.IndexOf("probe"));Assert.True(fake.Calls.IndexOf("probe")<fake.Calls.IndexOf("extract"));Assert.True(fake.Calls.IndexOf("extract")<fake.Calls.IndexOf("local-stt"));}
        int downloads=fake.VideoCalls+fake.AudioCalls+fake.TrackCalls;
        await p.RunAsync(j,_=>Task.CompletedTask,default);Assert.Equal(downloads,fake.VideoCalls+fake.AudioCalls+fake.TrackCalls);
    }
    [Fact]public async Task CoordinatorRunsThreeInOrderAndContinuesAfterFailure()
    {
        var ids=new List<Guid>();for(int i=0;i<3;i++){var j=Job(new VideoOptions());ids.Add(j.Id);await repo.AddAsync(j);}
        var p=new QueuePipeline(ids[1]);await using var c=new JobCoordinator(repo,p,ledger,new(1,1));await c.StartAsync();
        for(int i=0;i<500&&c.IsRunning;i++)await Task.Delay(10);
        Assert.False(c.IsRunning);Assert.Equal(ids,p.Order);Assert.Equal(1,p.MaximumActive);var jobs=await repo.ListAsync();Assert.Equal(new[]{JobState.Completed,JobState.Failed,JobState.Completed},jobs.Select(j=>j.State));
    }
    [Fact]public async Task TranslationPreservesCueTimesAndReusesSuccessfulChunk()
    {
        var fake=new Ports{AllowTranslation=true};var remote=new RemoteCallGate(ledger);var pipeline=new JobPipeline(fake,fake,fake,fake,artifacts,output,new(fake,artifacts,remote),new(fake,fake,fake,artifacts,remote));
        var options=new SubtitleOptions(SubtitleRoute.ExistingTrack,"en","ko","manual:en",Provider.OpenAI,"fixed-model",Vtt:true,Bilingual:true,Price:new(1,1,1,"https://example.test/pricing",DateTimeOffset.UtcNow,Provider.OpenAI,"fixed-model"),TextConsent:true);
        var j=Job(options);await repo.AddAsync(j);var result=await pipeline.RunAsync(j,_=>Task.CompletedTask,default);Assert.Equal(6,result.Outputs.Count);Assert.Equal(1,fake.AiCalls);Assert.Equal(0,fake.VideoCalls+fake.AudioCalls);
        var source=await artifacts.ReadJsonAsync<SubtitleDocument>(j.Id,"documents/source.json",default);var translated=await artifacts.ReadJsonAsync<SubtitleDocument>(j.Id,"documents/current.json",default);Assert.Equal(source!.Cues.Select(c=>(c.Id,c.StartMs,c.EndMs)),translated!.Cues.Select(c=>(c.Id,c.StartMs,c.EndMs)));
        await pipeline.RunAsync(j,_=>Task.CompletedTask,default);Assert.Equal(1,fake.AiCalls);
    }
    [Fact]public async Task CancelStopsBeforeLateCompletion()
    {
        var j=Job(new VideoOptions());await repo.AddAsync(j);var p=new QueuePipeline(null,true);await using var c=new JobCoordinator(repo,p,ledger,new(1,1));await c.StartAsync();await p.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));c.Cancel(j.Id);
        for(int i=0;i<500&&c.IsRunning;i++)await Task.Delay(10);Assert.Equal(JobState.Cancelled,(await repo.ListAsync()).Single().State);
    }
    [Fact]public async Task PauseWaitsForBoundaryThenResumeUsesNewAttempt()
    {
        var j=Job(new VideoOptions());await repo.AddAsync(j);var p=new QueuePipeline();await using var c=new JobCoordinator(repo,p,ledger,new(1,1));await c.StartAsync();await p.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));c.Pause();
        for(int i=0;i<500&&c.IsRunning;i++)await Task.Delay(10);Assert.Equal(JobState.Paused,(await repo.ListAsync()).Single().State);await c.RetryAsync(j.Id);await c.StartAsync();for(int i=0;i<500&&c.IsRunning;i++)await Task.Delay(10);Assert.Equal(2,(await repo.ListAsync()).Single().Attempt);
    }
    private sealed class QueuePipeline(Guid? fail=null,bool block=false):IJobPipeline
    {
        public List<Guid>Order=[];public int MaximumActive;private int active;public TaskCompletionSource Started=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<PipelineResult>RunAsync(Job job,Func<string,Task> boundary,CancellationToken ct){int count=Interlocked.Increment(ref active);MaximumActive=Math.Max(count,MaximumActive);Order.Add(job.Id);Started.TrySetResult();try{await Task.Delay(block?30000:100,ct);await boundary("test");if(job.Id==fail)throw new AppException("TestFailure","injected");return new([],false);}finally{Interlocked.Decrement(ref active);}}
    }
    private sealed class Ports:IMetadataSource,ISubtitleSource,IMediaDownloader,IMediaProcessor,ILocalTranscriber,IAiGateway,IPostMediaDownloader
    {
        public MediaMetadata? Metadata;
        public int PostCalls;
        public async Task<string>DownloadAsync(PostMedia item,string dir,CancellationToken ct){PostCalls++;Directory.CreateDirectory(dir);string path=Path.Combine(dir,$"post-video-{item.Index}.{item.Extension}");await File.WriteAllTextAsync(path,$"media-{item.Index}",ct);return path;}
        public int VideoCalls,AudioCalls,TrackCalls,AiCalls;public bool AllowTranslation;public List<string>Calls=[];
        private static readonly SubtitleDocument Doc=new(Guid.NewGuid(),"en",[new("c000001",0,1000,"hello")]);
        public Task<MediaMetadata>InspectAsync(SourceVideo s,CancellationToken ct)=>Task.FromResult(Metadata ?? new MediaMetadata(s,"test",1000,[new("manual:en","en",true)],[new("video","mp4","avc1","aac",360,10),new("audio","m4a","none","aac",0,10)]));
        public async Task<string>DownloadTrackAsync(SourceVideo s,SubtitleTrack t,string dir,CancellationToken ct){TrackCalls++;Directory.CreateDirectory(dir);string p=Path.Combine(dir,"original.srt");await File.WriteAllTextAsync(p,SubtitleWriter.Write(Doc,false),ct);return p;}
        public async Task<string>DownloadVideoAsync(MediaMetadata m,VideoOptions o,string dir,CancellationToken ct){VideoCalls++;Calls.Add("video");Directory.CreateDirectory(dir);string p=Path.Combine(dir,"source-video.mkv");await File.WriteAllTextAsync(p,"video",ct);return p;}
        public async Task<string>DownloadAudioAsync(MediaMetadata m,AudioOptions o,string dir,CancellationToken ct){AudioCalls++;Directory.CreateDirectory(dir);string p=Path.Combine(dir,"source-audio.wav");await File.WriteAllTextAsync(p,"audio",ct);return p;}
        public Task<MediaProbe>ProbeAsync(string p,CancellationToken ct){Calls.Add("probe");return Task.FromResult(new MediaProbe(1000,p.Contains("video"),true,p.Contains("video")?360:0,"matroska"));}
        public async Task<string>ExtractAsync(string p,string t,CancellationToken ct,long? s=null,long? l=null){Calls.Add("extract");Directory.CreateDirectory(Path.GetDirectoryName(t)!);await File.WriteAllTextAsync(t,"wav",ct);return t;}
        public Task<string>ConvertAudioAsync(string p,AudioOptions o,string t,CancellationToken ct)=>Task.FromResult(p);
        public Task<SubtitleDocument>TranscribeAsync(SttOptions o,string a,string l,CancellationToken ct){Calls.Add("local-stt");return Task.FromResult(Doc);}
        public Task<IReadOnlyList<ModelDescriptor>>ModelsAsync(Provider p,CancellationToken ct){AiCalls++;throw new Exception("AI forbidden");}
        public Task<TranslationResult>TranslateAsync(Provider p,string m,TranslationRequest r,CancellationToken ct){AiCalls++;if(!AllowTranslation)throw new Exception("AI forbidden");Assert.Equal(Provider.OpenAI,p);Assert.Equal("fixed-model",m);return Task.FromResult(new TranslationResult(System.Text.Json.JsonSerializer.Serialize(new{items=r.Items.Select(i=>new{id=i.Id,text="번역 "+i.Text})}),100,100));}
        public Task<IReadOnlyList<SubtitleCue>>TranscribeAsync(SubtitleOptions o,string a,CancellationToken ct){AiCalls++;throw new Exception("AI forbidden");}
    }
    public void Dispose(){Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
}
