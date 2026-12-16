using DiscUtils.Iso9660;
using HeavyModManager.Functions;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace HeavyModManagerTest;

public class IsoImageTests : IDisposable
{
    private const string VolumeLabel = "HEAVYIRON_BFBB_HMM";

    private readonly string root;
    private readonly string source;
    private readonly string isoPath;
    private readonly string extracted;

    public IsoImageTests()
    {
        root = Path.Combine(Path.GetTempPath(), "HeavyModManagerIsoImageTests_" + Guid.NewGuid().ToString("N"));
        source = Path.Combine(root, "source");
        isoPath = Path.Combine(root, "game.iso");
        extracted = Path.Combine(root, "extracted");

        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "SYSTEM.CNF"), "BOOT2 = cdrom0:\\SLUS_206.80;1\r\nVER = 1.00\r\n");
        File.WriteAllBytes(Path.Combine(source, "SLUS_206.80"), [.. Enumerable.Range(0, 5000).Select(i => (byte)(i * 7))]);
        File.WriteAllBytes(Path.Combine(source, "EMPTY.DAT"), []);
        File.WriteAllText(Path.Combine(source, "NOEXT"), "no extension");
        Directory.CreateDirectory(Path.Combine(source, "HB", "B1"));
        File.WriteAllBytes(Path.Combine(source, "HB", "B1", "B101.HIP"), [.. Enumerable.Range(0, 2048 * 3 + 1).Select(i => (byte)(i % 251))]);
        Directory.CreateDirectory(Path.Combine(source, "EMPTYDIR"));
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, true);

        GC.SuppressFinalize(this);
    }

    private static string[] Tree(string dir) =>
        [.. Directory.EnumerateFileSystemEntries(dir, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(dir, p) + (Directory.Exists(p) ? "\\" : ":" + Convert.ToHexString(File.ReadAllBytes(p))))
            .Order(StringComparer.Ordinal)];

    [Fact]
    public void Build_ThenExtract_ReproducesSourceTree()
    {
        IsoImage.Build(source, isoPath, VolumeLabel);

        IsoImage.Extract(isoPath, extracted);

        Assert.Equal(Tree(source), Tree(extracted));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("HEAVYIRON_RATATOUILLE_HMM")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ_01234")]
    public void Build_WithVolumeIdentifier_SetsVolumeLabel(string label)
    {
        IsoImage.Build(source, isoPath, label);

        using var stream = File.OpenRead(isoPath);
        using var iso = new CDReader(stream, joliet: true);
        Assert.Equal(label, iso.VolumeLabel);
    }

    [Fact]
    public void Build_Always_StoresIso9660FileNamesWithVersion()
    {
        string[] expected = [@"\EMPTY.DAT;1", @"\HB\B1\B101.HIP;1", @"\NOEXT.;1", @"\SLUS_206.80;1", @"\SYSTEM.CNF;1"];

        IsoImage.Build(source, isoPath, VolumeLabel);

        using var stream = File.OpenRead(isoPath);
        using var iso = new CDReader(stream, joliet: false, hideVersions: false);
        Assert.Equal(expected, iso.GetFiles("", "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("burger.txt", "BURGER.TXT")]
    [InlineData("Hb02.hip", "HB02.HIP")]
    public void Build_WithLowerCaseName_StoresUpperCaseName(string name, string expected)
    {
        File.WriteAllText(Path.Combine(source, name), "content");

        IsoImage.Build(source, isoPath, VolumeLabel);

        using var stream = File.OpenRead(isoPath);
        using var iso = new CDReader(stream, joliet: false, hideVersions: true);
        Assert.Contains(expected, iso.GetFiles("").Select(f => f.TrimStart('\\')));
    }

    [Fact]
    public void Build_Always_UsesPlayStation2Layout()
    {
        IsoImage.Build(source, isoPath, VolumeLabel);

        var pvd = new byte[2048];
        using var stream = File.OpenRead(isoPath);
        stream.Position = 16 * 2048;
        stream.ReadExactly(pvd);
        uint pathTableSector = BitConverter.ToUInt32(pvd, 140);
        uint rootSector = BitConverter.ToUInt32(pvd, 158);
        uint rootSize = BitConverter.ToUInt32(pvd, 166);
        Assert.Equal(257u, pathTableSector);
        Assert.True(rootSector > pathTableSector);
        Assert.InRange(rootSize, 1u, 2047u);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(150)]
    public void Build_WithMultiSectorDirectory_ThenExtract_ReproducesSourceTree(int fileCount)
    {
        var dir = Path.Combine(source, "MANY");
        Directory.CreateDirectory(dir);
        for (var i = 0; i < fileCount; i++)
            File.WriteAllText(Path.Combine(dir, $"FILE{i:D4}.BIN"), $"file {i}");

        IsoImage.Build(source, isoPath, VolumeLabel);
        IsoImage.Extract(isoPath, extracted);

        Assert.Equal(Tree(source), Tree(extracted));
    }

    [Fact]
    public void Extract_Always_KeepsFileLastWriteTime()
    {
        IsoImage.Build(source, isoPath, VolumeLabel);

        IsoImage.Extract(isoPath, extracted);

        using var stream = File.OpenRead(isoPath);
        using var iso = new CDReader(stream, joliet: true, hideVersions: true);
        Assert.Equal(iso.GetLastWriteTimeUtc("SYSTEM.CNF"), File.GetLastWriteTimeUtc(Path.Combine(extracted, "SYSTEM.CNF")));
    }
}
