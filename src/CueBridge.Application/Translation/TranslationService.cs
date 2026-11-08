using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Subtitles;
using CueBridge.Application.Queue;
namespace CueBridge.Application.Translation;
public static class TranslationResponseValidator
{
    public static IReadOnlyDictionary<string,string> Parse(string json, IReadOnlyList<TranslationInput> expected)
    {
        try
        {
            using var doc = JsonDocument.Parse(json); var items = doc.RootElement.GetProperty("items"); var result = new Dictionary<string,string>();
            if (doc.RootElement.EnumerateObject().Count() != 1) throw new JsonException();
            foreach (var item in items.EnumerateArray())
            {
                if (item.EnumerateObject().Count() != 2) throw new JsonException();
                string id = item.GetProperty("id").GetString()!, text = item.GetProperty("text").GetString()!;
                if (string.IsNullOrWhiteSpace(text) || !result.TryAdd(id,text)) throw new JsonException();
            }
            if (result.Count != expected.Count || expected.Any(e => !result.ContainsKey(e.Id))) throw new JsonException();
            return result;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        { throw new AppException("TranslationSchema","번역 응답의 ID·본문·구조가 요청과 다르다."); }
    }
}
public static class TranslationChunker
{
    // UTF-8 bytes conservatively upper-bound ordinary tokenizer input. Reserve output and prompt/context separately.
    public static IReadOnlyList<IReadOnlyList<SubtitleCue>> Split(IReadOnlyList<SubtitleCue> cues, int maxBytes = 10000)
    {
        var chunks = new List<IReadOnlyList<SubtitleCue>>(); var current = new List<SubtitleCue>(); int bytes = 0;
        foreach (var cue in cues)
        {
            int cost = Encoding.UTF8.GetByteCount(cue.SourceText) + 128;
            if (cost > maxBytes) throw Errors.Selection("한 cue가 번역 입력 한도를 초과한다. 원문을 편집해야 한다.");
            if (bytes + cost > maxBytes) { chunks.Add(current.ToArray()); current.Clear(); bytes = 0; }
            current.Add(cue); bytes += cost;
        }
        if (current.Count > 0) chunks.Add(current.ToArray()); return chunks;
    }
}
public static class GlossaryService
{
    public static IReadOnlyDictionary<string,string> Parse(string text)
    {
        var result = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (string line in text.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var pair = line.Trim().Split('\t');
            if (pair.Length != 2 || pair.Any(p => string.IsNullOrWhiteSpace(p) || p.Length > 200) || result.TryGetValue(pair[0],out var previous) && previous != pair[1]) throw Errors.Selection("용어집은 원문과 번역을 탭으로 구분하며 충돌하는 중복을 허용하지 않는다.");
            result[pair[0]] = pair[1];
        }
        if (result.Count > 100) throw Errors.Selection("용어집은 100쌍 이하여야 한다."); return result;
    }
}
public sealed class RemoteCallGate(IRequestLedger ledger)
{
    public async Task<T> ExecuteAsync<T>(Job job, string model, string operation, string chunk, decimal maximum, Func<CancellationToken,Task<T>> send, Func<T,decimal> settle, CancellationToken ct, Func<Task>? beforeRequest = null)
    {
        int attempts=0;
        while(true)
        {
        attempts++;
        if(beforeRequest is not null)await beforeRequest();
        ct.ThrowIfCancellationRequested(); var options = (SubtitleOptions)job.Snapshot.Options; job.Snapshot.Validate();
        if (options.Provider is Provider.None or Provider.Local || operation == "transcription" && options.Provider != Provider.OpenAI) throw Errors.Selection("원격 공급사 조합을 실행할 수 없다.");
        if (options.Price?.Valid != true) throw new AppException("Budget","가격 확인이 만료되었다.");
        var request = new RemoteReservation(Guid.NewGuid(),job.Id,options.Provider,model,operation,chunk,maximum);
        await ledger.ReserveAsync(request,options.BudgetUsd,ct);
        try { ct.ThrowIfCancellationRequested(); } catch { await ledger.SetStatusAsync(request.Id,"NotSent",0,CancellationToken.None); throw; }
        await ledger.SetStatusAsync(request.Id,"Sent",null,CancellationToken.None);
        try
        {
            T result = await send(ct);
            await ledger.SetStatusAsync(request.Id,"Succeeded",settle(result),CancellationToken.None); return result;
        }
        catch (AppException ex) when (ex.Code is "ProviderAuth" or "ModelUnavailable" or "RateLimited" or "ProviderInput")
        {
            await ledger.SetStatusAsync(request.Id,"Rejected",0,CancellationToken.None);
            var delay=RetryPolicy.Delay(ex,attempts);if(delay is null)throw;
            await Task.Delay(delay.Value,ct);
        }
        catch { await ledger.SetStatusAsync(request.Id,"Unknown",null,CancellationToken.None); throw; }
        }
    }
}
public sealed class TranslationService(IAiGateway ai, IArtifactStore artifacts, RemoteCallGate gate,IContentCache? cache=null)
{
    public async Task<SubtitleDocument> TranslateAsync(Job job, SubtitleDocument document, Func<string,Task> boundary, CancellationToken ct, IReadOnlySet<string>? selected = null, bool semanticReview=false)
    {
        var options = (SubtitleOptions)job.Snapshot.Options;
        if (!options.NeedsTranslation && !semanticReview) return document;
        if(semanticReview && (options.Provider==Provider.None || options.Provider!=Provider.Local&&!options.TextConsent || string.IsNullOrEmpty(options.TranslationModel)))throw Errors.Selection("의미 검토는 공급사·번역 모델·텍스트 동의가 고정된 새 작업에서 실행해야 한다.");
        var glossary = options.GlossaryHash is null ? new Dictionary<string,string>() : await artifacts.ReadJsonAsync<Dictionary<string,string>>(job.Id,$"input/glossary-{options.GlossaryHash}.json",ct) ?? throw Errors.Selection("선택한 용어집 snapshot 파일이 없다. 자동으로 다른 용어집을 전송하지 않는다.");
        var all = document.Cues; var targets = selected is null ? all : all.Where(c => selected.Contains(c.Id)).ToArray();
        var translated = all.ToDictionary(c => c.Id); int index = 0;
        foreach (var chunk in TranslationChunker.Split(targets))
        {
            await boundary($"Translate:{++index}");
            int start = all.ToList().FindIndex(c => c.Id == chunk[0].Id), end = all.ToList().FindIndex(c => c.Id == chunk[^1].Id);
            static TranslationInput Input(SubtitleCue c) => new(c.Id,c.SourceText);
            var request = new TranslationRequest(options.SourceLanguage,options.TargetLanguage,chunk.Select(Input).ToArray(),all.Skip(Math.Max(0,start-2)).Take(Math.Min(start,2)).Select(Input).ToArray(),all.Skip(end+1).Take(2).Select(Input).ToArray(),glossary,semanticReview?"semantic-review":"translate",semanticReview?chunk.ToDictionary(c=>c.Id,c=>c.TranslatedText??""):null);
            string serialized = JsonSerializer.Serialize(request);
            string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"v1|{options.Provider}|{options.TranslationModel}|{options.GlossaryHash}|" + serialized)));
            string relative = $"translation/{key}.json";
            Dictionary<string,string>? values = null;
            var cached = await artifacts.ReadJsonAsync<Dictionary<string,string>>(job.Id,relative,ct);
            if(cached is null&&cache is not null)cached=await cache.ReadAsync<Dictionary<string,string>>("translation",key,ct);
            if (cached is not null && cached.Count == chunk.Count && chunk.All(c => cached.ContainsKey(c.Id) && !string.IsNullOrWhiteSpace(cached[c.Id]))) values = cached;
            if (values is null)
            {
                var price = options.Price;
                int inputBound = Encoding.UTF8.GetByteCount(serialized) + 4000, outputBound = 8192;
                decimal maximum = options.Provider==Provider.Local ? 0 : (inputBound * price!.InputPerMillion + outputBound * price.OutputPerMillion) / 1000000m;
                for(int repair=0;repair<=1&&values is null;repair++)
                {
                    string requestKey=repair==0?key:key+"-schema-repair";
                    string responsePath=$"translation/{requestKey}.response.json";
                    var response=await artifacts.ReadJsonAsync<TranslationResult>(job.Id,responsePath,ct);
                    if(response is null)
                    {
                        var sent=repair==0?request:request with{Mode=request.Mode+"-schema-repair"};
                        if(options.Provider==Provider.Local)
                        {
                            job.Snapshot.Validate();
                            await boundary($"Translate:{index}");
                            response=await ai.TranslateAsync(Provider.Local,options.TranslationModel!,sent,ct);
                        }
                        else response=await gate.ExecuteAsync(job,options.TranslationModel!,"translation",requestKey,maximum,t=>ai.TranslateAsync(options.Provider,options.TranslationModel!,sent,t),r=>(r.InputTokens*price!.InputPerMillion+r.OutputTokens*price.OutputPerMillion)/1000000m,ct,()=>boundary($"Translate:{index}"));
                        await artifacts.WriteJsonAsync(job.Id,responsePath,response,ct);
                    }
                    try{values=new(TranslationResponseValidator.Parse(response.Json,request.Items));}
                    catch(AppException ex)when(ex.Code=="TranslationSchema"&&repair==0){/* One paid repair, with a fresh reservation and the same fixed provider/model. */}
                }
                if(values is null)throw new AppException("TranslationSchema","한 번의 구조 교정 이후에도 번역 응답이 올바르지 않다.");
                await artifacts.WriteJsonAsync(job.Id,relative,values,ct);
                if(cache is not null)await cache.WriteAsync("translation",key,values,ct);
            }
            foreach (var cue in chunk) translated[cue.Id] = cue with { TranslatedText = values[cue.Id], TranslationStale = false, UserEdited = false };
        }
        return document with { Revision = document.Revision + 1, Cues = all.Select(c => translated[c.Id]).ToArray() };
    }
}
