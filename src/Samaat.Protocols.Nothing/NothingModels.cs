// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/maniacx/BudsLink @ 663e7d1428be3d7daaa96fd602c6c38a269cc2eb, src/lib/devices/nothingBuds/{nothingBudsSocket.js,nothingBudsConfig.js,deviceConfigs/*.js}, GPL-3.0 (BudsLink credits radiance-project/ear-web).
// Ported from https://github.com/Omega-Destroyer/PairFree @ 67877f47ebce79ce2893799384f36ee48eb0e36e, data/nothing/reports/*.txt (which record of the noise reply is the current mode, and the ids B195 and B201), GPL-3.0.
// Changes: rewritten in C# onto Samaat.Transport and Samaat.Core; ANC read offset and noise-cancelling byte corrected from Samaat's own CMF Buds captures (docs/hardware-tests/2026-11-06-cmf-buds.md).

using Samaat.Core.Capabilities;
using Samaat.Core.Equalizer;
using Samaat.Core.NoiseControl;

namespace Samaat.Protocols.Nothing;

/// <summary>
/// What differs between Nothing/CMF models: the noise modes and the EQ presets, as the buds number them, which command
/// reads the preset, and whether it has one battery. Only a <see cref="Verified"/> model, one checked on hardware, takes another EQ preset.
/// </summary>
internal sealed record NothingModel(string Name, IReadOnlyList<NoiseMode> NoiseModes, IReadOnlyList<EqPreset> Presets, ushort EqRead, bool Single = false, bool Verified = false)
{
    public Verification Verification => Verified ? Verification.Verified : Verification.Unverified;

    public string ReadOnlyMessage => Verified ? NothingDriver.ReadOnlyMessage : NothingDriver.UntriedMessage;
}

/// <summary>
/// The model table, keyed by the model id the buds report for C01C (u16 LE). Ids are BudsLink's, except B195 and B201,
/// which owners' device reports to PairFree name.
/// </summary>
internal static class NothingModels
{
    /// <summary>CMF Buds, model id bytes <c>68 B1</c>.</summary>
    public const ushort CmfBuds = 0xB168;

    private static readonly NoiseMode[] AllModes = [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency];

    private static readonly EqPreset[] CmfPresets =
    [
        new(0, "Balanced"), new(1, "Rock"), new(2, "Electronic"), new(3, "Pop"),
        new(4, "Enhance vocals"), new(5, "Classical"), new(6, "Custom"),
    ];

    private static readonly EqPreset[] OwnPresets =
        [new(0, "Balanced"), new(1, "Voice"), new(2, "More treble"), new(3, "More bass"), new(5, "Custom"), new(6, "Advanced")];

    private static readonly Dictionary<ushort, NothingModel> Table = new()
    {
        [CmfBuds] = new NothingModel("CMF Buds", AllModes, CmfPresets, NothingCommands.EqRead, Verified: true),
        [0xB163] = Own("CMF Buds Pro"),
        [0xB179] = Cmf("CMF Buds 2"),
        [0xB185] = Cmf("CMF Buds 2a"),
        [0xB184] = Cmf("CMF Buds 2 Plus"),
        [0xB193] = Cmf("CMF Buds Neo"),
        [0xB172] = Cmf("CMF Buds Pro 2"),
        [0xB187] = Cmf("CMF Buds Pro 2"),
        [0xB195] = Cmf("CMF Buds Pro 2"),
        [0xB175] = Own("CMF Headphone Pro", single: true),
        [0xB164] = Own("CMF Neckband Pro", single: true),
        [0xB181] = Own("Nothing Ear (1)"),
        [0xB155] = Own("Nothing Ear (2)"),
        [0xB157] = Own("Nothing Ear (stick)", noise: false),
        [0xB171] = Own("Nothing Ear"),
        [0xB162] = Own("Nothing Ear (a)"),
        [0xB183] = Own("Nothing Ear (a)"),
        [0xB174] = Own("Nothing Ear (open)", noise: false),
        [0xB173] = Own("Nothing Ear (3)"),
        [0xB201] = Own("Nothing Ear (3)"),
        [0xB190] = Own("Nothing Ear (3a)"),
        [0xB170] = Own("Nothing Headphone (1)", single: true),
        [0xB186] = Own("Nothing Headphone (a)", single: true),
        [0xB198] = Own("Nothing Headphone (a)", single: true),
    };

    public static IEnumerable<NothingModel> All => Table.Values;

    public static bool TryGet(ushort modelId, out NothingModel model) => Table.TryGetValue(modelId, out model!);

    private static NothingModel Cmf(string name) => new(name, AllModes, CmfPresets, NothingCommands.EqRead);

    private static NothingModel Own(string name, bool single = false, bool noise = true) =>
        new(name, noise ? AllModes : [], OwnPresets, NothingCommands.NothingEqRead, single);
}

/// <summary>The noise-control bytes: 05 off, 07 transparency, 01/02/03 noise cancelling high/mid/low. 04, adaptive noise cancelling on other models, is ignored by CMF Buds and never sent.</summary>
internal static class NothingAnc
{
    public const byte Off = 0x05;
    public const byte Transparency = 0x07;
    public const byte DefaultNoiseCancelling = 0x01;

    public static bool IsNoiseCancelling(byte raw) => raw is >= 1 and <= 3;

    public const byte Adaptive = 0x04;

    public static NoiseMode? ModeOf(NothingModel model, byte raw) => raw switch
    {
        Adaptive when !model.Verified => NoiseMode.NoiseCancelling,
        Off => NoiseMode.Off,
        Transparency => NoiseMode.Transparency,
        _ when IsNoiseCancelling(raw) => NoiseMode.NoiseCancelling,
        _ => null,
    };

    /// <summary>
    /// The current mode's byte in a 401E reply or an E003 push, null for other messages. Both are lists of three bytes, a
    /// kind, a mode and 00: kind 1 is the current mode, kind 2 the strength used last. CMF Buds send kind 2 first, others kind 1.
    /// </summary>
    public static byte? RawOf(NothingMessage message)
    {
        const byte current = 1;
        if (message.Command is not (NothingCommands.AncReply or NothingCommands.AncPush))
        {
            return null;
        }

        for (var i = 0; i + 1 < message.Payload.Length; i += 3)
        {
            if (message.Payload[i] == current)
            {
                return message.Payload[i + 1];
            }
        }

        return null;
    }
}
