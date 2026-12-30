// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/AmitRajput-Dev/SonyBridge @ d4d1cdb9e6dedaefba0db904a2038a6c0e302a76, Client/CommandSerializer.cpp and Client/Headphones.cpp (setChanges), MIT.
// Changes: rewritten in C#; the mode is one value, and the settings that go with it are the ones the headset reported.

using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Sony;

/// <summary>The command that changes the noise mode, in both protocols. Everything but the mode goes back as the headset last reported it.</summary>
internal static class SonyNoiseCommand
{
    public const byte CommandType = 0x68;

    /// <summary>The message type v2 headsets take the command in. Some newer ones report their mode in another type, which nobody has written to.</summary>
    public const byte TypeV2 = 0x17;

    private const byte DefaultAmbientLevel = 10;
    private const byte HighestAmbientLevel = 20;

    /// <summary>
    /// v1: <c>68 02 effect ncType nc asmType voice level</c>. The effect is 11 for on; nc is 2 on headsets that count
    /// two microphones (type 2), else 1, and 0 while the ambient sound comes in; the level is 0 unless it does.
    /// </summary>
    public static byte[] V1(NoiseMode mode, SonyNoiseReport last)
    {
        const byte on = 0x11;
        const byte twoMicrophones = 0x02;
        var ambient = mode == NoiseMode.Transparency;
        var cancelling = mode != NoiseMode.NoiseCancelling ? (byte)0 : last.CancellingType == twoMicrophones ? (byte)2 : (byte)1;
        return [CommandType, 0x02, mode == NoiseMode.Off ? (byte)0 : on, last.CancellingType, cancelling, last.AmbientType, last.Voice, ambient ? Level(last) : (byte)0];
    }

    /// <summary>v2: <c>68 17 01 on ambient voice level</c>, where the level is never 0.</summary>
    public static byte[] V2(NoiseMode mode, SonyNoiseReport last) =>
        [CommandType, TypeV2, 0x01, mode == NoiseMode.Off ? (byte)0 : (byte)1, mode == NoiseMode.Transparency ? (byte)1 : (byte)0, last.Voice, Level(last)];

    private static byte Level(SonyNoiseReport last) => last.AmbientLevel is >= 1 and <= HighestAmbientLevel ? last.AmbientLevel : DefaultAmbientLevel;
}
