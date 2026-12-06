using HeavyModManager.Classes;
using HeavyModManager.Mods;
using Xunit;

namespace HeavyModManagerTest.Mods;

public class ModTests
{
    private readonly Mod mod;

    public ModTests()
    {
        mod = new Mod();
    }

    [Theory]
    [InlineData(GamePlatform.GameCube)]
    [InlineData(GamePlatform.PlayStation2)]
    [InlineData(GamePlatform.Xbox)]
    public void IsCompatibleWith_SamePlatform_ReturnsTrue(GamePlatform platform)
    {
        mod.Platform = platform;

        Assert.True(mod.IsCompatibleWith(platform));
    }

    [Theory]
    [InlineData(GamePlatform.GameCube, GamePlatform.PlayStation2)]
    [InlineData(GamePlatform.PlayStation2, GamePlatform.Xbox)]
    [InlineData(GamePlatform.Xbox, GamePlatform.GameCube)]
    [InlineData(GamePlatform.GameCube, GamePlatform.Unknown)]
    public void IsCompatibleWith_DifferentPlatform_ReturnsFalse(GamePlatform modPlatform, GamePlatform platform)
    {
        mod.Platform = modPlatform;

        Assert.False(mod.IsCompatibleWith(platform));
    }

    [Theory]
    [InlineData(GamePlatform.GameCube)]
    [InlineData(GamePlatform.PlayStation2)]
    [InlineData(GamePlatform.Xbox)]
    [InlineData(GamePlatform.Unknown)]
    public void IsCompatibleWith_UnknownModPlatform_ReturnsTrue(GamePlatform platform)
    {
        mod.Platform = GamePlatform.Unknown;

        Assert.True(mod.IsCompatibleWith(platform));
    }
}
