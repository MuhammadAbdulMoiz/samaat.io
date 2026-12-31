namespace Samaat.App.Tests;

/// <summary>
/// xunit 2 cleans up after <see cref="IAsyncLifetime"/> and <see cref="IDisposable"/> only, and says nothing about a test
/// class that is <see cref="IAsyncDisposable"/>. Two were: their windows stayed open and their simulated earbuds kept
/// ticking for the rest of the run, while Avalonia was being set up anew for other tests, which then failed now and then.
/// </summary>
public sealed class TestCleanupTests
{
    [Fact]
    public void EveryTestClassThatCleansUp_IsCleanedUp()
    {
        var forgotten = typeof(TestCleanupTests).Assembly.GetTypes()
            .Where(t => t.GetMethods().Any(m => m.IsDefined(typeof(FactAttribute), inherit: true)))
            .Where(t => typeof(IAsyncDisposable).IsAssignableFrom(t) && !typeof(IAsyncLifetime).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        Assert.True(forgotten.Count == 0, "Use IAsyncLifetime, or DisposeAsync never runs: " + string.Join(", ", forgotten));
    }
}
