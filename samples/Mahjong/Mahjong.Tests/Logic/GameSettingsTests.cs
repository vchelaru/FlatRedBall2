using Mahjong.Logic;
using Shouldly;

namespace Mahjong.Tests.Logic;

public class GameSettingsTests
{
    [Fact]
    public void Parse_MissingOrBrokenSave_IsAllOff()
    {
        GameSettings.Parse(null).ShouldBe(new GameSettings(ShowPairsAvailable: false, DimBlockedTiles: false));
        GameSettings.Parse("{ not json").ShouldBe(new GameSettings(ShowPairsAvailable: false, DimBlockedTiles: false));
    }

    [Fact]
    public void Parse_Format_RoundTrips()
    {
        var settings = new GameSettings(ShowPairsAvailable: true, DimBlockedTiles: false);

        GameSettings.Parse(settings.Format()).ShouldBe(settings);
    }

    [Fact]
    public void Parse_OneFieldMissing_KeepsTheOtherAndDefaultsTheMissingOff()
    {
        GameSettings.Parse("""{ "dimBlockedTiles": true }""").ShouldBe(new GameSettings(ShowPairsAvailable: false, DimBlockedTiles: true));
    }
}
