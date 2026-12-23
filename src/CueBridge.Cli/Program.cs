using System.Runtime.InteropServices;
using System.Text;
using CueBridge.Cli;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(false);
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
// Unix에서 SIGTERM·SIGHUP으로 바로 종료되면 외부 도구가 고아로 남고 작업이 실행 중으로 기록된다. Ctrl+C와 같이 취소한다.
void Stop(PosixSignalContext context) { context.Cancel = true; cancellation.Cancel(); }
using var terminate = OperatingSystem.IsWindows() ? null : PosixSignalRegistration.Create(PosixSignal.SIGTERM,Stop);
using var hangup = OperatingSystem.IsWindows() ? null : PosixSignalRegistration.Create(PosixSignal.SIGHUP,Stop);
return await new CliHost().RunAsync(args,Console.In,Console.Out,Console.Error,cancellation.Token);
