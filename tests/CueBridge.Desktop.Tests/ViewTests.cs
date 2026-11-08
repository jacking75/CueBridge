using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using CueBridge.Desktop.Views;
using CueBridge.Desktop.ViewModels;
using CueBridge.Application.Analysis;
using CueBridge.Domain.Media;
[assembly:AvaloniaTestApplication(typeof(CueBridge.Desktop.Tests.TestAppBuilder))]
namespace CueBridge.Desktop.Tests;
public static class TestAppBuilder
{public static AppBuilder BuildAvaloniaApp()=>AppBuilder.Configure<CueBridge.Desktop.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions{UseHeadlessDrawing=false});}
public sealed class ViewTests
{
    [AvaloniaFact]public async Task XRowsPrepareSelectedMediaAndClonePreservesOptions()
    {
        string profile=Path.Combine(Path.GetTempPath(),"CueBridge-x-view",Guid.NewGuid().ToString("N"));
        await using var root=new CueBridge.Desktop.CompositionRoot(profile);
        var source=CueBridge.Domain.Media.VideoUrl.Parse("https://twitter.com/user/status/123");
        var meta=new MediaMetadata(source,"photos",0,[],[],[new(1,"photo","https://pbs.twimg.com/media/test.jpg","jpg")]);
        var row=new LinkRowViewModel(new(1,"Ready",source,meta,null));
        Assert.Contains("X",row.Route);Assert.Contains("이미지 1개",row.Details);
        var options=Assert.IsType<CueBridge.Domain.Jobs.XMediaOptions>(await root.Shell.Video.PreparedOptionsAsync(row));
        Assert.True(options.Images);Assert.True(options.Videos);
        root.Shell.Video.XImages=false;
        await Assert.ThrowsAsync<CueBridge.Domain.Common.AppException>(()=>root.Shell.Video.PreparedOptionsAsync(row));
        var job=new CueBridge.Domain.Jobs.Job(Guid.NewGuid(),0,CueBridge.Domain.Jobs.JobState.Queued,1,new(source,new(profile),new CueBridge.Domain.Jobs.XMediaOptions(true,false)),"X photos");
        root.Shell.SelectedJob=job;root.Shell.CloneCommand.Execute(null);
        Assert.Equal("영상",root.Shell.Page);Assert.True(root.Shell.Video.XImages);Assert.False(root.Shell.Video.XVideos);
        Assert.Equal(source.CanonicalUrl,root.Shell.Video.LinksText);
    }
    [AvaloniaFact]public async Task CompositionAndAllPagesRenderAtThreeScales()
    {
        string profile=Path.Combine(Path.GetTempPath(),"CueBridge-render-tests",Guid.NewGuid().ToString("N"));
        await using var root=new CueBridge.Desktop.CompositionRoot(profile);
        var window=new MainWindow{DataContext=root.Shell,Width=1280,Height=820};root.Shell.Dialogs.Owner=window;window.Show();
        var repo=new DirectoryInfo(AppContext.BaseDirectory);
        while(repo is not null && !File.Exists(Path.Combine(repo.FullName,"CueBridge.slnx"))) repo=repo.Parent;
        string folder=Path.Combine((repo ?? throw new DirectoryNotFoundException("CueBridge repository root not found")).FullName,"artifacts","ui-render");Directory.CreateDirectory(folder);
        foreach(string page in new[]{"홈","자막","영상","오디오","큐","이력","설정","검토"})
        {
            root.Shell.Page=page;window.UpdateLayout();
            foreach(double scale in new[]{1d,1.5,2d})
            {
                using var bitmap=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)(1280*scale),(int)(820*scale)),new Vector(96*scale,96*scale));bitmap.Render(window);bitmap.Save(Path.Combine(folder,$"{page}-{scale:0.0}.png"));
            }
        }
        window.Close();Assert.True(File.Exists(Path.Combine(folder,"홈-1.0.png")));
    }
    [AvaloniaFact]public void FormsCompileAndRenderAtMinimumSize()
    {
        foreach(var control in new Avalonia.Controls.Control[]{new HomeView(),new SubtitlesView(),new VideoDownloadView(),new AudioSaveView(),new QueueView(),new HistoryView(),new SettingsView(),new SubtitleReviewView()})
        {var window=new Avalonia.Controls.Window{Width=1024,Height=700,Content=control};window.Show();window.UpdateLayout();Assert.True(control.Bounds.Width>0);window.Close();}
    }
    [AvaloniaFact]public async Task NavigationAndFormsFitMinimumWindowInBothThemes()
    {
        string profile=Path.Combine(Path.GetTempPath(),"CueBridge-layout-tests",Guid.NewGuid().ToString("N"));
        await using var root=new CueBridge.Desktop.CompositionRoot(profile);
        var window=new MainWindow{DataContext=root.Shell,Width=1024,Height=700};
        window.Show();
        Assert.NotNull(window.Icon);
        string folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../artifacts/ui-render/minimum"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach(var theme in new[]{Avalonia.Styling.ThemeVariant.Light,Avalonia.Styling.ThemeVariant.Dark})
            {
                window.RequestedThemeVariant=theme;
                foreach(string page in new[]{"홈","자막","영상","오디오","큐","이력","설정","검토"})
                {
                    root.Shell.NavigateCommand.Execute(page);window.UpdateLayout();
                    var buttons=Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.Button>().ToArray();
                    Assert.Single(buttons,b=>b.Classes.Contains("nav")&&b.Classes.Contains("active"));
                    foreach(var button in buttons.Where(b=>b.IsEffectivelyVisible&&!Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(b).OfType<Avalonia.Controls.ScrollViewer>().Any()))
                    {
                        var position=button.TranslatePoint(default,window);
                        Assert.NotNull(position);
                        Assert.True(position.Value.X>=0&&position.Value.X+button.Bounds.Width<=window.Bounds.Width+1,$"{page}: button exceeds window width");
                        Assert.True(position.Value.Y>=0&&position.Value.Y+button.Bounds.Height<=window.Bounds.Height+1,$"{page}: button exceeds window height");
                    }
                    using var bitmap=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1024,700),new Vector(96,96));
                    bitmap.Render(window);bitmap.Save(Path.Combine(folder,$"{page}-{theme}.png"));
                    foreach(var tabs in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.TabControl>().Where(t=>t.IsEffectivelyVisible).ToArray())
                    {
                        for(int i=0;i<tabs.ItemCount;i++)
                        {
                            tabs.SelectedIndex=i;window.UpdateLayout();
                            using var tabBitmap=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1024,700),new Vector(96,96));
                            tabBitmap.Render(window);tabBitmap.Save(Path.Combine(folder,$"{page}-{theme}-tab{i}.png"));
                        }
                        tabs.SelectedIndex=0;
                    }
                }
            }
            window.RequestedThemeVariant=Avalonia.Styling.ThemeVariant.Light;
            var source=VideoUrl.Parse("https://www.youtube.com/watch?v=abcdefghijk");
            var metadata=new MediaMetadata(source,"시스템 설계 강의 — 비동기 처리와 작업 큐",120000,[new("manual:ko","ko",true)],[]);
            root.Shell.Video.Rows.Add(new LinkRowViewModel(new(1,"Ready",source,metadata,null)));
            var job=new CueBridge.Domain.Jobs.Job(Guid.NewGuid(),1,CueBridge.Domain.Jobs.JobState.Completed,1,new(source,new(profile),new CueBridge.Domain.Jobs.AudioOptions()),metadata.Title);
            root.Shell.Jobs.Add(job);root.Shell.SelectedJob=job;
            foreach(string page in new[]{"홈","영상","큐"})
            {
                root.Shell.Page=page;window.UpdateLayout();
                using var bitmap=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1024,700),new Vector(96,96));
                bitmap.Render(window);bitmap.Save(Path.Combine(folder,$"{page}-populated.png"));
            }
        }
        finally{window.Close();}
    }
    [AvaloniaFact]public void FailedAnalysisCannotBeIncludedByDefault(){var row=new LinkRowViewModel(new AnalysisRow(1,"Failed",null,null,"ToolMissing"));Assert.False(row.Include);Assert.Contains("실패",row.Route);}
    [AvaloniaFact]public void TrackRecommendationPrefersProvidedManualOrder(){var meta=new MediaMetadata(new("abcdefghijk","https://www.youtube.com/watch?v=abcdefghijk"),"test",1000,[new("manual:en","en",true),new("auto:en","en",false)],[]);var row=new LinkRowViewModel(new(1,"Ready",meta.Source,meta,null));Assert.True(row.SelectedTrack?.Manual);}
}
