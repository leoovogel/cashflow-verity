namespace Transactions.IntegrationTests.Persistence;

internal sealed class ConcurrentRegistrations(int participants)
{
    private readonly TaskCompletionSource _lookupsFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _arrived;
    private int _conflicts;

    public int Conflicts => Volatile.Read(ref _conflicts);

    public Task WaitForEveryLookupAsync()
    {
        if (Interlocked.Increment(ref _arrived) == participants)
        {
            _lookupsFinished.TrySetResult();
        }

        return _lookupsFinished.Task;
    }

    public void RecordConflict() => Interlocked.Increment(ref _conflicts);
}
