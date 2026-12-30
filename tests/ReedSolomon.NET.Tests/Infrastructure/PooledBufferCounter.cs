using System.Diagnostics.Tracing;

namespace ReedSolomon.NET.Tests.Infrastructure;

/// <summary>
/// Counts the arrays that the whole process rents from the shared pools and returns to them.
/// </summary>
internal sealed class PooledBufferCounter : EventListener
{
    private const string ArrayPoolEventSourceName = "System.Buffers.ArrayPoolEventSource";

    private long _rentedCount;
    private long _returnedCount;

    public long RentedCount => Interlocked.Read(ref _rentedCount);

    public long MissingCount => RentedCount - Interlocked.Read(ref _returnedCount);

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name == ArrayPoolEventSourceName)
        {
            EnableEvents(eventSource, EventLevel.Verbose);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        switch (eventData.EventName)
        {
            case "BufferRented":
                Interlocked.Increment(ref _rentedCount);
                break;
            case "BufferReturned":
                Interlocked.Increment(ref _returnedCount);
                break;
        }
    }
}
