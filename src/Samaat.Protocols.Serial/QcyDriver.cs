// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from https://github.com/allansomensi/qcyx @ e3094f31bec29f6cbd0dc89bfabfe4b150956bd8, docs/protocol, Copyright (c) 2026 Allan Somensi, MIT.
// Ported from https://github.com/GiorgioRafael/OpenQCY-Desktop @ ee7e849f2823e164dcf73726bc6ad700a9ce3281, Protocol/QcyAdvertisement.cs and Protocol/QcyCommands.cs, Copyright (c) 2026 GiorgioRafael, MIT.
// Changes: rewritten in C# for Samaat's drivers; only the battery and the noise mode.

using Samaat.Core.Battery;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Transport;

namespace Samaat.Protocols.Serial;

public sealed record QcyMessage(byte Command, byte[] Payload);

/// <summary><c>FF length</c>, then one or more blocks of <c>command length payload</c>.</summary>
internal sealed class QcyReader : NotificationReader<QcyMessage>
{
    protected override ReadOnlySpan<byte> Start => [0xFF];

    protected override int? LengthOf(ReadOnlySpan<byte> bytes) => bytes.Length < 2 ? null : 2 + bytes[1];

    protected override IEnumerable<QcyMessage> Parse(byte[] frame)
    {
        var messages = new List<QcyMessage>();
        for (var at = 2; at < frame.Length; at += 2 + frame[at + 1])
        {
            if (at + 2 > frame.Length || at + 2 + frame[at + 1] > frame.Length)
            {
                return [];
            }

            messages.Add(new QcyMessage(frame[at], frame[(at + 2)..(at + 2 + frame[at + 1])]));
        }

        return messages;
    }
}

/// <summary>QCY earbuds and headphones: battery per part, and the noise mode on the models whose answer was seen.</summary>
public sealed class QcyDriver : LowEnergyDriver<QcyMessage>
{
    public const string DriverId = "qcy";

    private const ushort Company = 0x521C;
    private const byte Question = 0xFE;
    private const byte Battery = 0x2F;
    private const byte Noise = 0x17;

    private static readonly byte[] AskBattery = Ask(Battery);
    private static readonly NoiseMode[] AllModes = [NoiseMode.Off, NoiseMode.NoiseCancelling, NoiseMode.Transparency];

    // The product ids are the first two bytes of the advert. Every one was read from the real thing by the project the model's catalog file names.
    private static readonly Dictionary<string, Model> Models = new()
    {
        ["qcy.melobuds-pro"] = new([0x4D4A], AllModes, Transparency: [3, 2, 0]),
        ["qcy.melobuds-n70"] = new([0x5D40, 0x5D45], AllModes, Transparency: [3, 1, 4]),
        ["qcy.melobuds-n65"] = new([0x807B], AllModes),
        ["qcy.melobuds-n30"] = new([0x8071], AllModes),

        // It has no transparency: told to switch to it, the earbuds drop the link or turn themselves off.
        ["qcy.ailybuds-pro"] = new([0x4D48, 0x4D4C], [NoiseMode.Off, NoiseMode.NoiseCancelling], Transparency: []),
        ["qcy.h3-pro"] = new([0x4177], AllModes, Headphones: true),
        ["qcy.t13-anc-2"] = new([0x4776], []),
        ["qcy.t18"] = new([0x4A11], []),
    };

    /// <param name="Transparency">
    /// What switches this model to transparency, empty when it has none. Null on models nobody has published a switch
    /// for: the numbers differ from model to model, so their mode is only shown.
    /// </param>
    private sealed record Model(ushort[] Products, NoiseMode[] Modes, bool Headphones = false, byte[]? Transparency = null);

    public static IReadOnlyCollection<string> EntryIds => Models.Keys;

    public override string Id => DriverId;

    public override string DisplayName => "QCY";

    private protected override LowEnergyPorts? PortsFor(string entryId) => Models.TryGetValue(entryId, out var model)
        ? new(Uuid(0xA001), Uuid(0x1001), Uuid(0x1002), (advert, _) => Product(advert) is { } product && model.Products.Contains(product))
        {
            WriteWithoutResponse = true,
            Names = NamesAddress,

            // The level sits in a characteristic of its own; models without that answer the same question as a command.
            Value = new(Uuid(0x0008), AskBattery, value => [0xFF, (byte)(value.Length + 2), Battery, (byte)value.Length, .. value]),
        }
        : null;

    private protected override SerialPlan<QcyMessage>? PlanFor(string entryId)
    {
        if (!Models.TryGetValue(entryId, out var model))
        {
            return null;
        }

        // Noise cancelling and transparency go back to the kind the earbuds were last on. The first is "adaptive".
        byte[] cancelling = [1, 5, 0];
        var transparency = model.Transparency;
        NoiseMode? Remember(QcyMessage m)
        {
            var mode = ReadNoise(m);
            cancelling = mode == NoiseMode.NoiseCancelling ? m.Payload : cancelling;
            transparency = mode == NoiseMode.Transparency && transparency is { Length: > 0 } ? m.Payload : transparency;
            return mode;
        }

        return new([], () => new QcyReader(), [new(AskBattery, m => m is { Command: Battery, Payload.Length: >= 3 })], (m, now) => ReadBattery(m, now, model.Headphones))
        {
            NoiseQuestions = model.Modes.Length == 0 ? [] : [new(Ask(Noise), m => ReadNoise(m) is not null)],
            Noise = Remember,
            NoiseModes = model.Modes,

            // The earbuds repeat the command at once and switch two to seven seconds later.
            SetNoise = model.Transparency is null ? null : mode =>
            [
                new([0xFF, 0x05, Noise, 0x03, .. mode switch { NoiseMode.NoiseCancelling => cancelling, NoiseMode.Transparency => transparency!, _ => (byte[])[2, 0, 0] }]),
            ],
            NoiseWaits = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)],
        };
    }

    private static Guid Uuid(ushort number) => BluetoothUuid.FromShort(number);

    private static byte[] Ask(byte command) => [0xFF, 0x03, Question, 0x01, command];

    private static ushort? Product(LowEnergyAdvert advert) =>
        advert.Manufacturer.TryGetValue(Company, out var data) && data.Length >= 8 ? (ushort)((data[0] << 8) | data[1]) : null;

    /// <summary>The advert can carry the pair's two addresses, each with its bytes shuffled.</summary>
    private static bool NamesAddress(LowEnergyAdvert advert, ulong paired)
    {
        var data = advert.Manufacturer[Company];
        ulong At(int i) => ((ulong)data[i + 1] << 40) | ((ulong)data[i] << 32) | ((ulong)data[i + 2] << 24)
            | ((ulong)data[i + 5] << 16) | ((ulong)data[i + 4] << 8) | data[i + 3];

        return (data.Length >= 17 && At(11) == paired) || (data.Length >= 24 && At(18) == paired);
    }

    // 0 means the part isn't there or doesn't tell: the MeloBuds Pro always says 0 for its case.
    private static IReadOnlyList<BatteryReading>? ReadBattery(QcyMessage message, DateTimeOffset now, bool headphones)
    {
        if (message is not { Command: Battery, Payload: [var left, var right, var box, ..] })
        {
            return null;
        }

        BatteryReading Part(BatteryComponent part, byte raw) => Levels.Packed(part, (raw & 0x7F) == 0 ? (byte)0xFF : raw, now);
        return headphones
            ? [Part(BatteryComponent.Combined, left)]
            : [Part(BatteryComponent.Left, left), Part(BatteryComponent.Right, right), Part(BatteryComponent.Case, box)];
    }

    private static NoiseMode? ReadNoise(QcyMessage message) => message is { Command: Noise, Payload: [var mode, _, _] }
        ? mode switch
        {
            1 => NoiseMode.NoiseCancelling,
            2 => NoiseMode.Off,
            3 => NoiseMode.Transparency,
            _ => null,
        }
        : null;
}
