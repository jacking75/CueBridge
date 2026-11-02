namespace CueBridge.Domain.Jobs;

public sealed record Job(Guid Id, long QueueOrder, JobState State, int Revision, JobOptionsSnapshot Snapshot,
    string Title, string? Reason = null, string? Step = null, int Attempt = 0, DateTimeOffset? UpdatedAt = null)
{
    public bool Terminal => State is JobState.Completed or JobState.CompletedWithWarnings or JobState.Cancelled or JobState.Failed;
    public Job Transition(JobState next, string? reason = null)
    {
        JobStateMachine.Require(State, next);
        return this with { State = next, Reason = reason, Revision = Revision + 1, UpdatedAt = DateTimeOffset.UtcNow };
    }
}
public static class JobStateMachine
{
    public static void Require(JobState from, JobState to)
    {
        bool allowed = from == to || (from, to) switch
        {
            (JobState.Queued, JobState.Preflighting or JobState.Cancelled) => true,
            (JobState.Preflighting, JobState.Running or JobState.NeedsSelection or JobState.NeedsBudgetConfirmation or JobState.Failed or JobState.Cancelling) => true,
            (JobState.Running, JobState.PauseRequested or JobState.Paused or JobState.NeedsSelection or JobState.NeedsBudgetConfirmation or JobState.RetryWaiting or JobState.Cancelling or JobState.Failed or JobState.Completed or JobState.CompletedWithWarnings) => true,
            (JobState.PauseRequested, JobState.Paused or JobState.Cancelling or JobState.Completed or JobState.CompletedWithWarnings or JobState.Failed) => true,
            (JobState.Cancelling, JobState.Cancelled) => true,
            (JobState.Interrupted or JobState.Paused or JobState.Failed or JobState.Cancelled or JobState.NeedsSelection or JobState.NeedsBudgetConfirmation or JobState.RetryWaiting, JobState.Queued or JobState.Cancelled) => true,
            (_, JobState.Interrupted) when from is JobState.Running or JobState.Preflighting or JobState.PauseRequested or JobState.Cancelling or JobState.RetryWaiting => true,
            _ => false
        };
        if (!allowed) throw new InvalidOperationException($"Invalid state transition: {from} -> {to}");
    }
}
