namespace Samaat.Core.Devices;

/// <summary>What a Bluetooth name says about the device's shape, for the devices that don't report a left and right bud.</summary>
public static class DeviceNames
{
    // shortcut: name keywords decide the form factor; add a formFactor field to device profiles when a model is misdrawn.
    // "wf-" is Sony's in-ear range (its headsets are "wh-"); "ear (" is Nothing Ear (1), (2) and (a).
    private static readonly string[] Earbuds = ["bud", "pods", "earphone", "tws", "true wireless", "in-ear", "airdopes", "wf-", "nothing ear", "ear ("];

    // Over-ear headsets whose names hold an earbud word.
    private static readonly string[] Headsets = ["pods max"];

    public static bool LooksLikeEarbuds(string name) =>
        Earbuds.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase))
        && !Headsets.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase));
}
