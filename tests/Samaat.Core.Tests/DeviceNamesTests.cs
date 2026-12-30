using Samaat.Core.Devices;

namespace Samaat.Core.Tests;

public class DeviceNamesTests
{
    [Theory]
    [InlineData("Galaxy Buds2 Pro", true)]
    [InlineData("CMF Buds Pro 2", true)]
    [InlineData("Nothing Ear (a)", true)]
    [InlineData("WF-1000XM5", true)]
    [InlineData("AirPods Pro", true)]
    [InlineData("AirPods Max", false)]
    [InlineData("WH-1000XM5", false)]
    [InlineData("Soundcore Life Q30", false)]
    [InlineData("Gear headset", false)]
    public void TheName_TellsEarbudsFromHeadsets(string name, bool earbuds) =>
        Assert.Equal(earbuds, DeviceNames.LooksLikeEarbuds(name));
}
