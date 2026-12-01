using System.Buffers.Binary;
using System.Text;

namespace HeavyModManager.Functions;

/// <summary>
/// Writes ISO 9660 images with the layout of PlayStation 2 discs.
/// </summary>
/// <remarks>
/// The path tables start at sector 257, followed by the directories and then the file data, leaving sectors 18 to 256
/// empty as retail discs do. Each directory's recorded size is the number of bytes its records use rather than a whole
/// number of sectors. The PlayStation 2 does not boot images whose directories sit in the low sectors, and PCSX2 treats
/// an image whose root directory is exactly one sector long as a CD rather than a DVD.
/// </remarks>
internal static class Iso9660Writer
{
    private const int SectorSize = 2048;
    private const uint FirstPathTableSector = 257;

    public static void Write(string sourceDirectory, string isoPath, string volumeIdentifier)
    {
        if (volumeIdentifier.Length > 32)
            throw new ArgumentException("The volume identifier is longer than 32 characters.", nameof(volumeIdentifier));

        var root = Scan(new DirectoryInfo(sourceDirectory), null);
        var directories = PathTableOrder(root);
        var files = directories.SelectMany(d => d.Children.OfType<FileEntry>()).ToList();

        var pathTableSize = (uint)directories.Sum(d => PathTableRecordLength(d.Identifier));
        var pathTableSectors = SectorCount(pathTableSize);
        var sector = FirstPathTableSector + 2 * pathTableSectors;
        foreach (var dir in directories)
        {
            dir.Sector = sector;
            dir.UsedBytes = DirectoryUsedBytes(dir);
            sector += SectorCount(dir.UsedBytes);
        }
        foreach (var file in files)
        {
            file.Sector = sector;
            sector += SectorCount(file.Size);
        }

        using var output = File.Create(isoPath);
        WriteSector(output, 16, PrimaryVolumeDescriptor(root, volumeIdentifier, sector, pathTableSize, pathTableSectors));
        WriteSector(output, 17, [255, .. "CD001"u8, 1]);
        WriteSector(output, FirstPathTableSector, PathTable(directories, bigEndian: false));
        WriteSector(output, FirstPathTableSector + pathTableSectors, PathTable(directories, bigEndian: true));
        foreach (var dir in directories)
            WriteSector(output, dir.Sector, DirectoryExtent(dir));
        foreach (var file in files)
        {
            output.Position = (long)file.Sector * SectorSize;
            using var input = file.Source.OpenRead();
            input.CopyTo(output);
        }
        output.SetLength((long)sector * SectorSize);
    }

    private static DirectoryEntry Scan(DirectoryInfo source, DirectoryEntry? parent)
    {
        var dir = new DirectoryEntry(parent is null ? "\0" : source.Name.ToUpperInvariant(), source.LastWriteTimeUtc, parent);
        dir.Children.AddRange(source.EnumerateFiles().Select(f => new FileEntry(FileIdentifier(f.Name), f)));
        dir.Children.AddRange(source.EnumerateDirectories().Select(d => Scan(d, dir)));
        dir.Children.Sort((a, b) => string.CompareOrdinal(a.Identifier, b.Identifier));
        return dir;
    }

    private static string FileIdentifier(string name)
    {
        name = name.ToUpperInvariant();
        return (name.Contains('.') ? name : name + ".") + ";1";
    }

    private static List<DirectoryEntry> PathTableOrder(DirectoryEntry root)
    {
        List<DirectoryEntry> order = [root];
        for (var i = 0; i < order.Count; i++)
        {
            order[i].Number = (ushort)(i + 1);
            order.AddRange(order[i].Children.OfType<DirectoryEntry>());
        }
        return order;
    }

    private static uint SectorCount(uint bytes) => (bytes + SectorSize - 1) / SectorSize;

    private static int PathTableRecordLength(string identifier) => 8 + identifier.Length + (identifier.Length & 1);

    private static int DirectoryRecordLength(string identifier) => 33 + identifier.Length + (~identifier.Length & 1);

    private static IEnumerable<(Entry Entry, string Identifier)> Records(DirectoryEntry dir) =>
        [(dir, "\0"), (dir.Parent, "\u0001"), .. dir.Children.Select(c => (c, c.Identifier))];

    private static uint DirectoryUsedBytes(DirectoryEntry dir)
    {
        var used = 0;
        foreach (var (_, identifier) in Records(dir))
        {
            var length = DirectoryRecordLength(identifier);
            if (used % SectorSize + length > SectorSize)
                used = (used / SectorSize + 1) * SectorSize;
            used += length;
        }
        return (uint)used;
    }

    private static byte[] DirectoryExtent(DirectoryEntry dir)
    {
        var extent = new byte[SectorCount(dir.UsedBytes) * SectorSize];
        var offset = 0;
        foreach (var (entry, identifier) in Records(dir))
        {
            if (offset % SectorSize + DirectoryRecordLength(identifier) > SectorSize)
                offset = (offset / SectorSize + 1) * SectorSize;
            offset += WriteDirectoryRecord(extent.AsSpan(offset), entry, identifier);
        }
        return extent;
    }

    private static int WriteDirectoryRecord(Span<byte> buffer, Entry entry, string identifier)
    {
        var length = DirectoryRecordLength(identifier);
        buffer[0] = (byte)length;
        WriteBothEndian(buffer[2..], entry.Sector);
        WriteBothEndian(buffer[10..], entry.Size);
        var time = entry.Modified;
        buffer[18] = (byte)(time.Year - 1900);
        buffer[19] = (byte)time.Month;
        buffer[20] = (byte)time.Day;
        buffer[21] = (byte)time.Hour;
        buffer[22] = (byte)time.Minute;
        buffer[23] = (byte)time.Second;
        buffer[25] = entry is DirectoryEntry ? (byte)2 : (byte)0;
        WriteBothEndian(buffer[28..], 1);
        buffer[32] = (byte)identifier.Length;
        Encoding.ASCII.GetBytes(identifier, buffer[33..]);
        return length;
    }

    private static byte[] PathTable(List<DirectoryEntry> directories, bool bigEndian)
    {
        var table = new byte[SectorCount((uint)directories.Sum(d => PathTableRecordLength(d.Identifier))) * SectorSize];
        var offset = 0;
        foreach (var dir in directories)
        {
            var record = table.AsSpan(offset);
            record[0] = (byte)dir.Identifier.Length;
            if (bigEndian)
            {
                BinaryPrimitives.WriteUInt32BigEndian(record[2..], dir.Sector);
                BinaryPrimitives.WriteUInt16BigEndian(record[6..], dir.Parent.Number);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(record[2..], dir.Sector);
                BinaryPrimitives.WriteUInt16LittleEndian(record[6..], dir.Parent.Number);
            }
            Encoding.ASCII.GetBytes(dir.Identifier, record[8..]);
            offset += PathTableRecordLength(dir.Identifier);
        }
        return table;
    }

    private static byte[] PrimaryVolumeDescriptor(DirectoryEntry root, string volumeIdentifier, uint totalSectors,
        uint pathTableSize, uint pathTableSectors)
    {
        var pvd = new byte[SectorSize];
        var span = pvd.AsSpan();
        span[0] = 1;
        "CD001"u8.CopyTo(span[1..]);
        span[6] = 1;
        WritePadded(span.Slice(8, 32), "");
        WritePadded(span.Slice(40, 32), volumeIdentifier);
        WriteBothEndian(span[80..], totalSectors);
        WriteBothEndian(span[120..], 1);
        WriteBothEndian(span[124..], 1);
        WriteBothEndian(span[128..], SectorSize);
        WriteBothEndian(span[132..], pathTableSize);
        BinaryPrimitives.WriteUInt32LittleEndian(span[140..], FirstPathTableSector);
        BinaryPrimitives.WriteUInt32BigEndian(span[148..], FirstPathTableSector + pathTableSectors);
        WriteDirectoryRecord(span[156..], root, "\0");
        WritePadded(span.Slice(190, 623), "");
        var now = Encoding.ASCII.GetBytes(DateTime.UtcNow.ToString("yyyyMMddHHmmssff"));
        now.CopyTo(span[813..]);
        now.CopyTo(span[830..]);
        "0000000000000000"u8.CopyTo(span[847..]);
        "0000000000000000"u8.CopyTo(span[864..]);
        span[881] = 1;
        return pvd;
    }

    private static void WriteSector(Stream output, uint sector, ReadOnlySpan<byte> data)
    {
        output.Position = (long)sector * SectorSize;
        output.Write(data);
    }

    private static void WritePadded(Span<byte> field, string value)
    {
        field.Fill((byte)' ');
        Encoding.ASCII.GetBytes(value, field);
    }

    private static void WriteBothEndian(Span<byte> buffer, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, value);
        BinaryPrimitives.WriteUInt32BigEndian(buffer[4..], value);
    }

    private static void WriteBothEndian(Span<byte> buffer, ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(buffer, value);
        BinaryPrimitives.WriteUInt16BigEndian(buffer[2..], value);
    }

    private abstract class Entry(string identifier, DateTime modified)
    {
        public string Identifier { get; } = identifier;
        public DateTime Modified { get; } = modified;
        public uint Sector { get; set; }
        public abstract uint Size { get; }
    }

    private sealed class FileEntry(string identifier, FileInfo source) : Entry(identifier, source.LastWriteTimeUtc)
    {
        public FileInfo Source { get; } = source;
        public override uint Size { get; } = checked((uint)source.Length);
    }

    private sealed class DirectoryEntry(string identifier, DateTime modified, DirectoryEntry? parent) : Entry(identifier, modified)
    {
        public DirectoryEntry Parent => parent ?? this;
        public List<Entry> Children { get; } = [];
        public ushort Number { get; set; }
        public uint UsedBytes { get; set; }
        public override uint Size => UsedBytes;
    }
}
