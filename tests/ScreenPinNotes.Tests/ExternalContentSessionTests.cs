using ScreenPinNotes.Services;

namespace ScreenPinNotes.Tests;

public class ExternalContentSessionTests
{
    [Fact]
    public async Task NormalNotesDiscardOvertakenRead()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<ExternalContentReadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = new List<string>();
        var count = 0;
        using var session = new ExternalContentSession(_ =>
        {
            if (Interlocked.Increment(ref count) == 1) { started.SetResult(); return release.Task; }
            return Task.FromResult(new ExternalContentReadResult(true, "latest"));
        }, Dispatch, applied.Add, () => 0, () => 200, allowOvertakenResults: false);
        session.Request();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        session.Request();
        release.SetResult(new(true, ""));
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(["latest"], applied);
    }
    private static Task Dispatch(Action action) { action(); return Task.CompletedTask; }

    [Fact]
    public async Task MultipleRequestsShareOneReader_AndEndOnTheNewestResult()
    {
        var first = new TaskCompletionSource<ExternalContentReadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = new List<string>();
        var reads = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var session = new ExternalContentSession(_ =>
        {
            if (++reads != 1) return Task.FromResult(new ExternalContentReadResult(true, "latest"));
            started.SetResult();
            return first.Task;
        },
            Dispatch, applied.Add, () => 0, () => 200);
        session.Request();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        session.Request();
        session.Request();
        Assert.Equal(1, reads);
        first.SetResult(new(true, "older"));
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, reads);
        // The overtaken read is still newer than what was shown; the newest one is applied last.
        Assert.Equal(["older", "latest"], applied);
    }

    [Fact]
    public async Task DisposedSessionCannotApplyAnInFlightRead()
    {
        var read = new TaskCompletionSource<ExternalContentReadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = new List<string>();
        var session = new ExternalContentSession(_ => read.Task, Dispatch, applied.Add, () => 0, () => 200);
        session.Request();
        session.Dispose();
        read.SetResult(new(true, "late"));
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        session.Request();
        Assert.Empty(applied);
    }

    [Fact]
    public async Task FailureRetriesWithoutAnotherNotification_AndKeepsOldContent()
    {
        var reads = 0;
        var applied = new List<string>();
        using var session = new ExternalContentSession(_ => Task.FromResult(
            ++reads == 1 ? new ExternalContentReadResult(false, "error") : new(true, "recovered")),
            Dispatch, applied.Add, () => 0, () => 200);
        session.Request();
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(["recovered"], applied);
        Assert.Equal(2, reads);
    }
}
