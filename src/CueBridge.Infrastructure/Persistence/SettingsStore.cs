using System.Text.Json;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Platform;
using CueBridge.Domain.Jobs;
namespace CueBridge.Infrastructure.Persistence;
public sealed record AppSettings(string OutputDirectory, Provider Provider = Provider.Local, string? TranslationModel = LocalAiDefaults.Model,
    string LocalEngine = "", string LocalModel = "", string LocalModelHash = "", decimal BudgetUsd = 1,
    PriceSnapshot? Price = null, Dictionary<string,string>? ToolPaths = null, bool DarkTheme = false, bool AutoUpdateYtDlp = true);
public sealed class SettingsStore(AppPaths paths)
{
    public AppSettings Read()
    {
        string file=Path.Combine(paths.Config,"settings.json");
        if(File.Exists(file))
        {
            var settings=JsonSerializer.Deserialize<AppSettings>(File.ReadAllBytes(file)) ?? Default();
            if(settings.Provider==Provider.None)
                return settings with{Provider=Provider.Local,TranslationModel=LocalAiDefaults.Model};
            if(settings.Provider==Provider.Local && (settings.TranslationModel is null or LocalAiDefaults.PreviousModel))
                return settings with{TranslationModel=LocalAiDefaults.Model};
            return settings;
        }
        return Default();
    }
    public static AppSettings Default() => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"CueBridge"));
    public Task WriteAsync(AppSettings settings, CancellationToken ct) => ArtifactStore.AtomicWriteAsync(Path.Combine(paths.Config,"settings.json"),JsonSerializer.SerializeToUtf8Bytes(settings),ct);
}
