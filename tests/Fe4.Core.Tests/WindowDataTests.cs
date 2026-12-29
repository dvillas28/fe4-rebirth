using Fe4.Core.Data;

namespace Fe4.Core.Tests;

public sealed class WindowDataTests : IDisposable
{
    private static readonly WindowData Example = new(
        [new WindowPicture("menu", 16, [WindowData.Plain, "own"])],
        [new WindowShade("fight", [0, 1, WindowShade.Darkest])],
        [new WindowText("menu", "#010203", "#040506", "#070809")],
        [new ArmyColors(6, 3)]);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    private string File => Path.Combine(_folder.FullName, "windows.json");

    public static TheoryData<string, WindowData> InvalidData => new()
    {
        { "picture", Example with { Pictures = [] } },
        { "picture", Example with { Pictures = [new WindowPicture("", 0, [WindowData.Plain])] } },
        { "picture", Example with { Pictures = [new WindowPicture("menu", -1, [WindowData.Plain])] } },
        { "picture", Example with { Pictures = [new WindowPicture("menu", 0, [])] } },
        { "picture", Example with { Pictures = [new WindowPicture("menu", 0, [""])] } },
        { "shade", Example with { Shades = null! } },
        { "shade", Example with { Shades = [new WindowShade("fight", [])] } },
        { "shade", Example with { Shades = [new WindowShade("fight", [WindowShade.Darkest + 1])] } },
        { "stroke", Example with { Texts = [new WindowText("menu", "#010203", null!, "#070809")] } },
        { "army", Example with { Armies = [] } },
        { "army", Example with { Armies = [new ArmyColors(-1, 0)] } },
    };

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SavedDataLoadsTheSame()
    {
        Example.Save(_folder.FullName);

        Assert.Equivalent(Example, WindowData.Load(_folder.FullName), strict: true);
    }

    [Theory]
    [MemberData(nameof(InvalidData), DisableDiscoveryEnumeration = true)]
    public void InvalidDataIsRejected(string problem, WindowData data)
    {
        data.Save(_folder.FullName);

        var error = Assert.Throws<InvalidDataException>(() => WindowData.Load(_folder.FullName));

        Assert.Contains(problem, error.Message);
        Assert.Contains("Run the extractor again", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    public void DamagedFilesAreExplained(string text)
    {
        System.IO.File.WriteAllText(File, text);

        Assert.Contains("Run the extractor again", Assert.Throws<InvalidDataException>(() => WindowData.Load(_folder.FullName)).Message);
    }

    [Fact]
    public void MissingFieldsAreNamed()
    {
        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["pictures"]![0], "margin", () => WindowData.Load(_folder.FullName));

        Example.Save(_folder.FullName);
        MissingField.Check(File, json => json["armies"]![0], "emblem", () => WindowData.Load(_folder.FullName));
    }
}
