using System.Globalization;
using Samaat.Core.Battery;
using Samaat.Core.Connections;
using Samaat.Core.Devices;
using Samaat.Core.Equalizer;
using Samaat.Core.NoiseControl;

namespace Samaat.Core.Diagnostics;

/// <summary>One plain sentence for a device's history about what opening its driver produced.</summary>
public static class DriverOutcome
{
    public static string Describe(string driver, IReadOnlyList<IFeature> features, TimeSpan elapsed)
    {
        var took = Seconds(elapsed);
        var names = features.Select(Name).OfType<string>().Distinct().ToList();
        return names.Count == 0
            ? $"The {driver} driver gave nothing ({took})"
            : $"The {driver} driver opened: {string.Join(", ", names)} ({took})";
    }

    internal static string Seconds(TimeSpan elapsed) => $"{elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s";

    private static string? Name(IFeature feature) => feature switch
    {
        IBatteryFeature => "battery",
        INoiseControlFeature => "noise control",
        IEqualizerFeature => "equalizer",
        IMultipointFeature => "connections",
        IDeviceInfoFeature => "device info",
        _ => null,
    };
}
