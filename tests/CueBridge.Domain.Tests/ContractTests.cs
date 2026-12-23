using System.Text;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
namespace CueBridge.Domain.Tests;
public class ContractTests
{
    [Theory][InlineData("",null)][InlineData("90",90)][InlineData(" 1:30 ",90)][InlineData("75:00",4500)][InlineData("1:02:03",3723)]
    public void SectionTimeParses(string text,int? seconds)=>Assert.Equal(seconds,VideoOptions.ParseTime(text));
    [Theory][InlineData("1:75")][InlineData("-5")][InlineData("1.5")][InlineData("1::2")][InlineData("1:2:3:4")][InlineData("99999999:00:00")]
    public void SectionTimeRejectsOtherFormats(string text)=>Assert.Throws<AppException>(()=>VideoOptions.ParseTime(text));
    [Fact] public void JobsWithoutSectionKeepTheirStoredForm()
    {
        // 직렬화 결과가 바뀌면 기존 작업의 Hash가 달라져 체크포인트 재사용과 CLI 멱등성이 깨진다.
        string json=System.Text.Json.JsonSerializer.Serialize(new VideoOptions());
        Assert.DoesNotContain("Seconds",json);Assert.DoesNotContain("Section",json);
    }
    [Fact] public void SectionSelectsOnlyHlsStreamsAndOtherJobsKeepDash()
    {
        var meta=new MediaMetadata(VideoUrl.Parse("https://youtu.be/abcdefghijk"),"test",600000,[],
        [new("140","m4a","none","mp4a.40.2",0,100),new("233","mp4","none","mp4a",0,null,true),new("234","mp4","none","mp4a",0,null,true),new("136","mp4","avc1","none",720,100),new("311","mp4","avc1",null,720,null,true)]);
        var section=MediaSelectionResolver.Video(meta,new VideoOptions(720,StartSeconds:60));
        Assert.Equal(("311","234"),(section.Video.Id,section.Audio!.Id));
        var whole=MediaSelectionResolver.Video(meta,new VideoOptions(720));
        Assert.Equal(("136","140"),(whole.Video.Id,whole.Audio!.Id));
        Assert.Throws<AppException>(()=>MediaSelectionResolver.Video(meta,new VideoOptions(StartSeconds:600)));
        Assert.Equal(540000,new VideoOptions(StartSeconds:60,EndSeconds:9999).ExpectedLengthMs(meta.DurationMs));
    }
    [Fact] public void AutomationCannotUseContainerAsOutputPath()
    {
        var source=VideoUrl.Parse("https://youtu.be/abcdefghijk");
        Assert.Throws<AppException>(()=>new JobOptionsSnapshot(source,new(Path.GetTempPath()),new VideoOptions(Container:"../../outside")).Validate());
        Assert.Throws<AppException>(()=>new JobOptionsSnapshot(source,new(Path.GetTempPath()),new AudioOptions(Format:"../../outside",AllowTranscode:true)).Validate());
    }
    [Theory]
    [InlineData("https://x.com/user/status/1234567890123456789?s=20")]
    [InlineData("https://twitter.com/user/status/1234567890123456789/photo/2")]
    [InlineData("https://mobile.twitter.com/user/status/1234567890123456789/video/1")]
    [InlineData("https://x.com/i/web/status/1234567890123456789")]
    public void XLinksCanonicalizeToPost(string url)
    {
        var source=VideoUrl.Parse(url);
        Assert.Equal("x-1234567890123456789",source.VideoId);
        Assert.Equal("https://x.com/i/web/status/1234567890123456789",source.CanonicalUrl);
    }
    [Theory]
    [InlineData("https://x.com/user")]
    [InlineData("https://x.com/search?q=test")]
    [InlineData("https://x.com.evil.test/user/status/123")]
    [InlineData("https://x.com/user/status/abc")]
    [InlineData("https://x.com/user/status/123/anything")]
    public void XNonPostLinksRejected(string url)=>Assert.Throws<AppException>(()=>VideoUrl.Parse(url));
    [Fact] public void XSnapshotRoundtripsAndRejectsWrongPurpose()
    {
        var snapshot=new JobOptionsSnapshot(VideoUrl.Parse("https://x.com/user/status/123"),new(Path.GetTempPath()),new XMediaOptions());
        snapshot.Validate();
        var copy=System.Text.Json.JsonSerializer.Deserialize<JobOptionsSnapshot>(System.Text.Json.JsonSerializer.Serialize(snapshot));
        Assert.Equal(snapshot,copy); Assert.Equal(JobKind.XMedia,copy!.Kind);
        Assert.Throws<AppException>(()=>(snapshot with{Options=new VideoOptions()}).Validate());
        Assert.Throws<AppException>(()=>(snapshot with{Options=new XMediaOptions(false,false)}).Validate());
    }
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abcdefghijk&list=whatever")]
    [InlineData("http://youtu.be/abcdefghijk?t=15")]
    [InlineData("https://m.youtube.com/watch?v=abcdefghijk")]
    public void CanonicalUrlDropsTracking(string url)=>Assert.Equal("https://www.youtube.com/watch?v=abcdefghijk",VideoUrl.Parse(url).CanonicalUrl);
    [Theory]
    [InlineData("https://youtube.com.evil.test/watch?v=abcdefghijk")]
    [InlineData("https://user@youtube.com/watch?v=abcdefghijk")]
    [InlineData("https://youtube.com:444/watch?v=abcdefghijk")]
    [InlineData("file:///C:/temp/a.mp4")]
    [InlineData("--exec calc.exe")]
    [InlineData("https://youtube.com/playlist?list=abc")]
    [InlineData("https://youtu.be/../../test")]
    public void UnsafeUrlsRejected(string url)=>Assert.Throws<AppException>(()=>VideoUrl.Parse(url));
    [Fact] public void TerminalCannotRunAgain()=>Assert.Throws<InvalidOperationException>(()=>JobStateMachine.Require(JobState.Completed,JobState.Running));
    [Fact] public void PauseIsNotCancel(){JobStateMachine.Require(JobState.Running,JobState.PauseRequested);JobStateMachine.Require(JobState.PauseRequested,JobState.Paused);Assert.Throws<InvalidOperationException>(()=>JobStateMachine.Require(JobState.Running,JobState.Cancelled));}
    [Fact] public void AnthropicApiSttRejected()
    { var s=new JobOptionsSnapshot(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.GetTempPath()),new SubtitleOptions(SubtitleRoute.NewTranscription,"en","en",Provider:Provider.Anthropic,Stt:new(SttMode.Api,"whisper-1",ApiTimestampVerified:true)));Assert.Throws<AppException>(s.Validate); }
    [Fact] public void SameLanguageNeedsNoProvider()
    {new JobOptionsSnapshot(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.GetTempPath()),new SubtitleOptions(SubtitleRoute.ExistingTrack,"en","en","manual:en")).Validate();}
    [Fact] public void LocalTranslationNeedsNoRemoteConsentPriceOrBudget()
    {
        var options=new SubtitleOptions(SubtitleRoute.ExistingTrack,"en","ko","manual:en",Provider.Local,LocalAiDefaults.Model,BudgetUsd:0);
        new JobOptionsSnapshot(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.GetTempPath()),options).Validate();
        Assert.True(options.NeedsTranslation);Assert.False(options.NeedsRemote);
        Assert.Throws<AppException>(()=>new JobOptionsSnapshot(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.GetTempPath()),options with{Provider=Provider.OpenAI}).Validate());
    }
    [Fact] public void LocalLlmCannotBeUsedAsRemoteSpeechProvider()
    {
        var options=new SubtitleOptions(SubtitleRoute.NewTranscription,"en","ko",Provider:Provider.Local,TranslationModel:LocalAiDefaults.Model,Stt:new(SttMode.Api,"whisper-1",ApiTimestampVerified:true));
        Assert.Throws<AppException>(()=>new JobOptionsSnapshot(VideoUrl.Parse("https://youtu.be/abcdefghijk"),new(Path.GetTempPath()),options).Validate());
    }
    [Fact] public void SnapshotCopyDoesNotMutateExisting()
    {var old=new VideoOptions(720);var changed=old with{Height=1080};Assert.Equal(720,old.Height);Assert.Equal(1080,changed.Height);}
    public const string Srt="1\n00:00:01,000 --> 00:00:03,000\nHello world.\nSecond line.\n\n2\n00:00:04,000 --> 00:00:06,000\nWelcome.\n";
    [Theory][InlineData(false)][InlineData(true)] public void UnicodeRoundTrip(bool vtt)
    {var d=SrtParser.Parse(Srt,"ko");d=d with{Cues=d.Cues.Select(c=>c with{SourceText="한글 👨‍👩‍👧‍👦 café"}).ToArray()};var parsed=SubtitleParser.Parse(SubtitleWriter.Write(d,vtt));Assert.Equal(d.Cues.Select(c=>c.SourceText),parsed.Cues.Select(c=>c.SourceText));Assert.Equal(d.Cues.Select(c=>c.StartMs),parsed.Cues.Select(c=>c.StartMs));}
    [Fact] public void StrictUtf8RejectsCorruption()=>Assert.Throws<DecoderFallbackException>(()=>SubtitleParser.StrictUtf8.GetString([0xc3,0x28]));
    [Theory][InlineData("1\n00:99:00,000 --> 00:00:02,000\nx")][InlineData("WEBVTT\n\ninvalid")][InlineData("1\n00:00:00 --> 00:00:02\nx")]
    public void SyntaxErrorsHaveStableCode(string text)=>Assert.Equal("SUB-SYN-001",Assert.Throws<AppException>(()=>SubtitleParser.Parse(text)).Code);
    [Fact] public void IndependentTimeContentAndReadabilityIssues()
    {var d=new SubtitleDocument(Guid.NewGuid(),"ko",[new("x",-1,0,""),new("x",1,1,"한글"),new("z",0,500,"너무 빨리 나타나는 자막 텍스트")]);var r=SubtitleValidator.Validate(d,100);Assert.True(r.HasErrors);Assert.Contains(r.Issues,i=>i.Rule=="SUB-ID-001");Assert.Contains(r.Issues,i=>i.Rule=="SUB-TIME-001");Assert.Contains(r.Issues,i=>i.Rule=="SUB-TIME-002");Assert.Contains(r.Issues,i=>i.Rule=="SUB-READ-003");}
    [Fact] public void GraphemesCountCombinedEmojiAsOne()=>Assert.Equal(2,SubtitleValidator.Graphemes("👨‍👩‍👧‍👦é"));
    [Fact] public void OffsetRejectsNegativeInsteadOfClamp()=>Assert.Throws<AppException>(()=>SrtParser.Parse(Srt).Offset(-2000,null));
    [Fact] public void OffsetKeepsOriginalTimes(){var d=SrtParser.Parse(Srt).Offset(500,null);Assert.Equal(1000,d.Cues[0].OriginalStartMs);Assert.Equal(1500,d.Cues[0].StartMs);}
    [Fact] public void EditRejectsStaleRevision()=>Assert.Throws<AppException>(()=>SrtParser.Parse(Srt).Edit("c000001","edit",null,999));
    [Fact] public void RollingNormalizationPreservesSeparateRepeatedSpeech()
    {var d=new SubtitleDocument(Guid.NewGuid(),"en",[new("a",0,2000,"hello"),new("b",1000,3000,"hello world"),new("c",4000,5000,"hello world")]);var normalized=SubtitleNormalizer.Normalize(d);Assert.Equal("world",normalized.Document.Cues[1].SourceText);Assert.Equal("hello world",normalized.Document.Cues[2].SourceText);Assert.Single(normalized.Changes);}
    [Fact] public void MissingQualityIsNotUpscaled()
    {var m=new MediaMetadata(VideoUrl.Parse("https://youtu.be/abcdefghijk"),"test",1000,[],[new("a","mp4","avc1","aac",720,100)]);Assert.Throws<AppException>(()=>MediaSelectionResolver.Video(m,new(1080)));Assert.Equal(720,MediaSelectionResolver.Video(m,new(1080,MissingQuality:MissingQualityPolicy.BestBelow)).Video.Height);}
    [Fact] public void AudioNeverSelectsVideo(){var m=new MediaMetadata(VideoUrl.Parse("https://youtu.be/abcdefghijk"),"test",1000,[],[new("a","mp4","avc1","aac",720,100)]);Assert.Throws<AppException>(()=>MediaSelectionResolver.Audio(m));}
    [Fact] public void TenThousandCueRoundtrip()
    {var d=new SubtitleDocument(Guid.NewGuid(),"en",Enumerable.Range(0,10000).Select(i=>new SubtitleCue($"c{i:000000}",i*2000L,i*2000L+1000,"hello")).ToArray());Assert.Equal(10000,SrtParser.Parse(SubtitleWriter.Write(d,false)).Cues.Count);}
}
