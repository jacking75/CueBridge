using System.Diagnostics;
using System.Text;
using CueBridge.Domain.Common;
namespace CueBridge.Infrastructure.Processes;
public record ProcessResult(int ExitCode, string Output, string Error);
public sealed class ProcessRunner
{
    public async Task<ProcessResult> RunAsync(string executable, IEnumerable<string> arguments, string? cwd, TimeSpan timeout, CancellationToken ct, string? input = null)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = input is not null, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        if (cwd is not null) start.WorkingDirectory = cwd;
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        try { process.Start(); } catch (System.ComponentModel.Win32Exception) { throw new AppException("ToolMissing","도구를 실행할 수 없다. 설치 경로를 확인해야 한다."); }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(timeout);
        using var registration = deadline.Token.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { } });
        static async Task<string> DrainAsync(StreamReader reader)
        {
            var builder = new StringBuilder(); var buffer = new char[8192]; int count;
            while ((count = await reader.ReadAsync(buffer)) != 0) if (builder.Length < 16 * 1024 * 1024) builder.Append(buffer,0,Math.Min(count,16 * 1024 * 1024 - builder.Length));
            return builder.ToString();
        }
        Task<string> output = DrainAsync(process.StandardOutput), error = DrainAsync(process.StandardError);
        if (input is not null) { await process.StandardInput.WriteAsync(input.AsMemory(),deadline.Token); process.StandardInput.Close(); }
        try { await process.WaitForExitAsync(deadline.Token); }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(true); await process.WaitForExitAsync(CancellationToken.None); } catch (InvalidOperationException) { }
            await Task.WhenAll(output,error);
            ct.ThrowIfCancellationRequested(); throw new AppException("ToolTimeout","도구 실행 제한 시간을 초과했다.");
        }
        // Unix 터미널의 Ctrl+C는 자식에게도 전달되어 취소 토큰보다 자식 종료가 먼저 보일 수 있다. 도구 실패로 오인하지 않도록 잠시 확인한다.
        if (process.ExitCode != 0 && !OperatingSystem.IsWindows()) await Task.Delay(250,ct);
        return new(process.ExitCode,await output,await error);
    }
    public static void RequireSuccess(ProcessResult result)
    { if (result.ExitCode != 0) throw new AppException("ToolFailed","외부 도구가 실패했다. 접근 권한·포맷·도구 버전을 확인해야 한다."); }
}
