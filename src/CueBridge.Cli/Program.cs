using System.Text;
using CueBridge.Cli;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(false);
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
return await new CliHost().RunAsync(args,Console.In,Console.Out,Console.Error,cancellation.Token);
