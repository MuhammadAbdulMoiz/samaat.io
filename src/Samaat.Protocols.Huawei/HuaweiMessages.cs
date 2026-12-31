// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/melianmiko/OpenFreebuds @ d362277b14e5be3cebcf654e2d97cd1855717f55, openfreebuds/driver/huawei/handler/battery.py, handler/anc.py and constants/spp_commands.py, Copyright (c) melianmiko and contributors, GPL-3.0.
// Ported from https://github.com/TheLastGimbus/FreeBuddy @ 9f6d2069a37a6142bb5655541417fe7434278587, lib/headphones/huawei/freebuds4i/freebuds4i_impl.dart (which byte is the left bud, the right bud and the case, and that 0 means not known), Copyright (c) TheLastGimbus and contributors, Apache-2.0.
// Changes: rewritten in C# onto Samaat.Transport (IRfcommChannel) and Samaat.Core features; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Huawei;

/// <summary>The commands Samaat uses. All of them ask or listen, except the one that changes the noise mode.</summary>
internal static class HuaweiCommands
{
    public const ushort Battery = 0x0108;
    public const ushort BatteryPush = 0x0127;
    public const ushort NoiseMode = 0x2B2A;

    public const ushort SetNoiseMode = 0x2B04;

    /// <summary>Older models say with this that the mode was changed on the earbuds, without the new mode.</summary>
    public const ushort NoiseChanged = 0x2B03;

    public static byte[] ReadBattery => HuaweiFrame.Read(Battery, 1, 2, 3);

    public static byte[] ReadNoiseMode => HuaweiFrame.Read(NoiseMode, 1, 2);

    /// <summary>The strength is the one that belongs to the mode; what stands for "as it was" depends on the model.</summary>
    public static byte[] ChangeNoiseMode(NoiseMode mode, byte strength) => HuaweiFrame.Change(
        SetNoiseMode,
        1,
        (byte)(mode switch { Core.NoiseControl.NoiseMode.NoiseCancelling => 1, Core.NoiseControl.NoiseMode.Transparency => 2, _ => 0 }),
        strength);
}

/// <summary>Reads the messages. Everything returns null for a message it doesn't recognise.</summary>
internal static class HuaweiMessages
{
    private const byte OneLevel = 1;
    private const byte Levels = 2;
    private const byte Charging = 3;

    /// <summary>Left, right and case, or one level for a neckband. Level 0 means the part isn't reporting (a closed case, a bud inside it).</summary>
    public static IReadOnlyList<BatteryReading>? Battery(HuaweiMessage message, bool single, DateTimeOffset now)
    {
        if (message.Command is not (HuaweiCommands.Battery or HuaweiCommands.BatteryPush))
        {
            return null;
        }

        var charging = message[Charging];
        if (single)
        {
            return message[OneLevel] is [var level] ? [Reading(BatteryComponent.Combined, level, charging, 0, now)] : null;
        }

        return message[Levels] is [var left, var right, var box]
            ?
            [
                Reading(BatteryComponent.Left, left, charging, 0, now, isAlone: IsLevel(right)),
                Reading(BatteryComponent.Right, right, charging, 1, now, isAlone: IsLevel(left)),
                Reading(BatteryComponent.Case, box, charging, 2, now),
            ]
            : null;
    }

    /// <summary>The mode in a noise message: a strength, then 0 off, 1 noise cancelling, 2 transparency.</summary>
    public static NoiseMode? Noise(HuaweiMessage message) =>
        message.Command != HuaweiCommands.NoiseMode || message[1] is not [_, var mode]
            ? null
            : mode switch
            {
                0 => NoiseMode.Off,
                1 => NoiseMode.NoiseCancelling,
                2 => NoiseMode.Transparency,
                _ => null,
            };

    /// <summary>The strength in a noise message, in the mode it belongs to.</summary>
    public static byte? Strength(HuaweiMessage message) => message.Command == HuaweiCommands.NoiseMode && message[1] is [var strength, _] ? strength : null;

    /// <summary>The answer to a change: parameter 2 is 0 when it worked. Older models leave it out, so only another value is a no.</summary>
    public static bool Refuses(HuaweiMessage message) => message[2] is [not 0x00, ..];

    public static bool SaysNoiseChanged(HuaweiMessage message) =>
        message.Command == HuaweiCommands.NoiseChanged && message[1] is [<= 2];

    private static bool IsLevel(byte level) => level is > 0 and <= 100;

    /// <summary>0 is a part that isn't reporting: a bud, when <paramref name="isAlone"/> says that the other one does, isn't connected.</summary>
    private static BatteryReading Reading(BatteryComponent component, byte level, ReadOnlySpan<byte> charging, int index, DateTimeOffset now, bool isAlone = false)
    {
        if (!IsLevel(level))
        {
            return new BatteryReading(component, null, now, ChargingState.Unknown, isAlone && level == 0 ? BudStatus.Disconnected : BudStatus.Unknown);
        }

        var state = index >= charging.Length ? ChargingState.Unknown : charging[index] switch
        {
            0 => ChargingState.NotCharging,
            1 => ChargingState.Charging,
            _ => ChargingState.Unknown,
        };
        return new BatteryReading(component, level, now, state);
    }
}
