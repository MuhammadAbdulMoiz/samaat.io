using Samaat.Core.Commands;

namespace Samaat.Core.NoiseControl;

/// <summary>
/// Changes the noise mode of real earbuds and believes only what they say afterwards. <paramref name="send"/> writes
/// the command and returns a result only when the earbuds refused it or it couldn't be written, null otherwise: a
/// missing or unclear acknowledgement decides nothing. <paramref name="read"/> then asks for the mode, a few times,
/// because some earbuds still tell the old one right after a change.
/// </summary>
public sealed class NoiseSwitch(
    Func<NoiseMode, CancellationToken, Task<CommandResult?>> send,
    Func<CancellationToken, Task<NoiseMode?>> read,
    TimeProvider time)
{
    // One change at a time, so an answer can't be taken for the next one's.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public static IReadOnlyList<TimeSpan> UsualWaits { get; } = [TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(1000)];

    /// <summary>How long to wait before each time the mode is asked for.</summary>
    public IReadOnlyList<TimeSpan> Waits { get; init; } = UsualWaits;

    /// <summary>How long all of that may take, answers included, before the caller gives up.</summary>
    public TimeSpan Timeout => Waits.Aggregate(TimeSpan.FromSeconds(4), (sum, wait) => sum + wait);

    /// <summary>Confirmed when the earbuds report the mode, Rejected when they refuse or stay on another one, TimedOut when they never tell.</summary>
    public async Task<CommandResult> ToAsync(NoiseMode mode, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var refusal = await send(mode, cancellationToken);
            if (refusal?.Status == CommandStatus.Failed)
            {
                // The link is gone, so there is nobody to ask.
                return refusal;
            }

            NoiseMode? reported = null;
            foreach (var wait in Waits)
            {
                await Task.Delay(wait, time, cancellationToken);
                reported = await read(cancellationToken) ?? reported;
                if (reported == mode)
                {
                    return CommandResult.Confirmed;
                }

                if (refusal is not null)
                {
                    // Asked once more all the same, so what is shown is what they are doing.
                    return refusal;
                }
            }

            return reported is { } other
                ? CommandResult.Rejected($"The earbuds didn't take the change. {(other == NoiseMode.Off ? "Noise control is off" : $"{NoiseControlPresentation.Label(other)} is on")}.")
                : new CommandResult(CommandStatus.TimedOut);
        }
        finally
        {
            _gate.Release();
        }
    }
}
