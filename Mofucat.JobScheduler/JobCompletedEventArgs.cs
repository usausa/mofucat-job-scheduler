namespace Mofucat.JobScheduler;

public sealed class JobCompletedEventArgs : EventArgs
{
    private static readonly Exception CanceledMarker = new OperationCanceledException();

    private readonly Exception? result;

    public string JobName { get; }

    public DateTimeOffset Time { get; }

    public TimeSpan Duration { get; }

    public Exception? Exception => Canceled ? null : result;

    public bool Canceled => ReferenceEquals(result, CanceledMarker);

    public JobCompletedEventArgs(string jobName, DateTimeOffset time, TimeSpan duration, Exception? exception, bool canceled)
    {
        JobName = jobName;
        Time = time;
        Duration = duration;
        result = canceled ? CanceledMarker : exception;
    }
}
