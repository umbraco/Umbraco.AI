using Microsoft.Extensions.Logging;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// What waits to be sent to one hub connection, sent in order by one consumer, so a slow connection delays
/// nobody else.
/// </summary>
/// <remarks>
/// Bounded by count and by approximate size. A send that doesn't fit is dropped, which a client sees as a gap
/// in <c>seq</c>. Sends that must not be lost to a full queue are counted on their own.
/// </remarks>
internal sealed class CopilotWorkspaceHubOutbox
{
    internal const int MaxItems = 1000;
    internal const int MaxBytes = 4 * 1024 * 1024;
    internal const int MaxKeptItems = 32;

    private readonly Lock _lock = new();
    private readonly Queue<Item> _queue = new();
    private readonly CancellationTokenSource _closed = new();
    private readonly ILogger _logger;
    private Task _consumer = Task.CompletedTask;
    private bool _isRunning;
    private bool _isClosed;
    private bool _hasLoggedDrop;
    private int _items;
    private int _keptItems;
    private long _bytes;

    public CopilotWorkspaceHubOutbox(ILogger logger) => _logger = logger;

    /// <summary>Completes when everything queued so far has been sent or dropped.</summary>
    public Task Idle
    {
        get
        {
            lock (_lock)
            {
                return _consumer;
            }
        }
    }

    /// <summary>
    /// Queues a send without waiting for it.
    /// </summary>
    /// <param name="send">The send; its token is cancelled when the connection closes.</param>
    /// <param name="bytes">Roughly how much it holds.</param>
    /// <param name="keep">Whether it goes in even when the queue is full.</param>
    public bool TryPost(Func<CancellationToken, Task> send, int bytes, bool keep)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return false;
            }

            // One send larger than the limit still goes into an empty queue.
            var isFull = keep
                ? _keptItems >= MaxKeptItems
                : _items >= MaxItems || (_bytes > 0 && _bytes + bytes > MaxBytes);
            if (isFull)
            {
                if (!_hasLoggedDrop)
                {
                    _hasLoggedDrop = true;
                    _logger.LogWarning("A Copilot Workspace hub connection is too slow; dropping what doesn't fit");
                }

                return false;
            }

            _queue.Enqueue(new Item(send, keep ? 0 : bytes, keep));
            if (keep)
            {
                _keptItems++;
            }
            else
            {
                _items++;
                _bytes += bytes;
            }

            if (!_isRunning)
            {
                _isRunning = true;

                // Without the flow, the consumer would share the poster's request and database scope.
                using (ExecutionContext.SuppressFlow())
                {
                    _consumer = Task.Run(DrainAsync);
                }
            }

            return true;
        }
    }

    /// <summary>Drops what is queued; nothing more gets in.</summary>
    public void Close()
    {
        lock (_lock)
        {
            _isClosed = true;
            _queue.Clear();
            _items = 0;
            _keptItems = 0;
            _bytes = 0;
        }

        _closed.Cancel();
    }

    private async Task DrainAsync()
    {
        while (true)
        {
            Item item;
            lock (_lock)
            {
                if (!_queue.TryDequeue(out item))
                {
                    _isRunning = false;
                    _hasLoggedDrop = false;
                    return;
                }

                if (item.Keep)
                {
                    _keptItems--;
                }
                else
                {
                    _items--;
                    _bytes -= item.Bytes;
                }
            }

            try
            {
                await item.Send(_closed.Token);
            }
            catch (Exception ex)
            {
                if (!_closed.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Couldn't send to a Copilot Workspace hub connection");
                }
            }
        }
    }

    private readonly record struct Item(Func<CancellationToken, Task> Send, int Bytes, bool Keep);
}
