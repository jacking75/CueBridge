using CueBridge.Application.Abstractions;
using CueBridge.Domain.Jobs;

namespace CueBridge.Cli;

// Process environment keys are read into memory only; requests, responses and the job DB never contain them.
public sealed class AgentSecretStore(ISecretStore fallback, Func<string,string?>? environment=null) : ISecretStore
{
    public string Mode => "Process environment / " + fallback.Mode;
    public Task<string?> ReadAsync(Provider provider,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string? name=provider switch { Provider.OpenAI=>"CUEBRIDGE_OPENAI_API_KEY",Provider.Anthropic=>"CUEBRIDGE_ANTHROPIC_API_KEY",_=>null };
        string? value=name is null ? null : (environment ?? Environment.GetEnvironmentVariable)(name);
        return string.IsNullOrWhiteSpace(value) ? fallback.ReadAsync(provider,ct) : Task.FromResult<string?>(value);
    }
    public Task WriteAsync(Provider provider,string key,CancellationToken ct)=>fallback.WriteAsync(provider,key,ct);
    public Task DeleteAsync(Provider provider,CancellationToken ct)=>fallback.DeleteAsync(provider,ct);
}
