using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Application.Pipelines;
using CueBridge.Application.Translation;
using CueBridge.Application.Transcription;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Media;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Security;
using CueBridge.Infrastructure.Stt;
using CueBridge.Infrastructure.Tools;
using LibVLCSharp.Shared;

if(args.Length<3)throw new ArgumentException("Usage: sample.mp4 whisper-cli.exe model.bin [absolute profile]");
var profile=new AppPaths(args.Length>3?args[3]:Path.Combine(Path.GetTempPath(),"CueBridge-smoke",Guid.NewGuid().ToString("N")));
var factory=new SqliteConnectionFactory(profile);factory.Initialize();var jobs=new SqliteJobRepository(factory);var files=new ArtifactStore(profile);var runner=new ProcessRunner();var registry=new ToolRegistry(runner);var processor=new FfmpegAdapter(runner,registry);var local=new WhisperCppAdapter(runner,files);var ledger=new SqliteRequestLedger(factory);var gate=new RemoteCallGate(ledger);var ai=new NoAi();var source=new LocalSource(args[0]);
var pipeline=new JobPipeline(source,source,source,processor,files,new OutputCommitter(factory,files),new TranslationService(ai,files,gate),new TranscriptionService(processor,local,ai,files,gate));
string modelHash=await files.HashAsync(args[2],default);var outputs=new List<object>();
foreach(var options in new PurposeOptions[]{new VideoOptions(),new AudioOptions("mp3",AllowTranscode:true),new SubtitleOptions(SubtitleRoute.ExistingTrack,"en","en","manual:en",Srt:true,Vtt:true),new SubtitleOptions(SubtitleRoute.NewTranscription,"en","en",Stt:new(SttMode.Local,args[2],modelHash,args[1]),Srt:true,Vtt:true)})
{
    var job=new Job(Guid.NewGuid(),0,JobState.Queued,1,new(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.Combine(profile.Data,"output")),options),"Synthetic CueBridge sample");await jobs.AddAsync(job);
    int previous=source.VideoCalls;var result=await pipeline.RunAsync(job,step=>{Console.WriteLine($"{job.Snapshot.Kind}: {step}");return Task.CompletedTask;},default);
    if(options is SubtitleOptions{Route:SubtitleRoute.ExistingTrack}&&source.VideoCalls!=previous)throw new Exception("INV-01");
    outputs.Add(new{job.Id,Kind=job.Snapshot.Kind.ToString(),options,Files=result.Outputs.Select(p=>new{Name=Path.GetFileName(p),Size=new FileInfo(p).Length,Hash=files.HashAsync(p,default).GetAwaiter().GetResult()}),AiCalls=0});
}
string secretScope="CueBridge.Smoke."+Guid.NewGuid().ToString("N");var keyStore=new OsSecretStore(runner,secretScope);const string canary="CueBridge-synthetic-test-canary-not-a-real-api-key";
await keyStore.WriteAsync(Provider.OpenAI,canary,default);try{if(await new OsSecretStore(runner,secretScope).ReadAsync(Provider.OpenAI,default)!=canary)throw new Exception("Secret persistence");}finally{await keyStore.DeleteAsync(Provider.OpenAI,default);}
Core.Initialize();var seekResults=new List<long>();
using(var vlc=new LibVLC("--vout=dummy","--aout=dummy","--no-metadata-network-access"))
using(var player=new MediaPlayer(vlc))
using(var media=new LibVLCSharp.Shared.Media(vlc,args[0],FromType.FromPath))
{
    player.Media=media;if(!player.Play())throw new Exception("VLC start failed");
    for(int i=0;i<50&&player.Time<=0;i++)await Task.Delay(100);
    foreach(long time in new long[]{1000,8000,16000}){player.Time=time;await Task.Delay(300);if(Math.Abs(player.Time-time)>1500)throw new Exception("VLC seek mismatch");seekResults.Add(player.Time);}
    player.Pause();player.Stop();
}
await using(var exclusive=new FileStream(args[0],FileMode.Open,FileAccess.ReadWrite,FileShare.None)){if(exclusive.Length==0)throw new Exception("Sample lost");}
await File.WriteAllTextAsync(Path.Combine(profile.Data,"smoke-results.json"),JsonSerializer.Serialize(new{Runtime=Environment.Version.ToString(),Profile=profile.Data,Source="Locally generated SAPI speech + FFmpeg testsrc, not YouTube",Outputs=outputs,KeyStore="Windows write/new-instance read/delete passed",MediaBackend=new{Play=true,Seek=seekResults,DisposedFileUnlocked=true,VideoOutput="dummy",AudioOutput="dummy",HumanListening="NotRun"}},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("PASS "+profile.Data);

sealed class NoAi:IAiGateway
{public Task<IReadOnlyList<ModelDescriptor>>ModelsAsync(Provider p,CancellationToken ct)=>throw new Exception("AI forbidden");public Task<TranslationResult>TranslateAsync(Provider p,string m,TranslationRequest r,CancellationToken ct)=>throw new Exception("AI forbidden");public Task<IReadOnlyList<SubtitleCue>>TranscribeAsync(SubtitleOptions o,string a,CancellationToken ct)=>throw new Exception("AI forbidden");}
sealed class LocalSource(string sample):IMetadataSource,ISubtitleSource,IMediaDownloader
{
    public int VideoCalls;
    public Task<MediaMetadata>InspectAsync(SourceVideo s,CancellationToken ct)=>Task.FromResult(new MediaMetadata(s,"Synthetic sample",0,[new("manual:en","en",true)],[new("local","mp4","avc1","aac",360,new FileInfo(sample).Length)]));
    public async Task<string>DownloadTrackAsync(SourceVideo s,CueBridge.Domain.Media.SubtitleTrack t,string dir,CancellationToken ct){Directory.CreateDirectory(dir);string p=Path.Combine(dir,"original.srt");await File.WriteAllTextAsync(p,"1\n00:00:01,000 --> 00:00:03,000\nWelcome to CueBridge.\n\n2\n00:00:04,000 --> 00:00:06,000\nThis is a local test.\n",ct);return p;}
    public Task<string>DownloadVideoAsync(MediaMetadata m,VideoOptions o,string dir,CancellationToken ct){VideoCalls++;Directory.CreateDirectory(dir);string target=Path.Combine(dir,"source-video.mp4");File.Copy(sample,target,true);return Task.FromResult(target);}
    public async Task<string>DownloadAudioAsync(MediaMetadata m,AudioOptions o,string dir,CancellationToken ct){Directory.CreateDirectory(dir);string target=Path.Combine(dir,"source-audio.wav");var runner=new ProcessRunner();var tools=new ToolRegistry(runner);return await new FfmpegAdapter(runner,tools).ExtractAsync(sample,target,ct);}
}
