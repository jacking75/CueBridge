using CueBridge.Application.Abstractions;
using CueBridge.Domain.Jobs;
using CueBridge.Domain.Common;
using CueBridge.Domain.Subtitles;
using CueBridge.Infrastructure.Processes;
namespace CueBridge.Infrastructure.Stt;
public sealed class WhisperCppAdapter(ProcessRunner runner, IArtifactStore artifacts,LocalModelManager? models=null) : ILocalTranscriber
{
    public async Task<SubtitleDocument> TranscribeAsync(SttOptions options, string audio, string language, CancellationToken ct)
    {
        if (!Path.IsPathFullyQualified(options.EnginePath) || !File.Exists(options.EnginePath) || !File.Exists(options.Model)) throw Errors.Selection("whisper-cli와 로컬 모델 파일을 설치·선택해야 한다.");
        if (options.ModelHash.Length != 64 || !string.Equals(await artifacts.HashAsync(options.Model,ct),options.ModelHash,StringComparison.OrdinalIgnoreCase)) throw new AppException("ModelHash","모델 SHA-256이 선택 당시와 다르다.");
        using var lease=models?.Lease(options.Model);
        string output = audio + ".whisper";
        var result = await runner.RunAsync(options.EnginePath,["-m",options.Model,"-f",audio,"-l",language,"-osrt","-of",output,"-ng","-t",Math.Max(1,Math.Min(Environment.ProcessorCount/2,8)).ToString()],null,TimeSpan.FromHours(2),ct); ProcessRunner.RequireSuccess(result);
        string srt = output + ".srt";
        if (!File.Exists(srt)) throw new AppException("SttOutputMissing","로컬 전사 구간 파일이 없다.");
        return SrtParser.Parse(SubtitleParser.StrictUtf8.GetString(await File.ReadAllBytesAsync(srt,ct)),language);
    }
}
