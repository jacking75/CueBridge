using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
namespace CueBridge.Desktop.Services;
public sealed class DialogService
{
    public Window? Owner { get; set; }
    public async Task<bool> ConfirmAsync(string title, string message)
    {
        if(Owner is null) return false;
        var dialog=new Window { Title=title,Width=620,MaxHeight=650,CanResize=false,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner };
        var yes=new Button { Content="확인·계속",MinWidth=100 };
        var no=new Button { Content="돌아가기",MinWidth=100 };
        yes.Click+=(_,_)=>dialog.Close(true); no.Click+=(_,_)=>dialog.Close(false);
        dialog.Content=new StackPanel { Margin=new Thickness(24),Spacing=18,Children={new TextBlock { Text=message,TextWrapping=Avalonia.Media.TextWrapping.Wrap },new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Spacing=10,Children={no,yes} } } };
        return await dialog.ShowDialog<bool>(Owner);
    }
    public async Task<string?> FolderAsync()
    {
        if(Owner is null) return null; var folders=await Owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title="출력 폴더 선택",AllowMultiple=false }); return folders.FirstOrDefault()?.TryGetLocalPath();
    }
    public async Task<string?> FileAsync(string title, params string[] patterns)
    {
        if(Owner is null) return null;
        var files=await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title=title,AllowMultiple=false,FileTypeFilter=[new FilePickerFileType(title) { Patterns=patterns }] }); return files.FirstOrDefault()?.TryGetLocalPath();
    }
    public static void Open(string path)
    {
        if(!File.Exists(path) && !Directory.Exists(path)) throw new IOException("Missing");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute=true });
    }
}
