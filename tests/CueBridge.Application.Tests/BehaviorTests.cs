using CueBridge.Application.Abstractions;
using CueBridge.Application.Planning;
using CueBridge.Application.Translation;
using CueBridge.Application.Transcription;
using CueBridge.Application.Queue;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
namespace CueBridge.Application.Tests;
public class BehaviorTests
{
    [Theory][InlineData(true)][InlineData(false)] public void XDownloadsOnlyProbeWhenVideosSelected(bool videos)
    {
        var snapshot=new JobOptionsSnapshot(VideoUrl.Parse("https://x.com/user/status/123"),new(Path.GetTempPath()),new XMediaOptions(true,videos));
        var plan=ExecutionPlanBuilder.Build(snapshot);
        Assert.Contains("DownloadPostMedia",plan);Assert.Equal(videos,plan.Contains("ProbeVideo"));
        Assert.DoesNotContain("Translate",plan);Assert.DoesNotContain("Transcribe",plan);
    }
    private static JobOptionsSnapshot Snapshot(PurposeOptions options)=>new(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.GetTempPath()),options);
    [Fact] public void ExistingSubtitlesCannotDownloadMedia(){var plan=ExecutionPlanBuilder.Build(Snapshot(new SubtitleOptions(SubtitleRoute.ExistingTrack,"en","en","manual:en")));Assert.DoesNotContain("DownloadVideo",plan);Assert.DoesNotContain("DownloadAudio",plan);Assert.Contains("TranslationNotRequired",plan);}
    [Theory][InlineData(true)][InlineData(false)]public void DownloadsHaveNoAiSteps(bool video){var plan=ExecutionPlanBuilder.Build(Snapshot(video?new VideoOptions():new AudioOptions()));Assert.DoesNotContain("Translate",plan);Assert.DoesNotContain("Transcribe",plan);}
    [Fact]public void NewSubtitlesMustDownloadVideoBeforeTranscription(){var p=ExecutionPlanBuilder.Build(Snapshot(new SubtitleOptions(SubtitleRoute.NewTranscription,"en","en",Stt:new()))).ToList();Assert.True(p.IndexOf("DownloadVideo")<p.IndexOf("Transcribe"));Assert.True(p.IndexOf("ProbeVideo")<p.IndexOf("ExtractAudio"));Assert.DoesNotContain("DownloadAudio",p);}
    [Theory]
    [InlineData("{\"items\":[{\"id\":\"a\",\"text\":\"ok\"},{\"id\":\"a\",\"text\":\"dup\"}]}")]
    [InlineData("{\"items\":[]}")]
    [InlineData("{\"items\":[{\"id\":\"a\",\"text\":\"\"}]}")]
    [InlineData("{\"items\":[{\"id\":\"a\",\"text\":\"ok\",\"start\":0}]}")]
    [InlineData("```json\n{\"items\":[]}\n```")]
    public void TranslationRejectsBrokenIdOrTimeMutation(string json)=>Assert.Throws<AppException>(()=>TranslationResponseValidator.Parse(json,[new("a","hello")]));
    [Fact]public void TranslationCanReorderButNotCreateIds(){var result=TranslationResponseValidator.Parse("{\"items\":[{\"id\":\"b\",\"text\":\"둘\"},{\"id\":\"a\",\"text\":\"하나\"}]}",[new("a","one"),new("b","two")]);Assert.Equal("하나",result["a"]);}
    [Fact]public void ChunkingUsesContentBudget(){var cues=new[]{new SubtitleCue("a",0,1,new string('x',1000)),new SubtitleCue("b",1,2,new string('x',1000))};Assert.Equal(2,TranslationChunker.Split(cues,1300).Count);}
    [Fact]public void GlossaryRejectsConflictingDuplicates()=>Assert.Throws<AppException>(()=>GlossaryService.Parse("a\tfirst\na\tsecond"));
    [Fact]public void OnlyConfirmedUnprocessed429CanAutoRetry()
    {Assert.NotNull(RetryPolicy.Delay(new AppException("RateLimited","429",true),1));Assert.Null(RetryPolicy.Delay(new AppException("RateLimited","429",true),4));Assert.Null(RetryPolicy.Delay(new AppException("UnknownRemoteOutcome","timeout",true),1));Assert.Null(RetryPolicy.Delay(new AppException("ProviderAuth","401"),1));Assert.Equal(TimeSpan.FromSeconds(10),RetryPolicy.Delay(new AppException("RateLimited","429",true,TimeSpan.FromSeconds(10)),1));}
    [Fact]public void SegmentsRestoreOffsetAndPreserveRepeatedSpeech()
    {var result=SegmentMerger.Merge([(new(0,0,2000,0),new[]{new SubtitleCue("a",0,1000,"hello")}), (new(1,2000,4000,1000),new[]{new SubtitleCue("b",0,1000,"hello"),new SubtitleCue("c",1000,2000,"hello")})],4000);Assert.Equal(3,result.Count);Assert.Equal(2000,result[2].StartMs);}
    [Fact]public void OverlapDuplicateRequiresTimeOverlap()
    {var result=SegmentMerger.Merge([(new(0,0,2000,0),new[]{new SubtitleCue("a",0,1500,"hello")}), (new(1,1000,3000,0),new[]{new SubtitleCue("b",500,1600,"hello")})],3000);Assert.Single(result);}
    [Fact]public void ChunkByteBudgetIncludesOverlap(){var chunks=AudioChunkPlanner.Plan(3600000,300000,1000000);Assert.All(chunks,c=>Assert.True((c.EndMs+1000-c.DecodeStartMs)*32+4096<=1000000));}
    [Fact]public async Task GateNeverSendsWhenBudgetBlocked()
    {var ledger=new FakeLedger{Block=true};var gate=new RemoteCallGate(ledger);int calls=0;await Assert.ThrowsAsync<AppException>(()=>gate.ExecuteAsync(RemoteJob(),"test","translation","c",1,_=>{calls++;return Task.FromResult(1);},_=>1,CancellationToken.None));Assert.Equal(0,calls);}
    [Fact]public async Task LostResponseBecomesUnknown()
    {var ledger=new FakeLedger();var gate=new RemoteCallGate(ledger);await Assert.ThrowsAsync<IOException>(()=>gate.ExecuteAsync<int>(RemoteJob(),"test","translation","c",1,_=>throw new IOException(),_=>1,CancellationToken.None));Assert.Equal(new[]{"Sent","Unknown"},ledger.Statuses);}
    private static Job RemoteJob()=>new(Guid.NewGuid(),0,JobState.Running,1,Snapshot(new SubtitleOptions(SubtitleRoute.ExistingTrack,"en","ko","manual:en",Provider.OpenAI,"test",Price:new(1,1,1,"https://example.test/pricing",DateTimeOffset.UtcNow,Provider.OpenAI,"test"),TextConsent:true)),"test");
    private sealed class FakeLedger:IRequestLedger
    {public bool Block;public List<string> Statuses=[];public Task ReserveAsync(RemoteReservation r,decimal limit,CancellationToken ct)=>Block?Task.FromException(new AppException("Budget","blocked")):Task.CompletedTask;public Task SetStatusAsync(Guid id,string s,decimal? e,CancellationToken ct){Statuses.Add(s);return Task.CompletedTask;}public Task<bool> HasUnknownAsync(Guid id,CancellationToken ct)=>Task.FromResult(false);public Task<decimal>TotalAsync(Guid id,CancellationToken ct)=>Task.FromResult(0m);}
}
