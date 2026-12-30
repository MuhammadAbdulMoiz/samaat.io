using Samaat.Core.Diagnostics;
using Samaat.Transport;

namespace Samaat.Core.Drivers;

/// <summary>Turns RFCOMM chunks into whole messages. A chunk can split a message or carry several; an implementation must cap what it buffers.</summary>
public interface IFrameReader<out TMessage>
{
    IReadOnlyList<TMessage> Feed(ReadOnlySpan<byte> chunk);
}

/// <summary>
/// One RFCOMM link to one device, for drivers that only ask and listen: it frames the bytes, sends one question at a
/// time and hands every message to the subscribers. Messages are queued until <see cref="Release"/>, so a push that
/// arrives while the driver is still building its features isn't lost. Whoever disposes it closes the channel.
/// </summary>
public sealed class FrameLink<TMessage>(IRfcommChannel channel, IFrameReader<TMessage> reader, TimeProvider time, string logName) : IAsyncDisposable
    where TMessage : class
{
    private readonly Lock _dispatch = new();
    private readonly Queue<TMessage> _held = new();
    private readonly SemaphoreSlim _askGate = new(1, 1);
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _holding = true;
    private (Func<TMessage, bool> IsReply, TaskCompletionSource<TMessage> Reply)? _waiting;
    private int _disposed;

    public TimeProvider Time => time;

    /// <summary>Every message, replies and pushes alike. Handlers must not throw or block.</summary>
    public event Action<TMessage>? Message;

    /// <summary>Called for each message as it arrives, even while messages are held: the frame it returns is sent back as the answer.</summary>
    public Func<TMessage, byte[]?>? AutoAnswer { get; init; }

    /// <summary>Starts listening; chunks that arrived before this are replayed straight away.</summary>
    public void Attach()
    {
        channel.Closed += OnClosed;
        channel.Received += OnReceived;
        if (channel.IsClosed)
        {
            _closed.TrySetResult();
        }
    }

    /// <summary>Sends a question and returns the first message <paramref name="isReply"/> accepts; null when none comes in time, the write fails or the link closes.</summary>
    public async Task<TMessage?> AskAsync(byte[] frame, Func<TMessage, bool> isReply, TimeSpan timeout, CancellationToken cancellationToken)
    {
        await _askGate.WaitAsync(cancellationToken);
        try
        {
            var reply = new TaskCompletionSource<TMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_dispatch)
            {
                _waiting = (isReply, reply);
            }

            if (_closed.Task.IsCompleted || !await WriteAsync(frame, cancellationToken))
            {
                return null;
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var finished = await Task.WhenAny(reply.Task, _closed.Task, Task.Delay(timeout, time, timeoutCts.Token));
            await timeoutCts.CancelAsync();
            if (finished == reply.Task)
            {
                return await reply.Task;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
        finally
        {
            lock (_dispatch)
            {
                _waiting = null;
            }

            _askGate.Release();
        }
    }

    /// <summary>Sends a message no reply is waited for. False when it couldn't be written.</summary>
    public Task<bool> SendAsync(byte[] frame, CancellationToken cancellationToken) => WriteAsync(frame, cancellationToken);

    /// <summary>Delivers the messages held so far, in order, then delivers directly. Call it once the features have subscribed.</summary>
    public void Release()
    {
        lock (_dispatch)
        {
            _holding = false;
            while (_held.TryDequeue(out var message))
            {
                Message?.Invoke(message);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        channel.Received -= OnReceived;
        channel.Closed -= OnClosed;
        _closed.TrySetResult();
        await channel.DisposeAsync();
    }

    private void OnClosed(object? sender, EventArgs e) => _closed.TrySetResult();

    private void OnReceived(object? sender, ReadOnlyMemory<byte> chunk)
    {
        lock (_dispatch)
        {
            foreach (var message in reader.Feed(chunk.Span))
            {
                if (AutoAnswer?.Invoke(message) is { } answer)
                {
                    _ = WriteAsync(answer, CancellationToken.None);
                }

                if (_waiting is { } waiting && waiting.IsReply(message))
                {
                    waiting.Reply.TrySetResult(message);
                }

                if (_holding)
                {
                    _held.Enqueue(message);
                }
                else
                {
                    Message?.Invoke(message);
                }
            }
        }
    }

    private async Task<bool> WriteAsync(byte[] frame, CancellationToken cancellationToken)
    {
        try
        {
            await _writeGate.WaitAsync(cancellationToken);
            try
            {
                await channel.WriteAsync(frame, cancellationToken);
                return true;
            }
            finally
            {
                _writeGate.Release();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            SamaatLog.Info(logName, "A message couldn't be written", ex);
            return false;
        }
    }
}
