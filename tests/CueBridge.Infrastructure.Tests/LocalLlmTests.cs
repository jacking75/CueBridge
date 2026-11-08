using System.Net;
using System.Text;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Application.Translation;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Media;
using CueBridge.Domain.Subtitles;
using CueBridge.Infrastructure.Ai;
using CueBridge.Infrastructure.Files;
using CueBridge.Infrastructure.Persistence;
using CueBridge.Infrastructure.Platform;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Tools;

namespace CueBridge.Infrastructure.Tests;

public sealed class LocalLlmTests
{
    private const string Installed = """{"models":[{"name":"qwen3:1.7b"}]}""";
    private const string Translation = """{"done":true,"done_reason":"stop","message":{"content":"{\"items\":[{\"id\":\"a\",\"text\":\"안녕하세요\"}]}"},"prompt_eval_count":30,"eval_count":15}""";
    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task LocalDefaultsMigrateUnsetSettingsAndPreserveExplicitRemoteChoice()
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "CueBridge-settings-local", Guid.NewGuid().ToString("N")));
        var store = new SettingsStore(paths);
        Assert.Equal(Provider.Local, store.Read().Provider);
        Assert.Equal(LocalAiDefaults.Model, store.Read().TranslationModel);
        await store.WriteAsync(SettingsStore.Default() with { Provider = Provider.None, TranslationModel = null }, default);
        Assert.Equal(Provider.Local, store.Read().Provider);
        Assert.Equal(LocalAiDefaults.Model, store.Read().TranslationModel);
        await store.WriteAsync(SettingsStore.Default() with { Provider = Provider.Anthropic, TranslationModel = "chosen-model" }, default);
        Assert.Equal(Provider.Anthropic, store.Read().Provider);
        Assert.Equal("chosen-model", store.Read().TranslationModel);
    }

    [Fact]
    public async Task DownloadStreamsProgressAndVerifiesInstalledModel()
    {
        var events = new List<LocalModelDownloadProgress>();
        var handler = new Handler(async (request, _) =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/tags") return Json(Installed);
            Assert.Equal("/api/pull", request.RequestUri.AbsolutePath);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(LocalAiDefaults.Model, body.RootElement.GetProperty("model").GetString());
            Assert.True(body.RootElement.GetProperty("stream").GetBoolean());
            return Json("{\"status\":\"pulling layer\",\"completed\":50,\"total\":100}\n{\"status\":\"success\"}\n");
        });
        using var http = new HttpClient(handler);
        await new OllamaClient(http).PullAsync(LocalAiDefaults.Model, new ProgressSink(events.Add), default);
        Assert.Equal(2, handler.Calls);
        Assert.Contains(events, p => p.Completed == 50 && p.Total == 100);
        Assert.Equal("success", events[^1].Status);
    }

    [Theory]
    [InlineData("qwen3:4b")]
    [InlineData(null)]
    public async Task PreviousLocalDefaultBecomesOnePointSevenB(string? previousModel)
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "CueBridge-model-migration", Guid.NewGuid().ToString("N")));
        var store = new SettingsStore(paths);
        await store.WriteAsync(SettingsStore.Default() with { TranslationModel = previousModel }, default);
        Assert.Equal("qwen3:1.7b", store.Read().TranslationModel);
    }

    [Fact]
    public async Task FourBInstallationDoesNotCountAsInstalledDefault()
    {
        using var http = new HttpClient(new Handler((_, _) => Task.FromResult(Json("""{"models":[{"name":"qwen3:4b"}]}"""))));
        var models = await new OllamaClient(http).ModelsAsync(default);
        Assert.DoesNotContain(models, m => m.Id == LocalAiDefaults.Model);
        Assert.Equal("qwen3:4b", Assert.Single(models).Id);
    }

    [Theory]
    [InlineData("{\"status\":\"pulling layer\"}\n", false)]
    [InlineData("{\"error\":\"disk full\"}\n", true)]
    [InlineData("{\"status\":\"success\"}\n", false)]
    public async Task FailedOrUnverifiedDownloadsCannotBecomeInstalled(string stream, bool installed)
    {
        using var http = new HttpClient(new Handler((r, _) => Task.FromResult(Json(r.RequestUri!.AbsolutePath == "/api/tags" ? installed ? Installed : "{\"models\":[]}" : stream))));
        var ex = await Assert.ThrowsAsync<AppException>(() => new OllamaClient(http).PullAsync(LocalAiDefaults.Model, null, default));
        Assert.Equal("LocalModelDownload", ex.Code);
    }

    [Fact]
    public async Task UnavailableRuntimeDoesNotReadKeysOrCallRemoteHosts()
    {
        var handler = new Handler((_, _) => throw new HttpRequestException("offline"));
        using var http = new HttpClient(handler);
        var ai = new AiGateway(http, new ForbiddenSecrets());
        var ex = await Assert.ThrowsAsync<AppException>(() => ai.ModelsAsync(Provider.Local, default));
        Assert.Equal("LocalLlmUnavailable", ex.Code);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task DownloadCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        using var http = new HttpClient(new Handler((_, ct) => { cancellation.Cancel(); ct.ThrowIfCancellationRequested(); throw new InvalidOperationException(); }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new OllamaClient(http).PullAsync(LocalAiDefaults.Model, null, cancellation.Token));
    }

    [Theory]
    [InlineData("qwen3:1.7b")]
    [InlineData("qwen3:4b")]
    public async Task LocalTranslationValidatesIdsPreservesTimesAndCreatesNoPaidReservations(string model)
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "CueBridge-local-translation", Guid.NewGuid().ToString("N")));
        var factory = new SqliteConnectionFactory(paths); factory.Initialize();
        var ledger = new SqliteRequestLedger(factory);
        var files = new ArtifactStore(paths);
        var handler = new Handler(async (request, _) =>
        {
            Assert.Equal("/api/chat", request.RequestUri!.AbsolutePath);
            Assert.Null(request.Headers.Authorization);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(model, body.RootElement.GetProperty("model").GetString());
            Assert.False(body.RootElement.GetProperty("stream").GetBoolean());
            Assert.False(body.RootElement.GetProperty("think").GetBoolean());
            Assert.Equal("object", body.RootElement.GetProperty("format").GetProperty("type").GetString());
            return Json(Translation);
        });
        using var http = new HttpClient(handler);
        var ai = new AiGateway(http, new ForbiddenSecrets());
        var options = new SubtitleOptions(SubtitleRoute.ExistingTrack, "en", "ko", "manual:en", Provider.Local, model);
        var job = new Job(Guid.NewGuid(), 1, JobState.Queued, 1, new(VideoUrl.Parse("https://youtu.be/abcdefghijk"), new(paths.Data), options), "Local test");
        await new SqliteJobRepository(factory).AddAsync(job);
        var document = new SubtitleDocument(Guid.NewGuid(), "en", [new("a", 1000, 2000, "Hello")]);
        var service = new TranslationService(ai, files, new RemoteCallGate(ledger));
        var translated = await service.TranslateAsync(job, document, _ => Task.CompletedTask, default);
        Assert.Equal("안녕하세요", translated.Cues[0].TranslatedText);
        Assert.Equal(1000, translated.Cues[0].StartMs);
        Assert.Equal(2000, translated.Cues[0].EndMs);
        Assert.Equal(0, await ledger.TotalAsync(job.Id, default));
        Assert.False(await ledger.HasUnknownAsync(job.Id, default));
        using var db = factory.Open(); using var command = db.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM api_requests";
        Assert.Equal(0L, await command.ExecuteScalarAsync());
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PreflightChecksInstalledLocalModelWithoutApiKeys(bool installed)
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "CueBridge-local-preflight", Guid.NewGuid().ToString("N")));
        var tools = new ToolRegistry(new ProcessRunner());
        tools.SetPath("yt-dlp", Environment.ProcessPath!);
        using var http = new HttpClient(new Handler((_, _) => Task.FromResult(Json(installed ? Installed : "{\"models\":[]}"))));
        var options = new SubtitleOptions(SubtitleRoute.ExistingTrack, "en", "ko", "manual:en", Provider.Local, LocalAiDefaults.Model);
        var job = new Job(Guid.NewGuid(), 1, JobState.Queued, 1, new(VideoUrl.Parse("https://youtu.be/abcdefghijk"), new(paths.Data), options), "Local test");
        var preflight = new ExecutionPreflight(tools, new AiGateway(http, new ForbiddenSecrets()), new ForbiddenSecrets(), new ArtifactStore(paths));
        if (installed) await preflight.CheckAsync(job, default);
        else Assert.Equal("ModelUnavailable", (await Assert.ThrowsAsync<AppException>(() => preflight.CheckAsync(job, default))).Code);
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal("127.0.0.1", request.RequestUri!.Host);
            Assert.Equal(11434, request.RequestUri.Port);
            return send(request, ct);
        }
    }
    private sealed class ProgressSink(Action<LocalModelDownloadProgress> report) : IProgress<LocalModelDownloadProgress>
    { public void Report(LocalModelDownloadProgress value) => report(value); }
    private sealed class ForbiddenSecrets : ISecretStore
    {
        public string Mode => "forbidden";
        public Task<string?> ReadAsync(Provider p, CancellationToken ct) => throw new InvalidOperationException("Local AI must not read an API key");
        public Task WriteAsync(Provider p, string key, CancellationToken ct) => throw new InvalidOperationException();
        public Task DeleteAsync(Provider p, CancellationToken ct) => throw new InvalidOperationException();
    }
}
