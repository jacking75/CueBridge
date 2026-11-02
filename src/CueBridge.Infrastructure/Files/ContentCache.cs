using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Infrastructure.Platform;
namespace CueBridge.Infrastructure.Files;
public sealed class ContentCache(AppPaths paths):IContentCache
{
    private record Envelope(string Payload,string Hash,DateTimeOffset WrittenAt);
    private string PathFor(string kind,string key)
    {if(kind is not ("translation" or "stt")||key.Length!=64||key.Any(c=>!Uri.IsHexDigit(c)))throw new ArgumentException("Invalid cache key");return SafePath.Under(paths.Cache,$"{kind}/{key}.json");}
    public async Task<T?> ReadAsync<T>(string kind,string key,CancellationToken ct)
    {
        string path=PathFor(kind,key);if(!File.Exists(path))return default;
        try
        {
            var envelope=JsonSerializer.Deserialize<Envelope>(await File.ReadAllBytesAsync(path,ct));
            if(envelope is null||envelope.WrittenAt<DateTimeOffset.UtcNow.AddDays(-30)||Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(envelope.Payload)))!=envelope.Hash)return default;
            return JsonSerializer.Deserialize<T>(envelope.Payload);
        }catch(JsonException){return default;}
    }
    public async Task WriteAsync<T>(string kind,string key,T value,CancellationToken ct)
    {
        string path=PathFor(kind,key);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);string json=JsonSerializer.Serialize(value);
        var envelope=new Envelope(json,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))),DateTimeOffset.UtcNow);await ArtifactStore.AtomicWriteAsync(path,JsonSerializer.SerializeToUtf8Bytes(envelope),ct);
    }
}
