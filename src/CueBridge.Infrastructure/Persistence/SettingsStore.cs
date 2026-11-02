using System.Text.Json;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Platform;
using CueBridge.Domain.Jobs;
namespace CueBridge.Infrastructure.Persistence;
public sealed record AppSettings(string OutputDirectory, Provider Provider = Provider.None, string? TranslationModel = null,
    string LocalEngine = "", string LocalModel = "", string LocalModelHash = "", decimal BudgetUsd = 1,
    PriceSnapshot? Price = null, Dictionary<string,string>? ToolPaths = null, bool DarkTheme = false);
public sealed class SettingsStore(AppPaths paths)
{
    public AppSettings Read()
    {
        string file=Path.Combine(paths.Config,"settings.json");
        if(File.Exists(file)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllBytes(file)) ?? Default();
        return Default();
    }
    public static AppSettings Default() => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"CueBridge"));
    public Task WriteAsync(AppSettings settings, CancellationToken ct) => ArtifactStore.AtomicWriteAsync(Path.Combine(paths.Config,"settings.json"),JsonSerializer.SerializeToUtf8Bytes(settings),ct);
}
