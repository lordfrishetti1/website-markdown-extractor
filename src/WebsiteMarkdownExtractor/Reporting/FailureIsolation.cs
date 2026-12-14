using WebsiteMarkdownExtractor.Safety;

namespace WebsiteMarkdownExtractor.Reporting;

public enum ProcessingFailureScope
{
    Page,
    Template,
    Website
}

public sealed record ProcessingFailure(
    ProcessingFailureScope Scope,
    string Item,
    string Message);

public sealed record ProcessingItemResult<T>(
    T? Value,
    bool Succeeded,
    ProcessingFailure? Failure);

public sealed class GlobalSafetyException : Exception
{
    public GlobalSafetyException(string message)
        : base(message)
    {
    }

    public GlobalSafetyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class FailureIsolationRunner
{
    public async Task<IReadOnlyList<ProcessingItemResult<T>>> RunAsync<T>(
        IEnumerable<T> items,
        ProcessingFailureScope scope,
        Func<T, CancellationToken, Task<T>> processor,
        CancellationToken cancellationToken = default,
        int maxConcurrency = 4)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(processor);
        if (maxConcurrency < 1)
            throw new ArgumentOutOfRangeException(nameof(maxConcurrency));

        var itemList = items.ToList();
        if (itemList.Count == 0)
            return Array.Empty<ProcessingItemResult<T>>();

        using var semaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency);
        var tasks = itemList.Select(async item =>
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var value = await processor(item, cancellationToken).ConfigureAwait(false);
                return new ProcessingItemResult<T>(value, true, null);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (
                exception is not PathSafetyException &&
                exception is not GlobalSafetyException)
            {
                return new ProcessingItemResult<T>(
                    default,
                    false,
                    new ProcessingFailure(scope, item?.ToString() ?? "<unknown>", exception.Message));
            }
            finally
            {
                semaphore.Release();
            }
        }).ToArray();

        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        return results;
    }
}
