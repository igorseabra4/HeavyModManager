using HeavyModManager.Classes;
using HeavyModManager.Mods;
using System;
using System.Globalization;
using Xunit;

namespace HeavyModManagerTest.Mods;

public class ModComparerTests
{
    private readonly Mod first;
    private readonly Mod second;

    public ModComparerTests()
    {
        first = new Mod();
        second = new Mod();
    }

    private int Compare(ModSortColumn column, bool ascending = true) => Math.Sign(new ModComparer(column, ascending).Compare(first, second));

    [Theory]
    [InlineData("alpha", "Bravo")]
    [InlineData("Charlie", "delta")]
    [InlineData("", "echo")]
    public void Compare_ByName_OrdersIgnoringCase(string firstName, string secondName)
    {
        first.ModName = firstName;
        second.ModName = secondName;

        Assert.Equal(-1, Compare(ModSortColumn.Name));
    }

    [Theory]
    [InlineData("Abe", "zed")]
    [InlineData("mira", "Zed")]
    public void Compare_ByAuthor_OrdersIgnoringCase(string firstAuthor, string secondAuthor)
    {
        first.Author = firstAuthor;
        second.Author = secondAuthor;

        Assert.Equal(-1, Compare(ModSortColumn.Author));
    }

    [Theory]
    [InlineData(GamePlatform.Unknown, GamePlatform.GameCube)]
    [InlineData(GamePlatform.GameCube, GamePlatform.PlayStation2)]
    [InlineData(GamePlatform.PlayStation2, GamePlatform.Xbox)]
    public void Compare_ByPlatform_OrdersByPlatformValue(GamePlatform firstPlatform, GamePlatform secondPlatform)
    {
        first.Platform = firstPlatform;
        second.Platform = secondPlatform;

        Assert.Equal(-1, Compare(ModSortColumn.Platform));
    }

    [Theory]
    [InlineData("1.9", "1.10")]
    [InlineData("2.0", "10.0")]
    [InlineData("1.2.3", "1.10")]
    [InlineData("0.1", "0.1.1")]
    public void Compare_ByVersion_OrdersParsedVersionsNumerically(string firstVersion, string secondVersion)
    {
        first.Version = firstVersion;
        second.Version = secondVersion;

        Assert.Equal(-1, Compare(ModSortColumn.Version));
    }

    [Theory]
    [InlineData("10.0", "beta")]
    [InlineData("2.0", "")]
    [InlineData("9.0", "9")]
    public void Compare_ByVersion_OrdersParsedBeforeUnparsed(string parsed, string unparsed)
    {
        first.Version = parsed;
        second.Version = unparsed;

        Assert.Equal(-1, Compare(ModSortColumn.Version));
    }

    [Theory]
    [InlineData("alpha", "Beta")]
    [InlineData("", "v1")]
    public void Compare_ByVersion_OrdersUnparsedAsText(string firstVersion, string secondVersion)
    {
        first.Version = firstVersion;
        second.Version = secondVersion;

        Assert.Equal(-1, Compare(ModSortColumn.Version));
    }

    [Theory]
    [InlineData("2024-01-10", "2024-03-01")]
    [InlineData("2023-12-31", "2024-01-01")]
    public void Compare_ByCreatedAt_OrdersByDate(string firstDate, string secondDate)
    {
        first.CreatedAt = DateTime.Parse(firstDate, CultureInfo.InvariantCulture);
        second.CreatedAt = DateTime.Parse(secondDate, CultureInfo.InvariantCulture);

        Assert.Equal(-1, Compare(ModSortColumn.CreatedAt));
    }

    [Theory]
    [InlineData("2024-01-10", "2024-03-01")]
    [InlineData("2023-12-31", "2024-01-01")]
    public void Compare_ByUpdatedAt_OrdersByDate(string firstDate, string secondDate)
    {
        first.UpdatedAt = DateTime.Parse(firstDate, CultureInfo.InvariantCulture);
        second.UpdatedAt = DateTime.Parse(secondDate, CultureInfo.InvariantCulture);

        Assert.Equal(-1, Compare(ModSortColumn.UpdatedAt));
    }

    [Theory]
    [InlineData(ModSortColumn.Name)]
    [InlineData(ModSortColumn.Author)]
    [InlineData(ModSortColumn.Platform)]
    [InlineData(ModSortColumn.Version)]
    [InlineData(ModSortColumn.CreatedAt)]
    [InlineData(ModSortColumn.UpdatedAt)]
    public void Compare_Descending_ReversesOrder(ModSortColumn column)
    {
        (first.ModName, second.ModName) = ("alpha", "bravo");
        (first.Author, second.Author) = ("Abe", "Zed");
        (first.Platform, second.Platform) = (GamePlatform.GameCube, GamePlatform.PlayStation2);
        (first.Version, second.Version) = ("1.9", "1.10");
        (first.CreatedAt, second.CreatedAt) = (new DateTime(2024, 1, 10), new DateTime(2024, 3, 1));
        (first.UpdatedAt, second.UpdatedAt) = (new DateTime(2024, 1, 10), new DateTime(2024, 3, 1));

        Assert.Equal(1, Compare(column, ascending: false));
    }

    [Theory]
    [InlineData(ModSortColumn.Name)]
    [InlineData(ModSortColumn.Author)]
    [InlineData(ModSortColumn.Platform)]
    [InlineData(ModSortColumn.Version)]
    [InlineData(ModSortColumn.CreatedAt)]
    [InlineData(ModSortColumn.UpdatedAt)]
    public void Compare_EqualInColumn_ReturnsZero(ModSortColumn column)
    {
        first.ModId = "alpha";
        second.ModId = "bravo";
        (first.ModName, second.ModName) = ("Same", "same");
        (first.Author, second.Author) = ("Lee", "LEE");
        first.UpdatedAt = second.UpdatedAt = first.CreatedAt = second.CreatedAt = new DateTime(2024, 1, 10);

        Assert.Equal(0, Compare(column));
    }
}
