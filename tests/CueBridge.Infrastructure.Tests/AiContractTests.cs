using System.Net;
using System.Text;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Infrastructure.Ai;
namespace CueBridge.Infrastructure.Tests;
public sealed class AiContractTests
{
    [Theory][InlineData(Provider.OpenAI)][InlineData(Provider.Anthropic)]
    public async Task FixedHostProviderHeadersAndSchema(Provider provider)
    {
        var handler=new Handler(async request=>
        {
            Assert.Equal(provider==Provider.OpenAI?"api.openai.com":"api.anthropic.com",request.RequestUri!.Host);
            Assert.Equal(provider==Provider.OpenAI,request.Headers.Authorization is not null);
            Assert.Equal(provider==Provider.Anthropic,request.Headers.Contains("x-api-key"));
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync());Assert.Equal("fixed-model",body.RootElement.GetProperty("model").GetString());
            Assert.True(body.RootElement.TryGetProperty(provider==Provider.OpenAI?"text":"output_config",out _));
            string json=provider==Provider.OpenAI?"{\"status\":\"completed\",\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"{\\\"items\\\":[]}\"}]}],\"usage\":{\"input_tokens\":10,\"output_tokens\":5}}":"{\"stop_reason\":\"end_turn\",\"content\":[{\"type\":\"text\",\"text\":\"{\\\"items\\\":[]}\"}],\"usage\":{\"input_tokens\":10,\"output_tokens\":5}}";
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json,Encoding.UTF8,"application/json")};
        });
        using var http=new HttpClient(handler);var ai=new AiGateway(http,new Secrets());var response=await ai.TranslateAsync(provider,"fixed-model",new("en","ko",[],[],[],new Dictionary<string,string>()),default);Assert.Equal(10,response.InputTokens);Assert.Equal(1,handler.Calls);
    }
    [Theory][InlineData(401,"ProviderAuth")][InlineData(404,"ModelUnavailable")][InlineData(429,"RateLimited")][InlineData(500,"UnknownRemoteOutcome")]
    public async Task FailuresNeverFallbackOrRetry(int status,string code)
    {var handler=new Handler(_=>Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)));using var http=new HttpClient(handler);var ai=new AiGateway(http,new Secrets());var ex=await Assert.ThrowsAsync<AppException>(()=>ai.TranslateAsync(Provider.Anthropic,"fixed",new("en","ko",[],[],[],new Dictionary<string,string>()),default));Assert.Equal(code,ex.Code);Assert.Equal(1,handler.Calls);}
    private sealed class Handler(Func<HttpRequestMessage,Task<HttpResponseMessage>> f):HttpMessageHandler{public int Calls;protected override Task<HttpResponseMessage>SendAsync(HttpRequestMessage request,CancellationToken ct){Calls++;return f(request);}}
    private sealed class Secrets:ISecretStore{public string Mode=>"test";public Task<string?>ReadAsync(Provider p,CancellationToken ct)=>Task.FromResult<string?>("canary");public Task WriteAsync(Provider p,string key,CancellationToken ct)=>Task.CompletedTask;public Task DeleteAsync(Provider p,CancellationToken ct)=>Task.CompletedTask;}
}
