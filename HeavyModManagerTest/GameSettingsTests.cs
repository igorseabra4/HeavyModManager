using HeavyModManager.Classes;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace HeavyModManagerTest;

public class GameSettingsTests
{
    private readonly GameSettings settings;

    public GameSettingsTests()
    {
        settings = new GameSettings();
    }

    private void Arrange(string[] mods, params string[] activeMods)
    {
        settings.Sync(Enumerable.Reverse(mods));
        foreach (var modId in activeMods)
            settings.ActivateMod(modId);
        settings.Invalidated = false;
    }

    [Fact]
    public void ActivateMod_AlreadyActive_DoesNotInvalidate()
    {
        Arrange(["alpha"], "alpha");

        settings.ActivateMod("alpha");

        Assert.Contains("alpha", settings.ActiveMods);
        Assert.False(settings.Invalidated);
    }

    [Fact]
    public void DeactivateMod_AlreadyInactive_DoesNotInvalidate()
    {
        Arrange(["alpha"]);

        settings.DeactivateMod("alpha");

        Assert.DoesNotContain("alpha", settings.ActiveMods);
        Assert.False(settings.Invalidated);
    }

    [Fact]
    public void Sync_NewIds_AddsInGivenPriorityOrder()
    {
        Assert.True(settings.Sync(["bravo", "alpha"]));

        Assert.Equal(["alpha", "bravo"], settings.Mods);
    }

    [Fact]
    public void Sync_NewIdsWithStoredIds_AppliesBeforeStoredIds()
    {
        Arrange(["bravo"]);

        settings.Sync(["alpha", "bravo", "charlie"]);

        Assert.Equal(["charlie", "alpha", "bravo"], settings.Mods);
    }

    [Fact]
    public void Sync_ExistingIds_KeepsStoredOrder()
    {
        Arrange(["charlie", "alpha", "bravo"]);

        settings.Sync(["alpha", "bravo", "charlie"]);

        Assert.Equal(["charlie", "alpha", "bravo"], settings.Mods);
    }

    [Fact]
    public void Sync_DuplicateIds_AddsEachOnce()
    {
        settings.Sync(["alpha", "bravo", "alpha"]);

        Assert.Equal(["bravo", "alpha"], settings.Mods);
    }

    [Fact]
    public void Sync_MissingIds_RemovesFromModsAndActiveMods()
    {
        Arrange(["alpha", "bravo", "charlie"], "bravo");

        Assert.True(settings.Sync(["alpha", "charlie"]));

        Assert.Equal(["alpha", "charlie"], settings.Mods);
        Assert.Empty(settings.ActiveMods);
    }

    [Fact]
    public void Sync_NoChanges_ReturnsFalse()
    {
        Arrange(["alpha", "bravo"], "alpha");

        Assert.False(settings.Sync(["bravo", "alpha"]));
    }

    [Fact]
    public void Sync_OnlyInactiveModsChange_DoesNotInvalidate()
    {
        Arrange(["alpha", "bravo"], "alpha");

        settings.Sync(["alpha", "charlie"]);

        Assert.False(settings.Invalidated);
    }

    [Fact]
    public void Sync_ActiveModRemoved_Invalidates()
    {
        Arrange(["alpha", "bravo"], "alpha", "bravo");

        settings.Sync(["alpha"]);

        Assert.True(settings.Invalidated);
    }

    [Theory]
    [InlineData("charlie", -1, new[] { "alpha", "charlie", "bravo" })]
    [InlineData("charlie", -2, new[] { "charlie", "alpha", "bravo" })]
    [InlineData("alpha", 1, new[] { "bravo", "alpha", "charlie" })]
    [InlineData("bravo", -5, new[] { "bravo", "alpha", "charlie" })]
    [InlineData("bravo", 5, new[] { "alpha", "charlie", "bravo" })]
    public void Move_WithinBounds_MovesMod(string modId, int offset, string[] expected)
    {
        Arrange(["alpha", "bravo", "charlie"]);

        Assert.True(settings.Move(modId, offset));

        Assert.Equal(expected, settings.Mods);
    }

    [Theory]
    [InlineData("alpha", -1)]
    [InlineData("charlie", 1)]
    [InlineData("bravo", 0)]
    public void Move_AtBoundary_ReturnsFalseAndKeepsOrder(string modId, int offset)
    {
        Arrange(["alpha", "bravo", "charlie"]);

        Assert.False(settings.Move(modId, offset));

        Assert.Equal(["alpha", "bravo", "charlie"], settings.Mods);
    }

    [Fact]
    public void Move_UnknownId_ReturnsFalse()
    {
        Arrange(["alpha", "bravo"]);

        Assert.False(settings.Move("delta", 1));
    }

    [Fact]
    public void Move_ActivePastInactive_DoesNotInvalidate()
    {
        Arrange(["alpha", "bravo", "charlie"], "alpha", "charlie");

        settings.Move("alpha", 1);

        Assert.False(settings.Invalidated);
    }

    [Fact]
    public void Move_ActivePastActive_Invalidates()
    {
        Arrange(["alpha", "bravo"], "alpha", "bravo");

        settings.Move("bravo", -1);

        Assert.True(settings.Invalidated);
    }

    [Fact]
    public void Deserialize_ExistingGameJson_KeepsState()
    {
        const string json = """{"Mods":["alpha","bravo","charlie"],"ActiveMods":["charlie"],"Invalidated":false}""";

        var loaded = JsonSerializer.Deserialize<GameSettings>(json);

        Assert.Equal(["alpha", "bravo", "charlie"], loaded.Mods);
        Assert.Equal(["charlie"], loaded.ActiveMods);
        Assert.False(loaded.Invalidated);
    }

    [Fact]
    public void Serialize_Settings_WritesExistingGameJsonShape()
    {
        Arrange(["alpha", "bravo"], "bravo");

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(settings));

        var properties = json.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
        Assert.Equal(["ActiveMods", "Invalidated", "Mods"], properties.Keys.Order());
        Assert.Equal(["alpha", "bravo"], properties["Mods"].EnumerateArray().Select(id => id.GetString()));
        Assert.Equal(["bravo"], properties["ActiveMods"].EnumerateArray().Select(id => id.GetString()));
        Assert.False(properties["Invalidated"].GetBoolean());
    }
}
