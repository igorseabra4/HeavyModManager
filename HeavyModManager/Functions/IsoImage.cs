using DiscUtils.Iso9660;

namespace HeavyModManager.Functions;

/// <summary>
/// Extracts and builds ISO 9660 disc images, the format PlayStation 2 games are distributed in.
/// </summary>
public static class IsoImage
{
    /// <summary>
    /// Extracts every file and directory in an ISO 9660 image, keeping each file's last write time.
    /// </summary>
    /// <param name="isoPath">The image to extract.</param>
    /// <param name="destination">The directory to extract into. It is created if it doesn't exist.</param>
    public static void Extract(string isoPath, string destination)
    {
        using var stream = File.OpenRead(isoPath);
        using var iso = new CDReader(stream, joliet: true, hideVersions: true);
        ExtractDirectory(iso, "", destination);
    }

    /// <summary>
    /// Builds an ISO 9660 image from the contents of a directory, laid out the way PlayStation 2 discs are.
    /// </summary>
    /// <remarks>
    /// Names are stored the way PlayStation 2 discs store them: upper case, with every file name carrying an
    /// extension separator and the version suffix <c>;1</c> (for example <c>SYSTEM.CNF;1</c>). The image has no
    /// Joliet or UDF file system.
    /// </remarks>
    /// <param name="sourceDirectory">The directory whose contents become the root of the image.</param>
    /// <param name="isoPath">The image to create. An existing file is overwritten.</param>
    /// <param name="volumeIdentifier">The volume label: at most 32 characters from A-Z, 0-9 and _.</param>
    public static void Build(string sourceDirectory, string isoPath, string volumeIdentifier) =>
        Iso9660Writer.Write(sourceDirectory, isoPath, volumeIdentifier);

    private static void ExtractDirectory(CDReader iso, string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (var file in iso.GetFiles(source))
        {
            var target = Path.Combine(destination, Path.GetFileName(file));
            using (var input = iso.OpenFile(file, FileMode.Open, FileAccess.Read))
            using (var output = File.Create(target))
                input.CopyTo(output);
            File.SetLastWriteTimeUtc(target, iso.GetLastWriteTimeUtc(file));
        }

        foreach (var dir in iso.GetDirectories(source))
            ExtractDirectory(iso, dir, Path.Combine(destination, Path.GetFileName(dir)));
    }
}
