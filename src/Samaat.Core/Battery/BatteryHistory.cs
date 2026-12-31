using System.Text.Json;
using Samaat.Core.Diagnostics;
using Samaat.Core.Settings;

namespace Samaat.Core.Battery;

/// <summary>One level Samaat saw, and when.</summary>
public readonly record struct BatterySample(DateTimeOffset At, int Percent, bool IsCharging);

/// <summary>
/// The levels Samaat saw during the last day, per device, so the battery can be drawn over time. Only what was really
/// seen is kept: a time without readings stays a gap. Saved beside the settings; nothing here throws. UI thread only.
/// </summary>
public sealed class BatteryHistory(string? path, TimeProvider? time = null)
{
    public static readonly TimeSpan Kept = TimeSpan.FromHours(24);

    /// <summary>Readings further apart than this weren't one watched stretch: the app was closed or the earbuds away.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromMinutes(5);

    /// <summary>A guess needs this much falling battery first; less swings wildly from one percent to the next.</summary>
    public static readonly TimeSpan MinimumWatched = TimeSpan.FromMinutes(20);

    public const int MinimumDrop = 3;

    private static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LongestGuess = TimeSpan.FromHours(48);
    private const int MostSamples = 2000;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Dictionary<string, List<BatterySample>> _samples = Read(path, (time ?? TimeProvider.System).GetUtcNow());
    private DateTimeOffset _saved;
    private bool _changed;

    public IReadOnlyList<BatterySample> For(string deviceId) =>
        _samples.TryGetValue(deviceId, out var samples) ? samples : [];

    /// <summary>Notes the level right now. An unchanged level mostly moves the end of its flat stretch along, but never
    /// leaves more than <see cref="Gap"/> between two readings: a slow battery would look like one nobody watched.</summary>
    public void Add(string deviceId, int percent, bool isCharging)
    {
        var now = _time.GetUtcNow();
        var samples = _samples.TryGetValue(deviceId, out var known) ? known : _samples[deviceId] = [];
        if (samples.Count > 0 && samples[^1].At > now)
        {
            samples.Clear(); // the clock was set back: the old times mean nothing now
        }

        var sample = new BatterySample(now, percent, isCharging);
        if (samples.Count > 1 && Same(samples[^1], sample) && Same(samples[^2], sample) && now - samples[^2].At <= Gap)
        {
            samples[^1] = sample;
        }
        else
        {
            samples.Add(sample);
        }

        samples.RemoveAll(s => now - s.At > Kept);
        if (samples.Count > MostSamples)
        {
            samples.RemoveRange(0, samples.Count - MostSamples);
        }

        _changed = true;
        if (now - _saved >= SaveEvery || now < _saved)
        {
            Save();
        }

        static bool Same(BatterySample a, BatterySample b) => a.Percent == b.Percent && a.IsCharging == b.IsCharging;
    }

    /// <summary>
    /// How long the battery would last at the pace of the latest watched stretch, or null when there isn't enough to
    /// go by. Measured from one change of level to another, so waiting between two steps doesn't count as slow draining.
    /// </summary>
    public static TimeSpan? TimeLeft(IReadOnlyList<BatterySample> samples, DateTimeOffset now)
    {
        if (samples.Count == 0 || samples[^1].IsCharging || now - samples[^1].At > Gap)
        {
            return null;
        }

        var start = samples.Count - 1;
        while (start > 0 && !samples[start - 1].IsCharging && samples[start - 1].Percent >= samples[start].Percent
               && samples[start].At - samples[start - 1].At <= Gap)
        {
            start--;
        }

        var steps = new List<BatterySample>();
        for (var i = start + 1; i < samples.Count; i++)
        {
            if (samples[i].Percent < samples[i - 1].Percent)
            {
                steps.Add(samples[i]);
            }
        }

        if (steps.Count < 2)
        {
            return null;
        }

        var (drop, watched) = (steps[0].Percent - steps[^1].Percent, steps[^1].At - steps[0].At);
        if (drop < MinimumDrop || watched < MinimumWatched)
        {
            return null;
        }

        var left = (watched / drop * steps[^1].Percent) - (now - steps[^1].At);
        return left <= TimeSpan.Zero ? TimeSpan.Zero : left > LongestGuess ? null : left;
    }

    /// <summary>Writes what changed since the last save. A failure is logged and tried again with the next reading.</summary>
    public void Save()
    {
        _saved = _time.GetUtcNow();
        if (!_changed || path is null)
        {
            return;
        }

        var temp = path + ".tmp";
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } directory)
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(_samples));
            File.Move(temp, path, overwrite: true);
            _changed = false;
        }
        catch (Exception e)
        {
            SamaatLog.Warn("Battery history", "Couldn't save it", e);
        }
    }

    private static Dictionary<string, List<BatterySample>> Read(string? path, DateTimeOffset now)
    {
        try
        {
            if (path is not null && File.Exists(path)
                && JsonSerializer.Deserialize<Dictionary<string, List<BatterySample>?>>(SmallFile.ReadAllText(path)) is { } read)
            {
                // The file can be edited or damaged: keep only what a battery could have said during the last day.
                return read.Select(d => (d.Key, Samples: (d.Value ?? [])
                        .Where(s => s.Percent is >= 0 and <= 100 && s.At <= now && now - s.At <= Kept)
                        .OrderBy(s => s.At).TakeLast(MostSamples).ToList()))
                    .Where(d => d.Samples.Count > 0)
                    .ToDictionary(d => d.Key, d => d.Samples);
            }
        }
        catch (Exception e)
        {
            SamaatLog.Warn("Battery history", "Couldn't read it; starting a new one", e);
        }

        return [];
    }
}
