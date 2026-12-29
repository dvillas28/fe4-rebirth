using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>The pixels are compared with the original by tools/compare_windows_with_game.py.</summary>
public sealed class IconExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Fact]
    public void EveryItemHasAnIconOfTheSheet()
    {
        var (data, sheets) = fixture.Icons;

        Assert.Equal(138, data.Items.Length);
        Assert.All(data.Items, icon => Assert.True(HasPixels(sheets["items"], icon)));
        // Some share theirs, so there are fewer icons than items.
        Assert.True(data.Items.Distinct().Count() < data.Items.Length);
    }

    [Fact]
    public void EachSkillHasItsOwnIcon()
    {
        var (data, sheets) = fixture.Icons;

        Assert.Equal(20, data.Skills.Length);
        Assert.Equal(data.Skills.Length, data.Skills.DistinctBy(skill => skill.Skill).Count());
        Assert.Equal(data.Skills.Length, data.Skills.DistinctBy(skill => skill.Icon).Count());
        Assert.All(data.Skills, skill => Assert.True(HasPixels(sheets["skills"], skill.Icon)));
    }

    [Theory]
    [InlineData("options", 9)]
    [InlineData("hand", 1)]
    [InlineData("next", 2)]
    [InlineData("next-conversation", 2)]
    public void SheetsHaveTheirIcons(string name, int count)
    {
        var sheet = fixture.Icons.Sheets[name];

        Assert.All(Enumerable.Range(0, count), icon => Assert.True(HasPixels(sheet, icon)));
        Assert.All(Enumerable.Range(count, sheet.Width * sheet.Height / (IconData.Size * IconData.Size) - count), icon => Assert.False(HasPixels(sheet, icon)));
    }

    [Fact]
    public void EachTypeOfWeaponHasAnIcon()
    {
        // Outside of Assert.All, which would count a skipped test as a failure.
        var sheet = fixture.Icons.Sheets["weapon-types"];

        Assert.All(Enum.GetValues<WeaponType>(), type => Assert.True(HasPixels(sheet, (int)type)));
    }

    [Theory]
    [InlineData(0x8BBED5, "item 0")]
    [InlineData(0x8992FE, "skill 0")]
    public void UnknownPlaceStopsTheExtraction(int address, string problem) => Assert.Contains(
        problem, Assert.Throws<RomException>(() => new IconExtractor(fixture.Damaged(address, 1)).Extract()).Message);

    [Fact]
    public void WhatIsMissingStopsTheExtraction() =>
        Assert.Throws<RomException>(() => new IconExtractor(new Rom(new byte[0x100000])).Extract());

    private static bool HasPixels(Image sheet, int icon)
    {
        var (left, top) = (icon % IconData.Columns * IconData.Size, icon / IconData.Columns * IconData.Size);
        return Enumerable.Range(0, IconData.Size * IconData.Size).Any(i => sheet[left + i % IconData.Size, top + i / IconData.Size].Alpha > 0);
    }
}
