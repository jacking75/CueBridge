using System.Runtime.InteropServices;
namespace CueBridge.Infrastructure.Platform;
public sealed class AppPaths
{
    public string Data { get; }
    public string Cache { get; }
    public string Config { get; }
    public AppPaths(string? profile = null)
    {
        if (profile is not null && !Path.IsPathFullyQualified(profile)) throw new ArgumentException("Profile must be absolute.");
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Data = Path.GetFullPath(profile ?? (OperatingSystem.IsMacOS() ? Path.Combine(user, "Library/Application Support/CueBridge") : OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CueBridge") : Path.Combine(Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? Path.Combine(user, ".local/share"), "CueBridge")));
        Cache = profile is not null || OperatingSystem.IsWindows() ? Path.Combine(Data, "cache") : OperatingSystem.IsMacOS() ? Path.Combine(user, "Library/Caches/CueBridge") : Path.Combine(Environment.GetEnvironmentVariable("XDG_CACHE_HOME") ?? Path.Combine(user, ".cache"), "CueBridge");
        Config = profile is not null || !OperatingSystem.IsLinux() ? Path.Combine(Data, "config") : Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(user, ".config"), "CueBridge");
        foreach (string path in new[] { Data, Cache, Config }) Directory.CreateDirectory(path);
    }
    public string Rid => RuntimeInformation.RuntimeIdentifier;
}
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly FileStream stream;
    public SingleInstanceGuard(AppPaths paths) => stream = new FileStream(Path.Combine(paths.Data, ".instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    public void Dispose() => stream.Dispose();
}
