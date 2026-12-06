using HeavyModManager.Classes;
using HeavyModManager.Mods;
using HeavyModManager.Enum;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace HeavyModManagerTest.Mods;

public class ModCatalogTests : IDisposable
{
    private const string FolderPrefix = "HeavyModManagerTests_";

    private readonly string modsFolder;

    public ModCatalogTests()
    {
        modsFolder = Path.Combine(Path.GetTempPath(), FolderPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(modsFolder);
    }

    public void Dispose()
    {
        var tempPath = Path.GetFullPath(Path.GetTempPath());
        var path = Path.GetFullPath(modsFolder);
        if (!path.StartsWith(tempPath, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(path).StartsWith(FolderPrefix))
            throw new InvalidOperationException($"Refusing to delete {path}: not a test folder inside {tempPath}.");

        Directory.Delete(path, true);
    }

    private void WriteMod(string folderName, string json, string fileName = "mod.json")
    {
        var folder = Path.Combine(modsFolder, folderName);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, fileName), json);
    }

    private static string ModJson(string modId, Game game = Game.BFBB, GamePlatform platform = GamePlatform.GameCube) =>
        JsonSerializer.Serialize(new Mod { ModId = modId, ModName = $"Name of {modId}", Game = game, Platform = platform });

    [Fact]
    public void Load_MissingFolder_ReturnsEmptyCatalog()
    {
        var catalog = ModCatalog.Load(Path.Combine(modsFolder, "missing"));

        Assert.Empty(catalog.CompatibleWith(Game.BFBB, GamePlatform.GameCube));
        Assert.Empty(catalog.Unreadable);
    }

    [Theory]
    [InlineData("bfbb-texture-pack")]
    [InlineData("Scooby Level Edits")]
    public void Load_ValidMod_FindReturnsMod(string modId)
    {
        WriteMod(modId, ModJson(modId));

        var mod = ModCatalog.Load(modsFolder).Find(modId);

        Assert.NotNull(mod);
        Assert.Equal($"Name of {modId}", mod.ModName);
    }

    [Fact]
    public void Load_FolderWithoutModJson_SkipsFolder()
    {
        var folder = Path.Combine(modsFolder, "not-a-mod");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "readme.txt"), "Not a mod.");

        var catalog = ModCatalog.Load(modsFolder);

        Assert.Null(catalog.Find("not-a-mod"));
        Assert.Empty(catalog.Unreadable);
    }

    [Theory]
    [InlineData("Mod.json")]
    [InlineData("MOD.JSON")]
    public void Load_ModJsonNameInDifferentCase_LoadsMod(string fileName)
    {
        WriteMod("cased-mod", ModJson("cased-mod"), fileName);

        var catalog = ModCatalog.Load(modsFolder);

        Assert.NotNull(catalog.Find("cased-mod"));
        Assert.Empty(catalog.Unreadable);
    }

    [Fact]
    public void Load_ExactAndDifferentCaseModJson_ReadsExactModJson()
    {
        WriteMod("cased-mod", "{", "Mod.json");
        WriteMod("cased-mod", ModJson("cased-mod"));
        Assert.SkipWhen(Directory.GetFiles(Path.Combine(modsFolder, "cased-mod")).Length == 1, "The temp folder's file system ignores case.");

        var catalog = ModCatalog.Load(modsFolder);

        Assert.NotNull(catalog.Find("cased-mod"));
        Assert.Empty(catalog.Unreadable);
    }

    [Fact]
    public void Load_SeveralModJsonInDifferentCases_ReportsAmbiguousModJson()
    {
        WriteMod("cased-mod", ModJson("cased-mod"), "Mod.json");
        WriteMod("cased-mod", ModJson("cased-mod"), "MOD.JSON");
        Assert.SkipWhen(Directory.GetFiles(Path.Combine(modsFolder, "cased-mod")).Length == 1, "The temp folder's file system ignores case.");

        var catalog = ModCatalog.Load(modsFolder);

        Assert.Equal(new UnreadableMod("cased-mod", UnreadableModReason.AmbiguousModJson), Assert.Single(catalog.Unreadable));
        Assert.Null(catalog.Find("cased-mod"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    public void Load_MalformedJson_ReportsReadFailedWithParserMessage(string json)
    {
        WriteMod("broken-mod", json);

        var catalog = ModCatalog.Load(modsFolder);

        var unreadable = Assert.Single(catalog.Unreadable);
        Assert.Equal("broken-mod", unreadable.FolderName);
        Assert.Equal(UnreadableModReason.ReadFailed, unreadable.Reason);
        Assert.False(string.IsNullOrWhiteSpace(unreadable.Detail));
        Assert.Null(catalog.Find("broken-mod"));
    }

    [Fact]
    public void Load_NullDocument_ReportsNoMod()
    {
        WriteMod("null-mod", "null");

        var catalog = ModCatalog.Load(modsFolder);

        Assert.Equal(new UnreadableMod("null-mod", UnreadableModReason.NoMod), Assert.Single(catalog.Unreadable));
    }

    [Theory]
    [InlineData("folder-name", "other-mod-id")]
    [InlineData("my-mod", "My-Mod")]
    public void Load_ModIdDiffersFromFolderName_ReportsModIdMismatch(string folderName, string modId)
    {
        WriteMod(folderName, ModJson(modId));

        var catalog = ModCatalog.Load(modsFolder);

        Assert.Equal(new UnreadableMod(folderName, UnreadableModReason.ModIdMismatch, modId), Assert.Single(catalog.Unreadable));
        Assert.Null(catalog.Find(modId));
        Assert.Null(catalog.Find(folderName));
    }

    [Fact]
    public void Load_FolderNamesDifferOnlyInCase_LoadsBothInFixedOrder()
    {
        WriteMod("case-mod", ModJson("case-mod"));
        WriteMod("Case-Mod", ModJson("Case-Mod"));
        Assert.SkipWhen(Directory.GetDirectories(modsFolder).Length == 1, "The temp folder's file system ignores case.");

        var catalog = ModCatalog.Load(modsFolder);

        var ids = catalog.CompatibleWith(Game.BFBB, GamePlatform.GameCube).Select(mod => mod.ModId);
        Assert.Equal(["Case-Mod", "case-mod"], ids);
        Assert.Equal("case-mod", catalog.Find("case-mod")?.ModId);
        Assert.Equal("Case-Mod", catalog.Find("Case-Mod")?.ModId);
    }

    [Fact]
    public void Load_ReadableAndUnreadableMods_LoadsReadableMods()
    {
        WriteMod("good-mod", ModJson("good-mod"));
        WriteMod("bad-mod", "{");

        var catalog = ModCatalog.Load(modsFolder);

        Assert.NotNull(catalog.Find("good-mod"));
        Assert.Equal("bad-mod", Assert.Single(catalog.Unreadable).FolderName);
    }

    [Theory]
    [InlineData("missing-mod")]
    [InlineData("GOOD-MOD")]
    public void Find_UnknownId_ReturnsNull(string modId)
    {
        WriteMod("good-mod", ModJson("good-mod"));

        Assert.Null(ModCatalog.Load(modsFolder).Find(modId));
    }

    [Theory]
    [InlineData(Game.BFBB, GamePlatform.GameCube, new[] { "bfbb-any", "bfbb-gc" })]
    [InlineData(Game.BFBB, GamePlatform.PlayStation2, new[] { "bfbb-any", "bfbb-ps2" })]
    [InlineData(Game.BFBB, GamePlatform.Xbox, new[] { "bfbb-any" })]
    [InlineData(Game.Scooby, GamePlatform.GameCube, new[] { "scooby-gc" })]
    [InlineData(Game.Movie, GamePlatform.GameCube, new string[0])]
    public void CompatibleWith_MixedMods_ReturnsMatchingGameAndPlatform(Game game, GamePlatform platform, string[] expectedIds)
    {
        WriteMod("bfbb-gc", ModJson("bfbb-gc", Game.BFBB, GamePlatform.GameCube));
        WriteMod("bfbb-ps2", ModJson("bfbb-ps2", Game.BFBB, GamePlatform.PlayStation2));
        WriteMod("bfbb-any", ModJson("bfbb-any", Game.BFBB, GamePlatform.Unknown));
        WriteMod("scooby-gc", ModJson("scooby-gc", Game.Scooby, GamePlatform.GameCube));
        var catalog = ModCatalog.Load(modsFolder);

        var ids = catalog.CompatibleWith(game, platform).Select(mod => mod.ModId);

        Assert.Equal(expectedIds, ids);
    }

    [Fact]
    public void CompatibleWith_ModsWrittenOutOfOrder_OrdersByFolderNameIgnoringCase()
    {
        WriteMod("charlie", ModJson("charlie"));
        WriteMod("alpha", ModJson("alpha"));
        WriteMod("Bravo", ModJson("Bravo"));

        var ids = ModCatalog.Load(modsFolder).CompatibleWith(Game.BFBB, GamePlatform.GameCube).Select(mod => mod.ModId);

        Assert.Equal(["alpha", "Bravo", "charlie"], ids);
    }

    [Fact]
    public void CompatibleWith_ReturnsInstancesFromFind()
    {
        WriteMod("alpha", ModJson("alpha"));
        var catalog = ModCatalog.Load(modsFolder);

        var mod = Assert.Single(catalog.CompatibleWith(Game.BFBB, GamePlatform.GameCube));

        Assert.Same(catalog.Find("alpha"), mod);
    }
}
