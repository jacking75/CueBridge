using CueBridge.Domain.Common;
using CueBridge.Application.Abstractions;
namespace CueBridge.Infrastructure.Files;
public sealed class CleanupService(IArtifactStore artifacts)
{
    private readonly HashSet<Guid> leases = [];
    public IDisposable Lease(Guid id) { lock (leases) leases.Add(id); return new Release(() => { lock (leases) leases.Remove(id); }); }
    private sealed class Release(Action action) : IDisposable { public void Dispose() => action(); }
    public void DeleteOwnedMedia(Guid id, bool reviewClosed, bool inactive)
    {
        lock (leases)
        {
            if (leases.Contains(id) || !reviewClosed || !inactive) throw Errors.Selection("검토 종료·플레이어 해제·작업 정지 후 정리해야 한다.");
            string root = artifacts.Workspace(id);
            foreach (string folder in new[] { "media", "audio" })
            { string path = SafePath.Under(root,folder); if (Directory.Exists(path)) Directory.Delete(path,true); }
        }
    }
}
