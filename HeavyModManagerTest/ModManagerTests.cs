using HeavyModManager.Classes;
using HeavyModManager.Enum;
using HeavyModManager.Functions;
using HeavyModManager.Mods;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace HeavyModManagerTest;

[CollectionDefinition("ModManager serial", DisableParallelization = true)]
public class ModManagerSerialCollection;

[Collection("ModManager serial")]
public class ModManagerTests : IDisposable
{
    private readonly string startupPath = Path.Combine(Path.GetTempPath(), "HMM_ModManagerTest_" + Guid.NewGuid().ToString("N"));
    private readonly ModManager ModManager;
    private readonly List<string> cleanupPaths = new();

    public ModManagerTests()
    {
        ModManager = new ModManager(startupPath);
        TrackPath(startupPath);
    }

    public void Dispose()
    {
        foreach (var path in cleanupPaths.OrderByDescending(p => p.Length))
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
            else if (File.Exists(path))
                File.Delete(path);
        }
    }

    private static void WriteFile(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private void TrackPath(string path) => cleanupPaths.Add(path);

    private void PrepareGame(Game game, GamePlatform platform)
    {
        string path = Path.Combine(startupPath, "Games",
            ModManager.PlatformToShortString(platform), ModManager.GameToString(game));
        if (Directory.Exists(path) || File.Exists(path))
            throw new InvalidOperationException($"Refusing to use existing game data in test: {path}");

        Directory.CreateDirectory(path);
        TrackPath(path);
        ModManager.SetCurrentGamePlatform(game, platform);
    }

    [Fact]
    public void InstancesKeepPathsSettingsAndCatalogsIndependent()
    {
        string otherPath = Path.Combine(startupPath, "other");
        var other = new ModManager(otherPath);
        Directory.CreateDirectory(startupPath);
        Directory.CreateDirectory(otherPath);

        ModManager.SetCurrentGamePlatform(Game.BFBB, GamePlatform.GameCube);
        other.SetCurrentGamePlatform(Game.Scooby, GamePlatform.PlayStation2);
        ModManager.DolphinPath = "first-dolphin.exe";
        other.DolphinPath = "second-dolphin.exe";
        ModManager.SaveSettings(new ModManagerSettings());
        other.SaveSettings(new ModManagerSettings());

        var mod = new Mod { ModId = "isolated", Game = Game.BFBB, Platform = GamePlatform.GameCube };
        mod.SaveModJson(false, ModManager.GetModPath(mod.ModId));
        ModManager.ReloadMods();
        other.ReloadMods();

        Assert.Equal(Path.Combine(startupPath, "settings.json"), ModManager.ModManagerSettingsPath);
        Assert.Equal(Path.Combine(otherPath, "settings.json"), other.ModManagerSettingsPath);
        Assert.Equal(Path.Combine(startupPath, "External", "xdvdfs", "xdvdfs.exe"), ModManager.XdvdfsPath);
        Assert.Equal(Path.Combine(startupPath, "Games", "gc", "bfbb"), ModManager.GameFolderPath);
        Assert.Equal(Path.Combine(otherPath, "Games", "ps2", "scooby"), other.GameFolderPath);
        Assert.Contains("isolated", ModManager.CurrentGameSettings!.Mods);
        Assert.Empty(other.CurrentGameSettings!.Mods);
        Assert.NotNull(ModManager.Catalog!.Find("isolated"));
        Assert.Null(other.Catalog!.Find("isolated"));

        var reloaded = new ModManager(startupPath);
        reloaded.LoadSettings();
        Assert.Equal(Game.BFBB, reloaded.CurrentGame);
        Assert.Equal(GamePlatform.GameCube, reloaded.CurrentPlatform);
        Assert.Equal("first-dolphin.exe", reloaded.DolphinPath);
        Assert.Equal(Game.Scooby, other.CurrentGame);
        Assert.Equal("second-dolphin.exe", other.DolphinPath);
    }

    [Fact]
    public void ZipInstallUsesTheProvidedManagerDirectory()
    {
        Directory.CreateDirectory(startupPath);
        string archivePath = Path.Combine(startupPath, "mod.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            using var writer = new StreamWriter(archive.CreateEntry("mod.json").Open());
            writer.Write("{\"ModId\":\"zip_mod\",\"ModName\":\"Test\"}");
        }

        var other = new ModManager(Path.Combine(startupPath, "other"));
        WriteFile(Path.Combine(ModManager.GetModPath("zip_mod"), "keep.txt"), "keep");
        WriteFile(Path.Combine(other.GetModPath("zip_mod"), "old.txt"), "old");
        Assert.Equal(ZipManager.InstallResult.Success, ZipManager.ExtractMod(archivePath, other.ModsFolderPath));

        Assert.Equal("keep", File.ReadAllText(Path.Combine(ModManager.GetModPath("zip_mod"), "keep.txt")));
        Assert.False(File.Exists(Path.Combine(other.GetModPath("zip_mod"), "old.txt")));
        var installed = JsonSerializer.Deserialize<Mod>(File.ReadAllText(other.GetModJsonPath("zip_mod")));
        Assert.NotNull(installed);
        Assert.Equal(GamePlatform.GameCube, installed.Platform);
    }

    [Fact]
    public void ModFileOperationsUseExplicitPaths()
    {
        string modPath = Path.Combine(startupPath, "custom-mod");
        string gameFiles = Path.Combine(startupPath, "custom-game");
        string iniPath = Path.Combine(startupPath, "custom-ini", "game.ini");
        var mod = new Mod { ModId = "different-id", RemoveFiles = "remove.txt", INIReplacements = "BOOT=NEW" };

        Assert.Equal(modPath, mod.SaveModJson(false, modPath));
        Assert.True(File.Exists(Path.Combine(modPath, "mod.json")));
        WriteFile(Path.Combine(modPath, "files", "nested", "file.txt"), "mod data");
        WriteFile(Path.Combine(gameFiles, "remove.txt"), "old data");
        WriteFile(iniPath, "BOOT=OLD");

        mod.RemoveRemoveFiles(gameFiles);
        mod.CopyFiles(Path.Combine(modPath, "files"), gameFiles);
        mod.ApplyIniPatches(iniPath);

        Assert.False(File.Exists(Path.Combine(gameFiles, "remove.txt")));
        Assert.Equal("mod data", File.ReadAllText(Path.Combine(gameFiles, "nested", "file.txt")));
        Assert.Contains("BOOT=NEW", File.ReadAllText(iniPath));
    }

    [Fact]
    public void SupportedPlatformsForGameMatchesUiExpectations()
    {
        var multiPlatform = ModManager.SupportedPlatformsForGame(Game.BFBB);
        Assert.Equal(3, multiPlatform.Count);
        Assert.Contains(GamePlatform.GameCube, multiPlatform);
        Assert.Contains(GamePlatform.PlayStation2, multiPlatform);
        Assert.Contains(GamePlatform.Xbox, multiPlatform);

        var ratProtoPlatforms = ModManager.SupportedPlatformsForGame(Game.RatProto);
        Assert.Single(ratProtoPlatforms);
        Assert.Equal(GamePlatform.GameCube, ratProtoPlatforms[0]);

        Assert.Empty(ModManager.SupportedPlatformsForGame(Game.Null));
    }

    [Fact]
    public void MappingHelpersReturnExpectedValues()
    {
        Assert.Equal("bfbb", ModManager.GameToString(Game.BFBB));
        Assert.Equal("BFBB", ModManager.GameToStringAbbreviated(Game.BFBB));
        Assert.Equal("GQPE78", ModManager.GameToGameID(Game.BFBB));
        Assert.Equal("sb.ini", ModManager.GameIniFileName(Game.BFBB));

        Assert.Equal("gc", ModManager.PlatformToShortString(GamePlatform.GameCube));
        Assert.Equal("main.dol", ModManager.PlatformToExecutable(GamePlatform.GameCube));
        Assert.Equal("GameCube", ModManager.PlatformToStringFull(GamePlatform.GameCube));
    }

    [Fact]
    public void EmulatorPathChecksMatchLaunchButtonRules()
    {
        ModManager.DolphinPath = string.Empty;
        ModManager.PCSX2Path = string.Empty;
        ModManager.XemuPath = string.Empty;

        Assert.False(ModManager.EmulatorPathIsSet(GamePlatform.GameCube));
        Assert.False(ModManager.EmulatorPathIsSet(GamePlatform.PlayStation2));
        Assert.False(ModManager.EmulatorPathIsSet(GamePlatform.Xbox));

        ModManager.DolphinPath = "dolphin.exe";
        ModManager.PCSX2Path = "pcsx2-qt.exe";
        ModManager.XemuPath = "xemu.exe";

        Assert.True(ModManager.EmulatorPathIsSet(GamePlatform.GameCube));
        Assert.True(ModManager.EmulatorPathIsSet(GamePlatform.PlayStation2));
        Assert.True(ModManager.EmulatorPathIsSet(GamePlatform.Xbox));
        Assert.False(ModManager.EmulatorPathIsSet(GamePlatform.Unknown));
    }

    [Fact]
    public async Task RvzBackupRequiresGameCubeAndDolphinTool()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => ModManager.RestoreBackupRvzAsync("game.rvz"));

        ModManager.CurrentPlatform = GamePlatform.GameCube;
        await Assert.ThrowsAsync<InvalidOperationException>(() => ModManager.RestoreBackupRvzAsync("game.rvz"));

        ModManager.DolphinPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "Dolphin.exe");
        var error = await Assert.ThrowsAsync<FileNotFoundException>(() => ModManager.RestoreBackupRvzAsync("game.rvz"));
        Assert.Contains("DolphinTool.exe", error.Message);
    }

    [Fact]
    public async Task FailedRvzExtractionPreservesExistingBackup()
    {
        string toolDirectory = Path.Combine(Path.GetTempPath(), "HMM_RvzTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(toolDirectory);
        TrackPath(toolDirectory);
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), Path.Combine(toolDirectory, "DolphinTool.exe"));
        ModManager.DolphinPath = Path.Combine(toolDirectory, "Dolphin.exe");
        PrepareGame(Game.RatProto, GamePlatform.GameCube);

        string marker = Path.Combine(ModManager.GameBackupPath, "existing-backup.txt");
        WriteFile(marker, "existing backup");

        await Assert.ThrowsAsync<InvalidOperationException>(() => ModManager.RestoreBackupRvzAsync("missing.rvz"));
        Assert.Equal("existing backup", File.ReadAllText(marker));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-rvz-*"));
    }

    [Fact]
    public void BackupReplacementRestoresOriginalWhenMoveFails()
    {
        string root = Path.Combine(Path.GetTempPath(), "HMM_BackupTest_" + Guid.NewGuid().ToString("N"));
        TrackPath(root);
        string backup = Path.Combine(root, "backup");
        WriteFile(Path.Combine(backup, "marker.txt"), "original");
        var replace = typeof(ModManager).GetMethod("ReplaceBackupDirectory", BindingFlags.NonPublic | BindingFlags.Static)!;

        var error = Assert.Throws<TargetInvocationException>(() => replace.Invoke(null, [Path.Combine(root, "missing"), backup]));

        Assert.IsAssignableFrom<IOException>(error.InnerException);
        Assert.Equal("original", File.ReadAllText(Path.Combine(backup, "marker.txt")));
        Assert.Empty(Directory.GetDirectories(root, "backup.previous-*"));
    }

    [Fact]
    public void BackupReplacementInstallsNewBackup()
    {
        string root = Path.Combine(Path.GetTempPath(), "HMM_BackupTest_" + Guid.NewGuid().ToString("N"));
        TrackPath(root);
        string backup = Path.Combine(root, "backup");
        string extracted = Path.Combine(root, "extracted");
        WriteFile(Path.Combine(backup, "marker.txt"), "original");
        WriteFile(Path.Combine(extracted, "marker.txt"), "new");
        var replace = typeof(ModManager).GetMethod("ReplaceBackupDirectory", BindingFlags.NonPublic | BindingFlags.Static)!;

        replace.Invoke(null, [extracted, backup]);

        Assert.Equal("new", File.ReadAllText(Path.Combine(backup, "marker.txt")));
        Assert.False(Directory.Exists(extracted));
        Assert.Empty(Directory.GetDirectories(root, "backup.previous-*"));
    }

    [Theory]
    [InlineData(GamePlatform.GameCube)]
    [InlineData(GamePlatform.PlayStation2)]
    [InlineData(GamePlatform.Xbox)]
    public void FolderBackupReplacesExistingBackupAfterCopy(GamePlatform platform)
    {
        PrepareGame(Game.BFBB, platform);
        string source = Path.Combine(Path.GetTempPath(), "HMM_BackupSource_" + Guid.NewGuid().ToString("N"));
        TrackPath(source);
        WriteFile(Path.Combine(ModManager.GameBackupPath, "old.txt"), "old");
        if (platform == GamePlatform.GameCube)
        {
            WriteFile(Path.Combine(source, "files", "game.dat"), "new");
            foreach (string file in new[] { "apploader.img", "bi2.bin", "boot.bin", "fst.bin", "main.dol" })
                WriteFile(Path.Combine(source, "sys", file), file);
        }
        else
        {
            WriteFile(Path.Combine(source, "game.dat"), "new");
        }

        string selectedPath = platform == GamePlatform.GameCube ? Path.Combine(source, "sys") : source;
        Assert.Equal(ModManager.Result.Success, ModManager.RestoreBackupFromFolder(selectedPath));

        string resultFile = platform == GamePlatform.GameCube ? Path.Combine("files", "game.dat") : "game.dat";
        Assert.Equal("new", File.ReadAllText(Path.Combine(ModManager.GameBackupPath, resultFile)));
        Assert.False(File.Exists(Path.Combine(ModManager.GameBackupPath, "old.txt")));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-folder-*"));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, "backup.previous-*"));
    }

    [Theory]
    [InlineData(GamePlatform.GameCube)]
    [InlineData(GamePlatform.PlayStation2)]
    public void InvalidFolderBackupPreservesExistingBackup(GamePlatform platform)
    {
        PrepareGame(Game.BFBB, platform);
        string source = Path.Combine(Path.GetTempPath(), "HMM_BackupSource_" + Guid.NewGuid().ToString("N"));
        TrackPath(source);
        Directory.CreateDirectory(source);
        if (platform == GamePlatform.GameCube)
        {
            Directory.CreateDirectory(Path.Combine(source, "files"));
            Directory.CreateDirectory(Path.Combine(source, "sys"));
        }
        string marker = Path.Combine(ModManager.GameBackupPath, "old.txt");
        WriteFile(marker, "old");

        Assert.Throws<InvalidDataException>(() => ModManager.RestoreBackupFromFolder(source));

        Assert.Equal("old", File.ReadAllText(marker));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-folder-*"));
    }

    [Fact]
    public void MissingGameCubeSystemFolderPreservesExistingBackup()
    {
        PrepareGame(Game.BFBB, GamePlatform.GameCube);
        string source = Path.Combine(Path.GetTempPath(), "HMM_BackupSource_" + Guid.NewGuid().ToString("N"));
        TrackPath(source);
        WriteFile(Path.Combine(source, "files", "game.dat"), "new");
        string marker = Path.Combine(ModManager.GameBackupPath, "old.txt");
        WriteFile(marker, "old");

        Assert.Equal(ModManager.Result.Error, ModManager.RestoreBackupFromFolder(source));

        Assert.Equal("old", File.ReadAllText(marker));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-folder-*"));
    }

    [Fact]
    public void FolderBackupRejectsSourceContainingStagingDirectory()
    {
        PrepareGame(Game.BFBB, GamePlatform.PlayStation2);
        string marker = Path.Combine(ModManager.GameBackupPath, "old.txt");
        WriteFile(marker, "old");

        Assert.Throws<InvalidOperationException>(() => ModManager.RestoreBackupFromFolder(ModManager.GameFolderPath));

        Assert.Equal("old", File.ReadAllText(marker));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-folder-*"));
    }

    [Fact]
    public void FolderBackupCanUseExistingBackupAsSource()
    {
        PrepareGame(Game.BFBB, GamePlatform.PlayStation2);
        string marker = Path.Combine(ModManager.GameBackupPath, "old.txt");
        WriteFile(marker, "old");

        Assert.Equal(ModManager.Result.Success, ModManager.RestoreBackupFromFolder(ModManager.GameBackupPath));

        Assert.Equal("old", File.ReadAllText(marker));
    }

    [Theory]
    [InlineData(GamePlatform.GameCube)]
    [InlineData(GamePlatform.PlayStation2)]
    public void InvalidIsoPreservesExistingBackup(GamePlatform platform)
    {
        PrepareGame(Game.BFBB, platform);
        string marker = Path.Combine(ModManager.GameBackupPath, "old.txt");
        WriteFile(marker, "old");
        string invalidIso = Path.Combine(Path.GetTempPath(), "HMM_Invalid_" + Guid.NewGuid().ToString("N") + ".iso");
        TrackPath(invalidIso);
        File.WriteAllText(invalidIso, "not an ISO");

        Assert.ThrowsAny<Exception>(() => ModManager.RestoreBackupIso(invalidIso));

        Assert.Equal("old", File.ReadAllText(marker));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-iso-*"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ps2ArchiveBackupRequiresExtractedFiles(bool hasFile)
    {
        PrepareGame(Game.BFBB, GamePlatform.PlayStation2);
        string marker = Path.Combine(ModManager.GameBackupPath, "old.txt");
        WriteFile(marker, "old");
        string archivePath = Path.Combine(Path.GetTempPath(), "HMM_Archive_" + Guid.NewGuid().ToString("N") + ".zip");
        TrackPath(archivePath);
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            if (hasFile)
            {
                using var writer = new StreamWriter(archive.CreateEntry("game.dat").Open());
                writer.Write("new");
            }
        }

        if (hasFile)
        {
            Assert.Equal(ModManager.Result.Success, ModManager.RestoreBackupIso(archivePath));
            Assert.Equal("new", File.ReadAllText(Path.Combine(ModManager.GameBackupPath, "game.dat")));
            Assert.False(File.Exists(marker));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => ModManager.RestoreBackupIso(archivePath));
            Assert.Equal("old", File.ReadAllText(marker));
        }
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-iso-*"));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, "backup.previous-*"));
    }

    [Fact]
    public void XboxIsoWithoutExtractorPreservesExistingBackup()
    {
        if (ModManager.XdvdfsIsDownloaded)
            throw new InvalidOperationException("Refusing to run the missing-tool test with xdvdfs installed.");
        PrepareGame(Game.BFBB, GamePlatform.Xbox);
        string marker = Path.Combine(ModManager.GameBackupPath, "old.txt");
        WriteFile(marker, "old");

        Assert.Equal(ModManager.Result.MissingXdvdfs, ModManager.RestoreBackupIso("missing.iso"));

        Assert.Equal("old", File.ReadAllText(marker));
        Assert.Empty(Directory.GetDirectories(ModManager.GameFolderPath, ".backup-iso-*"));
    }

    [Fact]
    public void BackupAndGameExistenceReflectsRealFilesystemState()
    {
        PrepareGame(Game.BFBB, GamePlatform.GameCube);

        Assert.False(ModManager.GameBackupExists());
        Assert.False(ModManager.GameExists());

        Directory.CreateDirectory(ModManager.GameBackupPath);
        Directory.CreateDirectory(ModManager.GameGamePath);

        Assert.False(ModManager.GameBackupExists());
        Assert.False(ModManager.GameExists());

        WriteFile(Path.Combine(ModManager.GameBackupPath, "marker.txt"), "backup");
        WriteFile(Path.Combine(ModManager.GameGamePath, "marker.txt"), "game");

        Assert.True(ModManager.GameBackupExists());
        Assert.True(ModManager.GameExists());
    }

    [Fact]
    public async Task RunGameReturnsExpectedPreconditionErrors()
    {
        PrepareGame(Game.BFBB, GamePlatform.GameCube);

        ModManager.DolphinPath = string.Empty;
        Assert.Equal(ModManager.Result.EmulatorNotFound, await ModManager.RunGameAsync());

        ModManager.DolphinPath = "dolphin.exe";
        Assert.Equal(ModManager.Result.MissingGameFile, await ModManager.RunGameAsync());
    }

    [Fact]
    public async Task SaveIsoReturnsToolMissingForPs2AndXboxWhenToolsAreNotConfigured()
    {
        if (ModManager.XdvdfsIsDownloaded)
            throw new InvalidOperationException("Refusing to run the missing-tool test with xdvdfs installed.");

        PrepareGame(Game.BFBB, GamePlatform.PlayStation2);

        ModManager.ImgBurnPath = string.Empty;
        Assert.Equal(ModManager.Result.MissingImgBurn, await ModManager.SaveISOAsync(Path.Combine(Path.GetTempPath(), "dummy_ps2.iso")));

        PrepareGame(Game.BFBB, GamePlatform.Xbox);
        Assert.Equal(ModManager.Result.MissingXdvdfs, await ModManager.SaveISOAsync(Path.Combine(Path.GetTempPath(), "dummy_xbox.iso")));
    }

    [Fact]
    public void DirectorySizeAndFormattingAreConsistent()
    {
        string dir = Path.Combine(Path.GetTempPath(), "HMM_ModManagerSize_" + Guid.NewGuid().ToString("N"));
        TrackPath(dir);

        WriteFile(Path.Combine(dir, "a.bin"), new string('A', 500));
        WriteFile(Path.Combine(dir, "nested", "b.bin"), new string('B', 1024));

        long size = ModManager.GetDirectorySize(dir);
        Assert.Equal(1524, size);

        Assert.Equal("0 B", ModManager.GetFormattedSize(0));
        string formatted = ModManager.GetFormattedSize(1524);
        Assert.EndsWith(" KiB", formatted);
        Assert.StartsWith("1", formatted);
    }

    [Fact]
    public void LegacyModDetectionAndMigrationMatchesStartupFlow()
    {
        string modsRoot = ModManager.ModsFolderPath;
        string legacyId = "legacy_mod_" + Guid.NewGuid().ToString("N");
        string modernId = "modern_mod_" + Guid.NewGuid().ToString("N");
        string invalidId = "invalid_mod_" + Guid.NewGuid().ToString("N");

        string legacyPath = Path.Combine(modsRoot, legacyId);
        string modernPath = Path.Combine(modsRoot, modernId);
        string invalidPath = Path.Combine(modsRoot, invalidId);

        TrackPath(legacyPath);
        TrackPath(modernPath);
        TrackPath(invalidPath);

        WriteFile(Path.Combine(legacyPath, "mod.json"), "{\"ModId\":\"" + legacyId + "\",\"ModName\":\"Legacy\"}");
        WriteFile(Path.Combine(modernPath, "mod.json"), "{\"ModId\":\"" + modernId + "\",\"Platform\":1}");
        WriteFile(Path.Combine(invalidPath, "mod.json"), "{ this is not valid json");

        var legacyDirectories = ModManager.GetLegacyModDirectories();
        Assert.Contains(legacyPath, legacyDirectories);
        Assert.DoesNotContain(modernPath, legacyDirectories);
        Assert.DoesNotContain(invalidPath, legacyDirectories);

        int migrated = ModManager.MigrateLegacyMods([legacyPath]);
        Assert.Equal(1, migrated);

        var migratedMod = JsonSerializer.Deserialize<Mod>(File.ReadAllText(Path.Combine(legacyPath, "mod.json")));
        Assert.NotNull(migratedMod);
        Assert.Equal(GamePlatform.GameCube, migratedMod.Platform);
    }

    [Fact]
    public void ModActivationRemovalAndInvalidationFlowMatchesUiUsage()
    {
        var settings = new GameSettings();

        Assert.True(settings.Invalidated);

        settings.Invalidated = false;
        settings.Sync(["mod_a"]);

        Assert.Contains("mod_a", settings.Mods);
        Assert.False(settings.Invalidated);

        settings.ActivateMod("mod_a");
        Assert.Contains("mod_a", settings.ActiveMods);
        Assert.True(settings.Invalidated);

        settings.Invalidated = false;
        settings.DeactivateMod("mod_a");
        Assert.DoesNotContain("mod_a", settings.ActiveMods);
        Assert.True(settings.Invalidated);

        settings.Invalidated = false;
        settings.Sync([]);
        Assert.DoesNotContain("mod_a", settings.Mods);
        Assert.False(settings.Invalidated);
    }

    [Fact]
    public void RefreshModListAddsCurrentGameModsAndPrunesDeletedMods()
    {
        PrepareGame(Game.BFBB, GamePlatform.GameCube);

        string bfbbId = "bfbb_mod_" + Guid.NewGuid().ToString("N");
        string scoobyId = "scooby_mod_" + Guid.NewGuid().ToString("N");

        var bfbbMod = new Mod { ModId = bfbbId, ModName = "BFBB", Game = Game.BFBB, Platform = GamePlatform.Unknown };
        var scoobyMod = new Mod { ModId = scoobyId, ModName = "Scooby", Game = Game.Scooby, Platform = GamePlatform.Unknown };

        TrackPath(ModManager.GetModPath(bfbbId));
        TrackPath(ModManager.GetModPath(scoobyId));

        bfbbMod.SaveModJson(false, ModManager.GetModPath(bfbbMod.ModId));
        scoobyMod.SaveModJson(false, ModManager.GetModPath(scoobyMod.ModId));

        ModManager.CurrentGameSettings.Invalidated = false;
        ModManager.ReloadMods();

        Assert.Contains(bfbbId, ModManager.CurrentGameSettings.Mods);
        Assert.DoesNotContain(scoobyId, ModManager.CurrentGameSettings.Mods);
        Assert.False(ModManager.CurrentGameSettings.Invalidated);

        File.Delete(ModManager.GetModJsonPath(bfbbId));
        ModManager.ReloadMods();

        Assert.DoesNotContain(bfbbId, ModManager.CurrentGameSettings.Mods);
    }

    [Fact]
    public async Task ApplyModsAppliesFileIniRemoveAndPriorityOrder()
    {
        PrepareGame(Game.BFBB, GamePlatform.GameCube);

        string firstModId = "mod_first_" + Guid.NewGuid().ToString("N");
        string secondModId = "mod_second_" + Guid.NewGuid().ToString("N");

        TrackPath(ModManager.GetModPath(firstModId));
        TrackPath(ModManager.GetModPath(secondModId));

        Directory.CreateDirectory(ModManager.GameBackupFilesPath);
        Directory.CreateDirectory(ModManager.GameBackupSysPath);

        WriteFile(ModManager.GameBackupINIPath, "BOOT=ORIGINAL\nFeature=base");
        WriteFile(Path.Combine(ModManager.GameBackupFilesPath, "remove_me.txt"), "delete me");
        WriteFile(Path.Combine(ModManager.GameBackupFilesPath, "priority.txt"), "original");
        WriteFile(Path.Combine(ModManager.GameBackupSysPath, "main.dol"), "12345678");

        var firstMod = new Mod
        {
            ModId = firstModId,
            ModName = "First",
            Game = Game.BFBB,
            Platform = GamePlatform.Unknown,
            RemoveFiles = "remove_me.txt",
            INIReplacements = "BOOT=FIRST\nFeature=one"
        };
        firstMod.SaveModJson(false, ModManager.GetModPath(firstMod.ModId));
        WriteFile(Path.Combine(ModManager.GetModFilesPath(firstModId), "priority.txt"), "first");
        WriteFile(Path.Combine(ModManager.GetModFilesPath(firstModId), "override.txt"), "first");

        var secondMod = new Mod
        {
            ModId = secondModId,
            ModName = "Second",
            Game = Game.BFBB,
            Platform = GamePlatform.Unknown,
            INIReplacements = "Feature=two"
        };
        secondMod.SaveModJson(false, ModManager.GetModPath(secondMod.ModId));
        WriteFile(Path.Combine(ModManager.GetModFilesPath(secondModId), "override.txt"), "second");

        ModManager.ReloadMods();
        ModManager.CurrentGameSettings.Move(firstModId, -1);
        ModManager.CurrentGameSettings.ActivateMod(firstModId);
        ModManager.CurrentGameSettings.ActivateMod(secondModId);

        var result = await ModManager.ApplyMods(false, null, null);
        Assert.Equal(ModManager.Result.Success, result);
        Assert.False(ModManager.CurrentGameSettings.Invalidated);

        Assert.False(File.Exists(Path.Combine(ModManager.GameGameFilesPath, "remove_me.txt")));
        Assert.Equal("first", File.ReadAllText(Path.Combine(ModManager.GameGameFilesPath, "priority.txt")));
        Assert.Equal("second", File.ReadAllText(Path.Combine(ModManager.GameGameFilesPath, "override.txt")));

        string iniAfterFirstApply = File.ReadAllText(ModManager.GameGameINIPath);
        Assert.Contains("BOOT=FIRST", iniAfterFirstApply);
        Assert.Contains("Feature=two", iniAfterFirstApply);

        ModManager.CurrentGameSettings.Move(firstModId, 1);
        ModManager.ResetGameFromBackup();

        result = await ModManager.ApplyMods(false, null, null);
        Assert.Equal(ModManager.Result.Success, result);
        Assert.Equal("first", File.ReadAllText(Path.Combine(ModManager.GameGameFilesPath, "override.txt")));
    }

    [Fact]
    public async Task ApplyModsCanApplySpecificModEvenWhenInactive()
    {
        PrepareGame(Game.BFBB, GamePlatform.GameCube);

        string specificModId = "specific_mod_" + Guid.NewGuid().ToString("N");
        TrackPath(ModManager.GetModPath(specificModId));

        Directory.CreateDirectory(ModManager.GameBackupFilesPath);
        Directory.CreateDirectory(ModManager.GameBackupSysPath);
        WriteFile(ModManager.GameBackupINIPath, "BOOT=ORIGINAL");
        WriteFile(Path.Combine(ModManager.GameBackupSysPath, "main.dol"), "12345678");

        var mod = new Mod
        {
            ModId = specificModId,
            ModName = "Specific",
            Game = Game.BFBB,
            Platform = GamePlatform.Unknown,
            INIReplacements = "BOOT=SPECIAL"
        };
        mod.SaveModJson(false, ModManager.GetModPath(mod.ModId));

        ModManager.ReloadMods();
        ModManager.Invalidate();

        var result = await ModManager.ApplyMods(false, specificModId, null);
        Assert.Equal(ModManager.Result.Success, result);

        string ini = File.ReadAllText(ModManager.GameGameINIPath);
        Assert.Contains("BOOT=SPECIAL", ini);
    }
}
