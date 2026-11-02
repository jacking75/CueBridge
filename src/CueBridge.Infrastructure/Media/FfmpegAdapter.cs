using System.Globalization;
using System.Text.Json;
using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
using CueBridge.Infrastructure.Processes;
using CueBridge.Infrastructure.Tools;
namespace CueBridge.Infrastructure.Media;
public sealed class FfmpegAdapter(ProcessRunner runner, ToolRegistry tools) : IMediaProcessor
{
    public async Task<MediaProbe> ProbeAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path) || new FileInfo(path).Length == 0) throw new AppException("MediaInvalid","미디어 파일이 없거나 비어 있다.");
        var result = await runner.RunAsync(tools.Resolve("ffprobe"),["-v","error","-show_streams","-show_format","-of","json",path],null,TimeSpan.FromSeconds(30),ct); ProcessRunner.RequireSuccess(result);
        using var json = JsonDocument.Parse(result.Output); var root = json.RootElement; var streams = root.GetProperty("streams").EnumerateArray().ToArray();
        bool video = streams.Any(s => s.GetProperty("codec_type").GetString() == "video"), audio = streams.Any(s => s.GetProperty("codec_type").GetString() == "audio");
        int height = streams.Where(s => s.TryGetProperty("height",out _)).Select(s => s.GetProperty("height").GetInt32()).DefaultIfEmpty().Max();
        var format = root.GetProperty("format");
        long duration = format.TryGetProperty("duration",out var d) && double.TryParse(d.GetString(),NumberStyles.Float,CultureInfo.InvariantCulture,out double sec) && double.IsFinite(sec) ? (long)Math.Round(sec * 1000) : 0;
        if (duration <= 0 || !video && !audio) throw new AppException("MediaInvalid","유효한 스트림·길이를 확인하지 못했다.");
        return new(duration,video,audio,height,format.GetProperty("format_name").GetString() ?? "unknown");
    }
    private async Task ConvertAsync(string source, string target, IEnumerable<string> options, CancellationToken ct, IEnumerable<string>? before = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var result = await runner.RunAsync(tools.Resolve("ffmpeg"),["-nostdin","-hide_banner","-loglevel","error","-y",..(before ?? []),"-i",source,..options,target],null,TimeSpan.FromHours(1),ct); ProcessRunner.RequireSuccess(result);
    }
    public async Task<string> ExtractAsync(string path, string target, CancellationToken ct, long? startMs = null, long? lengthMs = null)
    {
        var options = new List<string> { "-vn","-map","0:a:0","-ac","1","-ar","16000","-c:a","pcm_s16le" };
        if (lengthMs.HasValue) { options.Add("-t"); options.Add((lengthMs.Value/1000m).ToString(CultureInfo.InvariantCulture)); }
        string[] before = startMs.HasValue ? ["-ss",(startMs.Value/1000m).ToString(CultureInfo.InvariantCulture)] : [];
        await ConvertAsync(path,target,options,ct,before); return target;
    }
    public async Task<string> ConvertAudioAsync(string source, AudioOptions options, string target, CancellationToken ct)
    {
        if (options.Format == "source") return source;
        if (!options.AllowTranscode) throw Errors.Selection("변환 허용이 필요하다.");
        string codec = options.Format switch { "mp3" => "libmp3lame", "m4a" => "aac", "wav" => "pcm_s16le", _ => throw Errors.Selection("지원하지 않는 오디오 형식이다.") };
        var args = new List<string> { "-map","0:a:0","-vn","-c:a",codec,"-ar",options.SampleRateHz.ToString(CultureInfo.InvariantCulture),"-ac",options.Channels.ToString(CultureInfo.InvariantCulture) };
        if (options.Format != "wav") args.AddRange(["-b:a",$"{options.BitrateKbps}k"]);
        await ConvertAsync(source,target,args,ct); return target;
    }
    public Task DecodeSampleAsync(string path, CancellationToken ct) => DecodeAsync(path,ct);
    private async Task DecodeAsync(string path, CancellationToken ct)
    { var result = await runner.RunAsync(tools.Resolve("ffmpeg"),["-nostdin","-v","error","-i",path,"-t","30","-f","null","-"],null,TimeSpan.FromMinutes(2),ct); ProcessRunner.RequireSuccess(result); }
}
