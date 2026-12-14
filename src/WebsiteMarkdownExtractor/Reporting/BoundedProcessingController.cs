namespace WebsiteMarkdownExtractor.Reporting;

public sealed class BoundedProcessingController : IDisposable
{
    private readonly SemaphoreSlim _semaphore;
    private readonly CancellationTokenSource _cancellation = new();

    public BoundedProcessingController(int maximumConcurrency)
    {
        if (maximumConcurrency < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumConcurrency));

        MaximumConcurrency = maximumConcurrency;
        _semaphore = new SemaphoreSlim(maximumConcurrency, maximumConcurrency);
    }

    public int MaximumConcurrency { get; }
    public CancellationToken CancellationToken => _cancellation.Token;
    public bool IsCancellationRequested => _cancellation.IsCancellationRequested;

    public void Cancel() => _cancellation.Cancel();

    public async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken externalCancellation = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            _cancellation.Token,
            externalCancellation);
        await _semaphore.WaitAsync(linked.Token);
        try
        {
            return await operation(linked.Token);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public void Dispose()
    {
        _semaphore.Dispose();
        _cancellation.Dispose();
    }
}
