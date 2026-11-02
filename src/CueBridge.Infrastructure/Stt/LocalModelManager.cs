using CueBridge.Infrastructure.Tools;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Platform;
using CueBridge.Domain.Common;
namespace CueBridge.Infrastructure.Stt;
public sealed class LocalModelManager(AppPaths paths,ToolInstaller installer)
{
    private readonly HashSet<string> inUse=new(OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal);
    public Task<string> InstallAsync(DownloadManifest manifest,CancellationToken ct)=>installer.DownloadVerifiedAsync(manifest,Path.Combine(paths.Data,"models",SafePath.FileName(manifest.Id),manifest.Sha256),"model.bin",ct);
    public IDisposable Lease(string model)
    {
        string full=Path.GetFullPath(model);lock(inUse){if(!File.Exists(full))throw Errors.Selection("모델이 없다.");inUse.Add(full);}return new ModelLease(()=>{lock(inUse)inUse.Remove(full);});
    }
    public void Remove(string model)
    {
        string root=Path.Combine(paths.Data,"models");string full=SafePath.Under(root,Path.GetRelativePath(root,Path.GetFullPath(model)));
        lock(inUse){if(inUse.Contains(full))throw Errors.Selection("전사 중인 모델은 삭제할 수 없다.");File.Delete(full);}
    }
    private sealed class ModelLease(Action release):IDisposable{public void Dispose()=>release();}
}
