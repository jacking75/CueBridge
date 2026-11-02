using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using CueBridge.Desktop.Views;
using CueBridge.Domain.Common;
namespace CueBridge.Desktop;
public sealed partial class App : Avalonia.Application
{
    private CompositionRoot? root;
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                string? profile=null; var args=desktop.Args ?? [];
                int index=Array.IndexOf(args,"--data-dir"); if(index>=0 && index+1<args.Length) profile=args[index+1];
                root=new CompositionRoot(profile); var window=new MainWindow(); root.Shell.Dialogs.Owner=window; window.DataContext=root.Shell; desktop.MainWindow=window;
                bool closing=false;
                window.Closing+=async (_,e)=>
                {
                    if(closing) return; e.Cancel=true;
                    if(root.Coordinator.IsRunning && !await root.Shell.Dialogs.ConfirmAsync("종료", "실행 중인 작업을 취소하고 종료한다. 완료된 청크·파일은 보존한다. 계속 실행하려면 돌아가기를 선택한다.")) return;
                    await root.DisposeAsync(); closing=true; window.Close();
                };
                window.Opened+=async (_,_)=>await root.Shell.InitializeAsync();
            }
            catch(Exception ex)
            {
                desktop.MainWindow=new Window { Title="CueBridge 시작 불가",Width=660,Height=230,Content=new TextBlock { Text="데이터 폴더·중복 실행·마이그레이션을 확인해야 한다.\n" + Errors.Safe(ex),TextWrapping=Avalonia.Media.TextWrapping.Wrap,Margin=new Thickness(24) } };
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
