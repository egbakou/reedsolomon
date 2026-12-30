namespace ReedSolomon.NET.Tests.Infrastructure.Streams;

/// <summary>
/// Counts how many stream operations run at the same time. Each one waits until the
/// expected number has started, or until the timeout when they run one after another, so
/// the result does not depend on timing.
/// </summary>
public sealed class ConcurrencyTracker(int expectedConcurrency, int barrierTimeoutMilliseconds)
{
    private readonly TaskCompletionSource _allArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _inFlight;
    private int _peak;

    public int PeakConcurrent => Volatile.Read(ref _peak);

    public async ValueTask EnterAsync()
    {
        var inFlight = Interlocked.Increment(ref _inFlight);

        // Another operation can raise the peak between the read and the write.
        int previousPeak;
        do
        {
            previousPeak = Volatile.Read(ref _peak);
            if (inFlight <= previousPeak)
            {
                break;
            }
        } while (Interlocked.CompareExchange(ref _peak, inFlight, previousPeak) != previousPeak);

        if (inFlight >= expectedConcurrency)
        {
            _allArrived.TrySetResult();
        }

        await Task.WhenAny(_allArrived.Task, Task.Delay(barrierTimeoutMilliseconds))
            .ConfigureAwait(false);
    }

    public void Exit()
        => Interlocked.Decrement(ref _inFlight);
}
