using Samaat.Core.Devices;
using Samaat.Core.Diagnostics;

namespace Samaat.Core.Drivers;

/// <summary>
/// A model's own driver, with the protocol driver its signals also match (Fast Pair, Jieli) as the second try. Without
/// it, naming a model would take away the battery its earbuds already had through the generic entry whenever the
/// model's own link doesn't open. One instance belongs to one device: it remembers which driver the device ended up with.
/// </summary>
public sealed class DriverWithFallback(IEarbudDriver own, IEarbudDriver fallback, TimeSpan? ownBudget = null) : IEarbudDriver
{
    // The platform gives a device 8 s in all; this leaves the fallback enough for its first battery push.
    private static readonly TimeSpan DefaultOwnBudget = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FallbackShare = TimeSpan.FromSeconds(3);
    private bool _fellBack;

    public string Id => Active.Id;

    private IEarbudDriver Active => _fellBack ? fallback : own;

    public string DisplayName => Active.DisplayName;

    public bool ReconnectsItself => Active.ReconnectsItself;

    /// <summary>A model's own driver that needs longer keeps all of its time, and the fallback still gets its share.</summary>
    public TimeSpan? OpenBudget => own.OpenBudget + FallbackShare;

    public async Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
    {
        _fellBack = false;
        using (var budget = new CancellationTokenSource(ownBudget ?? own.OpenBudget ?? DefaultOwnBudget, context.Time))
        using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, budget.Token))
        {
            try
            {
                var features = await own.OpenAsync(context, linked.Token);
                if (features.Count > 0)
                {
                    return features;
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Its share of the time ran out; the fallback gets the rest.
                SamaatLog.Info(own.DisplayName, "The earbuds didn't answer in time");
            }
        }

        var second = await fallback.OpenAsync(context, cancellationToken);
        _fellBack = second.Count > 0;
        return second;
    }
}
