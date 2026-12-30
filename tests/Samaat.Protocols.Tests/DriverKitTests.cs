using Microsoft.Extensions.Time.Testing;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Drivers;
using Samaat.Transport;

namespace Samaat.Protocols.Tests;

/// <summary>The parts the read-only drivers share: the link, the two reported features, and the second try. Every byte here is SYNTHETIC.</summary>
public sealed class DriverKitTests
{
    private sealed record Message(byte Value);

    /// <summary>One byte is one message.</summary>
    private sealed class ByteReader : IFrameReader<Message>
    {
        public IReadOnlyList<Message> Feed(ReadOnlySpan<byte> chunk) => [.. chunk.ToArray().Select(b => new Message(b))];
    }

    private static FrameLink<Message> Link(FakeRfcommChannel channel, TimeProvider? time = null)
    {
        var link = new FrameLink<Message>(channel, new ByteReader(), time ?? new FakeTimeProvider(), "Test");
        link.Attach();
        return link;
    }

    private static Task<Message?> Ask(FrameLink<Message> link, byte reply, CancellationToken cancellationToken = default) =>
        link.AskAsync([0x01], m => m.Value == reply, TimeSpan.FromSeconds(1), cancellationToken);

    [Fact]
    public async Task Ask_SkipsOtherMessages_AndReturnsItsReply()
    {
        await using var link = Link(new FakeRfcommChannel { Respond = _ => [[7, 9], [2]] });

        Assert.Equal((byte)2, (await Ask(link, reply: 2))!.Value);
    }

    [Fact]
    public async Task Ask_ReturnsNull_OnSilence_AFailedWrite_AndAClosedLink()
    {
        var time = new FakeTimeProvider();
        await using var silent = Link(new FakeRfcommChannel(), time);
        var asking = Ask(silent, reply: 2);
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.Null(await asking);

        await using var broken = Link(new FakeRfcommChannel { WriteFails = new IOException("gone") });
        Assert.Null(await Ask(broken, reply: 2));

        var closing = new FakeRfcommChannel();
        await using var closed = Link(closing);
        var waiting = Ask(closed, reply: 2);
        closing.Close();
        Assert.Null(await waiting.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Null(await Ask(closed, reply: 2));
        Assert.Single(closing.Written);
    }

    [Fact]
    public async Task Ask_Cancelled_Throws_AndTheNextQuestionStillWorks()
    {
        var channel = new FakeRfcommChannel();
        await using var link = Link(channel);
        using var cts = new CancellationTokenSource();
        var asking = Ask(link, reply: 2, cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => asking);

        channel.Respond = _ => [[2]];
        Assert.NotNull(await Ask(link, reply: 2));
    }

    [Fact]
    public async Task Questions_GoOutOneAtATime()
    {
        var channel = new FakeRfcommChannel();
        await using var link = Link(channel);

        var first = Ask(link, reply: 2);
        var second = Ask(link, reply: 3);
        Assert.Single(channel.Written);

        channel.Emit([2]);
        Assert.NotNull(await first);
        for (var i = 0; i < 200 && channel.Writes < 2; i++)
        {
            await Task.Delay(5);
        }

        channel.Emit([3]);
        Assert.NotNull(await second);
    }

    [Fact]
    public async Task MessagesAreHeldUntilRelease_ThenDeliveredInOrder()
    {
        var channel = new FakeRfcommChannel();
        await using var link = Link(channel);
        channel.Emit([1, 2]);
        var seen = new List<byte>();
        link.Message += m => seen.Add(m.Value);

        channel.Emit([3]);
        Assert.Empty(seen);
        link.Release();
        channel.Emit([4]);

        Assert.Equal(new byte[] { 1, 2, 3, 4 }, seen);
    }

    [Fact]
    public async Task Dispose_ClosesTheChannelOnce_AndStopsListening()
    {
        var channel = new FakeRfcommChannel();
        var link = Link(channel);
        link.Release();
        var seen = 0;
        link.Message += _ => seen++;

        await link.DisposeAsync();
        await link.DisposeAsync();
        channel.Emit([1]);

        Assert.True(channel.Disposed);
        Assert.Equal(0, seen);
    }

    [Fact]
    public async Task ReportedBattery_KeepsWhatAReportLeavesOut_AndIgnoresUnknownParts()
    {
        var closed = 0;
        var now = DateTimeOffset.UnixEpoch;
        var battery = new ReportedBattery(
            [BatteryComponent.Left, BatteryComponent.Right],
            [new(BatteryComponent.Left, 50, now), new(BatteryComponent.Right, 60, now)],
            _ => Task.CompletedTask,
            () =>
            {
                closed++;
                return ValueTask.CompletedTask;
            });
        var changes = 0;
        battery.Changed += (_, _) => changes++;

        battery.Report([new(BatteryComponent.Left, 40, now)]);
        battery.Report([new(BatteryComponent.Case, 90, now)]);

        Assert.Equal((40, 60, null), (battery.Current.Get(BatteryComponent.Left)?.Percent, battery.Current.Get(BatteryComponent.Right)?.Percent, battery.Current.Get(BatteryComponent.Case)?.Percent));
        Assert.Equal(1, changes);

        await battery.DisposeAsync();
        await battery.DisposeAsync();
        Assert.Equal(1, closed);
    }

    [Fact]
    public async Task ReportedNoiseMode_TellsOnlyRealChanges_AndRefusesEverySetter()
    {
        var noise = new ReportedNoiseMode([NoiseMode.Off, NoiseMode.NoiseCancelling], NoiseMode.Off, "Not yet.");
        var changes = new List<NoiseMode>();
        noise.Changed += (_, s) => changes.Add(s.Mode);

        noise.Report(NoiseMode.Off);
        noise.Report(NoiseMode.Transparency);
        noise.Report(NoiseMode.NoiseCancelling);

        Assert.Equal([NoiseMode.NoiseCancelling], changes);
        CommandResult[] results =
        [
            await noise.SetModeAsync(NoiseMode.Off), await noise.SetModeAsync(NoiseMode.Transparency), await noise.SetAncLevelAsync(1),
            await noise.SetAmbientLevelAsync(1), await noise.SetWindReductionAsync(true), await noise.SetConversationAwarenessAsync(true),
        ];
        Assert.All(results, r => Assert.NotEqual(CommandStatus.Confirmed, r.Status));
        Assert.Equal(NoiseMode.NoiseCancelling, noise.Current.Mode);
    }

    // ---- the second try ----

    private sealed class ScriptedDriver(string id, Func<CancellationToken, Task<IReadOnlyList<IFeature>>> open) : IEarbudDriver
    {
        public int Opens { get; private set; }

        public string Id => id;

        public string DisplayName => id;

        public Task<IReadOnlyList<IFeature>> OpenAsync(DriverContext context, CancellationToken cancellationToken = default)
        {
            Opens++;
            return open(cancellationToken);
        }
    }

    private static readonly IReadOnlyList<IFeature> Something = [new ReportedNoiseMode([NoiseMode.Off], NoiseMode.Off, "")];

    private static ScriptedDriver Gives(string id, IReadOnlyList<IFeature> features) => new(id, _ => Task.FromResult(features));

    private static DriverContext Context(TimeProvider time) => new(
        new DeviceSignals("x"),
        new CatalogEntry("x.y", "X", "X", "own", new DeviceMatch(), false, [], new HashSet<FeatureId>()),
        new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(null)),
        time);

    [Fact]
    public async Task Fallback_IsUsedOnlyWhenTheModelsOwnDriverGivesNothing()
    {
        var spare = Gives("spare", Something);
        var working = new DriverWithFallback(Gives("own", Something), spare);
        Assert.Same(Something, await working.OpenAsync(Context(new FakeTimeProvider())));
        Assert.Equal(("own", 0), (working.Id, spare.Opens));

        var empty = new DriverWithFallback(Gives("own", []), spare);
        Assert.Same(Something, await empty.OpenAsync(Context(new FakeTimeProvider())));
        Assert.Equal(("spare", 1), (empty.Id, spare.Opens));
    }

    [Fact]
    public async Task Fallback_GetsItsTurn_WhenTheModelsOwnDriverHangs()
    {
        var time = new FakeTimeProvider();
        var hanging = new ScriptedDriver("own", async ct =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return [];
        });
        var opening = new DriverWithFallback(hanging, Gives("spare", Something)).OpenAsync(Context(time));

        time.Advance(TimeSpan.FromSeconds(6));

        Assert.Same(Something, await opening.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Fallback_DoesNotSwallowTheCallersOwnCancel()
    {
        var spare = Gives("spare", Something);
        var hanging = new ScriptedDriver("own", async ct =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return [];
        });
        using var cts = new CancellationTokenSource();
        var opening = new DriverWithFallback(hanging, spare).OpenAsync(Context(new FakeTimeProvider()), cts.Token);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => opening);
        Assert.Equal(0, spare.Opens);
    }

    [Fact]
    public void Registry_AddsTheSecondTry_OnlyForAnUnverifiedModelWhoseSignalsMatchAnotherProtocol()
    {
        var registry = BuiltInDrivers.CreateRegistry(Path.Combine(RepoRoot(), "devices"));
        var fastPair = new HashSet<Guid> { Guid.Parse("df21fe2c-2515-4fdb-8886-f12c4d67927c") };

        Assert.IsType<DriverWithFallback>(registry.Resolve(new DeviceSignals("MOMENTUM 4", ServiceUuids: fastPair)).Driver);
        Assert.IsNotType<DriverWithFallback>(registry.Resolve(new DeviceSignals("MOMENTUM 4")).Driver);
        Assert.IsNotType<DriverWithFallback>(registry.Resolve(new DeviceSignals("Nobody's buds", ServiceUuids: fastPair)).Driver);
    }

    /// <summary>
    /// Every model's driver against earbuds that answer nonsense: random bytes, its own question sent back, and that
    /// question with one byte changed. It must finish, never throw, and never show a level outside 0 to 100.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task EveryModel_SurvivesNonsense(int seed)
    {
        var registry = BuiltInDrivers.CreateRegistry(Path.Combine(RepoRoot(), "devices"));
        var random = new Random(seed);
        byte[] Nonsense(byte[] asked)
        {
            switch (random.Next(3))
            {
                case 0:
                    var noise = new byte[random.Next(0, 80)];
                    random.NextBytes(noise);
                    return noise;
                case 1:
                    return asked;
                default:
                    var changed = asked.ToArray();
                    if (changed.Length > 0)
                    {
                        changed[random.Next(changed.Length)] = (byte)random.Next(256);
                    }

                    return changed;
            }
        }

        foreach (var entry in registry.Catalog.Entries)
        {
            if (registry.Drivers.FirstOrDefault(d => d.Id == entry.Driver) is not { ReconnectsItself: false } driver)
            {
                continue;
            }

            var channel = new FakeRfcommChannel();
            channel.Respond = asked => channel.Writes > 60 ? [] : [Nonsense(asked)];
            var time = new FakeTimeProvider();
            var context = new DriverContext(new DeviceSignals("x"), entry, new FakeRfcommTransports((_, _) => Task.FromResult<IRfcommChannel?>(channel)), time);
            var opening = driver.OpenAsync(context);
            for (var i = 0; i < 3000 && !opening.IsCompleted; i++)
            {
                time.Advance(TimeSpan.FromMilliseconds(500));
                await Task.Yield();
                if (i > 500)
                {
                    await Task.Delay(1);
                }
            }

            Assert.True(opening.IsCompletedSuccessfully, $"{entry.Id} with seed {seed}: {opening.Status} {opening.Exception?.InnerException}");
            foreach (var battery in (await opening).OfType<IBatteryFeature>())
            {
                for (var i = 0; i < 20; i++)
                {
                    channel.Emit(Nonsense([.. channel.Written[^1]]));
                }

                Assert.All(battery.Components, c => Assert.InRange(battery.Current.Get(c)?.Percent ?? 0, 0, 100));
            }
        }
    }

    /// <summary>The names must be unambiguous: two files that match one name would leave the choice to the file order.</summary>
    [Fact]
    public void EveryModelIsReachable_AndEveryIdIsUnique()
    {
        var catalog = DeviceCatalog.FromDirectory(Path.Combine(RepoRoot(), "devices"));

        Assert.Empty(catalog.Errors);
        Assert.Equal(catalog.Entries.Count, catalog.Entries.Select(e => e.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var names = catalog.Entries.Where(e => !e.Generic && e.Match is { NamePattern: not null, VendorId: null, ServiceUuid: null }).ToList();
        foreach (var entry in names)
        {
            foreach (var spoken in new[] { entry.DisplayName, $"{entry.Manufacturer} {entry.DisplayName}" })
            {
                var matches = names.Where(e => e.Match.Score(new DeviceSignals(spoken)) is not null).Select(e => e.Id).ToList();
                Assert.True(matches.Count == 0 || matches.SequenceEqual([entry.Id]), $"\"{spoken}\" matches {string.Join(", ", matches)}");
            }
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Samaat.slnx")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }
}
