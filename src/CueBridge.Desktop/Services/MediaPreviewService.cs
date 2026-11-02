using LibVLCSharp.Shared;
using CueBridge.Domain.Common;
namespace CueBridge.Desktop.Services;
public sealed class MediaPreviewService : IDisposable
{
    private LibVLC? vlc;
    public MediaPlayer? Player { get; private set; }
    public string? LoadedPath { get; private set; }
    public void Load(string path)
    {
        if(!File.Exists(path) || !Path.IsPathFullyQualified(path)) throw Errors.Selection("미리보기는 로컬 미디어 파일만 지원한다.");
        Unload();
        try
        {
            if(vlc is null) { Core.Initialize(); vlc=new LibVLC("--no-video-title-show","--no-metadata-network-access"); }
            Player=new MediaPlayer(vlc); using var media=new Media(vlc,path,FromType.FromPath); Player.Media=media; LoadedPath=path;
        }
        catch { throw new AppException("PreviewUnsupported","내장 재생 엔진을 사용할 수 없다. VLC 설치 또는 외부 플레이어 열기를 사용할 수 있다."); }
    }
    public void Seek(long ms) { if(Player is not null) Player.Time=ms; }
    public void Play() => Player?.Play();
    public void Pause() => Player?.Pause();
    public long Position => Player?.Time ?? 0;
    public void Unload() { Player?.Stop(); Player?.Dispose(); Player=null; LoadedPath=null; }
    public void Dispose() { Unload(); vlc?.Dispose(); vlc=null; }
}
