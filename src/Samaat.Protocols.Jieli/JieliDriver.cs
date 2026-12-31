using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Transport;
using Samaat.Core.Diagnostics;

namespace Samaat.Protocols.Jieli;

/// <summary>
/// Jieli RCSP over BLE (service AE00). Gives battery, noise control and EQ presets for models whose
/// catalog entry names this driver. The caller owns the deadline: pass a token that expires when
/// discovery should give up.
/// </summary>
public sealed class JieliDriver(TimeSpan? authStepTimeout = null, TimeSpan? responseTimeout = null) : IEarbudDriver
{
    public const string DriverId = "jieli-rcsp";

    public string Id => DriverId;

    public string DisplayName => "Jieli RCSP";

    public bool ReconnectsItself => true;

    /// <summary>
    /// Returns the battery feature once real data has arrived, plus noise control and EQ when the buds
    /// answered with usable lists. No battery push means no features at all. Never throws.
    /// </summary>
    public async Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            if (context.Transports.Gatt is not { } gatt)
            {
                return Nothing("The earbuds gave no Bluetooth LE connection");
            }

            if ((await gatt.GetServicesAsync(JieliGatt.Service, cancellationToken)).FirstOrDefault() is not { } service)
            {
                return Nothing("The earbuds didn't show their control service");
            }

            var write = (await service.GetCharacteristicsAsync(JieliGatt.Write, cancellationToken)).FirstOrDefault(c => c.CanWrite);
            var notify = (await service.GetCharacteristicsAsync(JieliGatt.Notify, cancellationToken)).FirstOrDefault(c => c.CanNotify);
            if (write is null || notify is null)
            {
                return Nothing("The earbuds' control service was incomplete");
            }

            return await OpenSessionAsync(write, notify, context.Time, cancellationToken);
        }
        catch (Exception ex)
        {
            // Timeouts and Bluetooth errors just mean no driver features.
            SamaatLog.Info("Jieli", "The RCSP session didn't open", ex);
            return [];
        }
    }

    /// <summary>Says why in the log, which is also the device's history.</summary>
    private static IReadOnlyList<IFeature> Nothing(string reason, Exception? error = null)
    {
        SamaatLog.Info("Jieli", reason, error);
        return [];
    }

    private async Task<IReadOnlyList<IFeature>> OpenSessionAsync(
        IGattCharacteristic write,
        IGattCharacteristic notify,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var session = new RcspSession(write, notify, authStepTimeout ?? TimeSpan.FromSeconds(3), responseTimeout);

        // The battery feature listens before the session starts so the push right after auth isn't missed.
        var battery = JieliBatteryFeature.Attach(session, time);
        JieliNoiseControlFeature? noise = null;
        JieliEqualizerFeature? equalizer = null;
        var reason = "The earbuds refused or didn't finish the handshake";
        Exception? error = null;
        try
        {
            if (await session.StartAsync(cancellationToken))
            {
                reason = "The earbuds sent no battery level in time";

                // Noise and EQ reads queue behind each other in the session while the battery push is awaited.
                await Task.WhenAll(
                    battery.FirstReadingAsync(cancellationToken),
                    Task.Run(
                        async () =>
                        {
                            noise = await JieliNoiseControlFeature.CreateAsync(session, cancellationToken);
                            equalizer = await JieliEqualizerFeature.CreateAsync(session, cancellationToken);
                        },
                        CancellationToken.None));
                return [battery, .. new IFeature?[] { noise, equalizer }.OfType<IFeature>()];
            }
        }
        catch (Exception ex)
        {
            // No battery data in time (or a transport error): release everything below.
            error = ex;
        }

        if (noise is not null)
        {
            await noise.DisposeAsync();
        }

        if (equalizer is not null)
        {
            await equalizer.DisposeAsync();
        }

        await battery.DisposeAsync();
        return Nothing(reason, error);
    }
}
