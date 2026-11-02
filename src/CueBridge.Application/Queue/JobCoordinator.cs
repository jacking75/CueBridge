using CueBridge.Application.Abstractions;
using CueBridge.Domain.Common;
using CueBridge.Domain.Jobs;
namespace CueBridge.Application.Queue;
public sealed class JobCoordinator(IJobRepository jobs, IJobPipeline pipeline, IRequestLedger ledger, SemaphoreSlim executionGate) : IAsyncDisposable
{
    private readonly SemaphoreSlim startGate = new(1,1);
    private CancellationTokenSource? active;
    private Guid? activeId;
    private volatile bool pause;
    private bool disposed;
    private Task? worker;
    public event Action? Changed;
    public event Action<string>? Notice;
    public string Mode { get; private set; } = "Idle";
    public bool IsRunning => worker is { IsCompleted:false };
    public Task StartAsync()
    {
        if (disposed) throw new ObjectDisposedException(nameof(JobCoordinator));
        if (IsRunning) return Task.CompletedTask;
        pause=false; Mode="Running"; worker=Task.Run(RunAsync); Changed?.Invoke(); return Task.CompletedTask;
    }
    public void Pause() { pause=true; Mode="PauseRequested"; Changed?.Invoke(); }
    public void Cancel(Guid id) { if (activeId==id) active?.Cancel(); else _=CancelQueuedAsync(id); }
    private async Task CancelQueuedAsync(Guid id)
    { var j=(await jobs.ListAsync()).FirstOrDefault(j=>j.Id==id); if(j is null || j.Terminal) return; await jobs.SaveAsync(j.Transition(JobState.Cancelled),j.Revision); Changed?.Invoke(); }
    public async Task RetryAsync(Guid id, bool allowUnknown = false)
    {
        var job=(await jobs.ListAsync()).Single(j=>j.Id==id);
        if(await ledger.HasUnknownAsync(id,CancellationToken.None) && !allowUnknown) throw new AppException("UnknownRemoteOutcome","과금 불명 요청은 자동 재전송하지 않는다. 중복 비용 확인이 필요하다.");
        await jobs.SaveAsync(job.Transition(JobState.Queued),job.Revision); Changed?.Invoke();
    }
    private async Task RunAsync()
    {
        if(!await startGate.WaitAsync(0)) return;
        try
        {
            while(!pause)
            {
                var job=(await jobs.ListAsync()).FirstOrDefault(j=>j.State==JobState.Queued); if(job is null) break;
                await executionGate.WaitAsync(); active=new CancellationTokenSource(); activeId=job.Id;
                try
                {
                    var next=job.Transition(JobState.Preflighting) with { Attempt=job.Attempt+1 }; await jobs.SaveAsync(next,job.Revision); job=next; Changed?.Invoke();
                    job.Snapshot.Validate();
                    if(await ledger.HasUnknownAsync(job.Id,active.Token)) throw new AppException("UnknownRemoteOutcome","과금 불명 요청 확인이 필요하다.");
                    next=job.Transition(JobState.Running); await jobs.SaveAsync(next,job.Revision); job=next; Changed?.Invoke();
                    var result=await pipeline.RunAsync(job,async step=>
                    {
                        active.Token.ThrowIfCancellationRequested();
                        if(pause) throw new PauseAtBoundaryException();
                        var progress=job with { Revision=job.Revision+1,Step=step }; await jobs.SaveAsync(progress,job.Revision); job=progress; Changed?.Invoke();
                    },active.Token);
                    next=job.Transition(result.Warnings ? JobState.CompletedWithWarnings : JobState.Completed); await jobs.SaveAsync(next,job.Revision); job=next;
                }
                catch(PauseAtBoundaryException) { await jobs.SaveAsync(job.Transition(JobState.Paused),job.Revision); }
                catch(OperationCanceledException)
                {
                    var cancelling=job.Transition(JobState.Cancelling); await jobs.SaveAsync(cancelling,job.Revision);
                    await jobs.SaveAsync(cancelling.Transition(JobState.Cancelled),cancelling.Revision);
                }
                catch(Exception ex)
                {
                    var latest=(await jobs.ListAsync()).FirstOrDefault(j=>j.Id==job.Id);
                    if(latest is null||latest.Revision!=job.Revision)
                    {
                        Notice?.Invoke("작업 상태가 다른 명령에서 변경되어 오래된 실행 결과를 무시했다.");
                        continue;
                    }
                    string code=ex is AppException a ? a.Code : "Unexpected";
                    JobState state=code=="Budget" ? JobState.NeedsBudgetConfirmation : code is "NeedsSelection" or "ProviderAuth" or "ModelUnavailable" or "UnknownRemoteOutcome" or "SecretStore" ? JobState.NeedsSelection : JobState.Failed;
                    await jobs.SaveAsync(job.Transition(state,code),job.Revision); Notice?.Invoke(Errors.Safe(ex));
                    if(state is JobState.NeedsSelection or JobState.NeedsBudgetConfirmation) pause=true;
                }
                finally { active.Dispose(); active=null; activeId=null; executionGate.Release(); Changed?.Invoke(); }
            }
        }
        finally { Mode=pause ? "Paused" : "Idle"; startGate.Release(); Changed?.Invoke(); }
    }
    public async ValueTask DisposeAsync()
    {
        disposed=true; pause=true; active?.Cancel(); if(worker is not null) await worker; startGate.Dispose();
    }
    private sealed class PauseAtBoundaryException : Exception;
}
