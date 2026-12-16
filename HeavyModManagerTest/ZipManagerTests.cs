using HeavyModManager.Classes;
using HeavyModManager.Functions;
using HeavyModManager.Mods;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Xunit;
using static HeavyModManager.Functions.ZipManager;

namespace HeavyModManagerTest;

public class ZipManagerTests : IDisposable
{
    private const string ModId = "test-mod";

    private readonly string rootPath = Path.Combine(Path.GetTempPath(), "HMM_ZipManagerTest_" + Guid.NewGuid().ToString("N"));
    private readonly string modsPath;
    private readonly string keepPath;
    private readonly string victimPath;

    public ZipManagerTests()
    {
        modsPath = Path.Combine(rootPath, "Mods");
        keepPath = Path.Combine(modsPath, ModId, "keep.txt");
        victimPath = Path.Combine(rootPath, "victim", "canary.txt");
        WriteFile(keepPath, "installed");
        WriteFile(victimPath, "user data");
    }

    public void Dispose()
    {
        Directory.Delete(rootPath, true);
        GC.SuppressFinalize(this);
    }

    private static void WriteFile(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private string CreateArchive(string modId, params string[] entryNames)
    {
        string archivePath = Path.Combine(rootPath, "mod.zip");
        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
        using (var writer = new StreamWriter(archive.CreateEntry("mod.json").Open()))
            writer.Write($"{{\"ModId\":{JsonSerializer.Serialize(modId)},\"ModName\":\"Test\"}}");
        foreach (var name in entryNames)
        {
            var entry = archive.CreateEntry(name);
            if (name.EndsWith('/'))
                continue;
            using var writer = new StreamWriter(entry.Open());
            writer.Write("marker");
        }
        return archivePath;
    }

    private bool MarkerWrittenOutside(string modPath) =>
        Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories)
            .Any(path => !path.StartsWith(modPath + Path.DirectorySeparatorChar) && File.ReadAllText(path) == "marker");

    [Fact]
    public void ExtractMod_WithValidArchive_ReplacesModFolderWithArchiveContents()
    {
        string archivePath = CreateArchive(ModId, "files/nested/data.txt", "empty-folder/");
        string modPath = Path.Combine(modsPath, ModId);

        var result = ExtractMod(archivePath, modsPath);

        Assert.Equal(InstallResult.Success, result);
        Assert.False(File.Exists(keepPath));
        Assert.Equal("marker", File.ReadAllText(Path.Combine(modPath, "files", "nested", "data.txt")));
        Assert.True(Directory.Exists(Path.Combine(modPath, "empty-folder")));
        var installed = JsonSerializer.Deserialize<Mod>(File.ReadAllText(Path.Combine(modPath, "mod.json")));
        Assert.Equal(GamePlatform.GameCube, installed!.Platform);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("...")]
    [InlineData("trailing.")]
    [InlineData("../victim")]
    [InlineData("..\\victim")]
    [InlineData("test-mod/nested")]
    [InlineData("\\victim")]
    [InlineData("C:\\victim")]
    public void ExtractMod_WithInvalidModId_ReturnsInvalidModIdWithoutTouchingFiles(string modId)
    {
        string archivePath = CreateArchive(modId, "marker.txt");

        var result = ExtractMod(archivePath, modsPath);

        Assert.Equal(InstallResult.InvalidModId, result);
        Assert.True(File.Exists(keepPath));
        Assert.True(File.Exists(victimPath));
        Assert.False(MarkerWrittenOutside(Path.Combine(modsPath, ModId)));
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("..\\escape.txt")]
    [InlineData("../../victim/escape.txt")]
    [InlineData("nested/../../escape.txt")]
    [InlineData("nested\\..\\../escape.txt")]
    [InlineData("../test-mod-evil/escape.txt")]
    public void ExtractMod_WithEntryOutsideModFolder_ReturnsUnsafeArchiveAndKeepsInstalledMod(string entryName)
    {
        string archivePath = CreateArchive(ModId, "safe.txt", entryName);

        var result = ExtractMod(archivePath, modsPath);

        Assert.Equal(InstallResult.UnsafeArchive, result);
        Assert.True(File.Exists(keepPath));
        Assert.True(File.Exists(victimPath));
        Assert.False(MarkerWrittenOutside(Path.Combine(modsPath, ModId)));
    }

    [Fact]
    public void ExtractMod_WithRootedEntry_ReturnsUnsafeArchiveAndKeepsInstalledMod()
    {
        string archivePath = CreateArchive(ModId, Path.Combine(rootPath, "victim", "escape.txt"));

        var result = ExtractMod(archivePath, modsPath);

        Assert.Equal(InstallResult.UnsafeArchive, result);
        Assert.True(File.Exists(keepPath));
        Assert.False(MarkerWrittenOutside(Path.Combine(modsPath, ModId)));
    }
}
