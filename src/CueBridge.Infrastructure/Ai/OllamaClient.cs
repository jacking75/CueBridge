using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;

namespace CueBridge.Infrastructure.Ai;

/// <summary>The supported local translation model runs on this computer only.</summary>
public sealed class OllamaClient(HttpClient http) : ILocalLlmService
{
    private const string Endpoint = "http://127.0.0.1:11434/api/";

    public async Task<IReadOnlyList<ModelDescriptor>> ModelsAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint + "tags");
            using var response = await SendAsync(request, timeout.Token, ct);
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
            return json.RootElement.GetProperty("models").EnumerateArray()
                .Where(m => IsSupportedModel(m.GetProperty("name").GetString())
                    && (!m.TryGetProperty("remote_host", out var host) || string.IsNullOrEmpty(host.GetString()))
                    && (!m.TryGetProperty("remote_model", out var remote) || string.IsNullOrEmpty(remote.GetString())))
                .Select(m => new ModelDescriptor(Provider.Local, m.GetProperty("name").GetString()!, true, false,
                    "InstalledLocally", $"Ollama · {m.GetProperty("name").GetString()} · local translation"))
                .ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new AppException("LocalLlmUnavailable", "Ollama 응답 시간이 초과되었습니다. 실행 상태를 확인한 뒤 다시 시도하세요."); }
    }

    public async Task PullAsync(string model, IProgress<LocalModelDownloadProgress>? progress, CancellationToken ct)
    {
        CheckModel(model);
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint + "pull")
        {
            Content = JsonContent.Create(new { model, stream = true })
        };
        using var response = await SendAsync(request, ct, ct);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        bool succeeded = false;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (root.TryGetProperty("error", out _))
                throw new AppException("LocalModelDownload", "로컬 LLM 다운로드에 실패했다. Ollama의 실행 상태와 디스크 여유 공간을 확인한 뒤 다시 시도하세요.");
            string status = root.GetProperty("status").GetString() ?? "";
            long total = root.TryGetProperty("total", out var t) ? t.GetInt64() : 0;
            long completed = root.TryGetProperty("completed", out var c) ? c.GetInt64() : 0;
            progress?.Report(new(status, completed, total));
            succeeded = status == "success";
        }
        if (!succeeded || !(await ModelsAsync(ct)).Any(m => m.Id == model))
            throw new AppException("LocalModelDownload", "모델 설치가 완료되지 않았다. 다운로드 버튼으로 다시 시도하세요.");
    }

    public async Task<TranslationResult> TranslateAsync(string model, TranslationRequest input, CancellationToken ct)
    {
        CheckModel(model);
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint + "chat")
        {
            Content = JsonContent.Create(new
            {
                model, stream = false, think = false,
                format = AiGateway.TranslationSchema,
                options = new { temperature = 0, num_ctx = 32768, num_predict = 8192 },
                messages = new[]
                {
                    new { role = "system", content = AiGateway.TranslationInstruction(input) },
                    new { role = "user", content = JsonSerializer.Serialize(input, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) }
                }
            })
        };
        using var response = await SendAsync(request, ct, ct);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = json.RootElement;
        if (root.TryGetProperty("error", out _) || !root.GetProperty("done").GetBoolean()
            || root.TryGetProperty("done_reason", out var reason) && reason.GetString() != "stop")
            throw new AppException("TranslationSchema", "로컬 LLM 번역 응답이 완성되지 않았다.");
        return new(root.GetProperty("message").GetProperty("content").GetString() ?? "",
            root.TryGetProperty("prompt_eval_count", out var prompt) ? prompt.GetInt64() : 0,
            root.TryGetProperty("eval_count", out var output) ? output.GetInt64() : 0);
    }

    // Existing jobs keep their fixed 4B snapshot; new jobs use the 1.7B default.
    private static bool IsSupportedModel(string? model) => model is LocalAiDefaults.Model or LocalAiDefaults.PreviousModel;

    private static void CheckModel(string model)
    {
        if (!IsSupportedModel(model))
            throw new AppException("ModelUnavailable", $"지원하는 로컬 LLM은 {LocalAiDefaults.Model}이다. 설정에서 기본 모델을 선택하세요.");
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken requestToken, CancellationToken callerToken)
    {
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, requestToken); }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !callerToken.IsCancellationRequested)
        {
            throw new AppException("LocalLlmUnavailable", "Ollama에 연결할 수 없다. Ollama를 설치·실행한 뒤 설치 상태를 다시 확인하세요.");
        }
        if (response.IsSuccessStatusCode) return response;
        var status = response.StatusCode;
        response.Dispose();
        if (status == HttpStatusCode.NotFound)
            throw new AppException("ModelUnavailable", "로컬 모델을 찾을 수 없다. 설정에서 모델을 다운로드하거나 Ollama를 업데이트하세요.");
        throw new AppException("LocalLlmError", $"로컬 Ollama가 HTTP {(int)status} 응답을 반환했다. Ollama의 실행 상태와 모델을 확인하세요.");
    }
}
