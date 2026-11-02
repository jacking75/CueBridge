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
    [AvaloniaFact]public async Task CompositionAndAllPagesRenderAtThreeScales()
    {
        string profile=Path.Combine(Path.GetTempPath(),"CueBridge-render-tests",Guid.NewGuid().ToString("N"));
        await using var root=new CueBridge.Desktop.CompositionRoot(profile);
        var window=new MainWindow{DataContext=root.Shell};root.Shell.Dialogs.Owner=window;window.Show();
        string folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/ui-render"));Directory.CreateDirectory(folder);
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
    [AvaloniaFact]public void FailedAnalysisCannotBeIncludedByDefault(){var row=new LinkRowViewModel(new AnalysisRow(1,"Failed",null,null,"ToolMissing"));Assert.False(row.Include);Assert.Contains("실패",row.Route);}
    [AvaloniaFact]public void TrackRecommendationPrefersProvidedManualOrder(){var meta=new MediaMetadata(new("abcdefghijk","https://www.youtube.com/watch?v=abcdefghijk"),"test",1000,[new("manual:en","en",true),new("auto:en","en",false)],[]);var row=new LinkRowViewModel(new(1,"Ready",meta.Source,meta,null));Assert.True(row.SelectedTrack?.Manual);}
}
