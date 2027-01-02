namespace Fe4.Extractor.Tests;

public sealed class ProjectNagaTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [Theory]
    [InlineData("PATCH")]
    [InlineData("PK\x03\x04")]
    public void CopierHeaderDoesNotChangeTheTypeOfTheEnglishRom(string signature)
    {
        var header = new byte[512];
        System.Text.Encoding.ASCII.GetBytes(signature, header);
        byte[] file = [.. header, .. fixture.Translation.FileBytes(0, 0x800000)];

        var selected = ProjectNaga.Read(file, "This file");

        Assert.Equal(SupportedRoms.ProjectNagaSha1, selected.Resolve(fixture.Original).Sha1);
    }
}
