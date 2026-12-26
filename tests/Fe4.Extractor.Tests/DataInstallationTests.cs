using Fe4.Extractor;

namespace Fe4.Extractor.Tests;

public sealed class DataInstallationTests
{
    [Fact]
    public void OnlyCompletedInstallationsOfTheCurrentVersionAreVisible()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var data = new DataInstallation(root.FullName);
            var old = Directory.CreateDirectory(Path.Combine(root.FullName, Guid.NewGuid().ToString("N")));
            File.WriteAllText(Path.Combine(root.FullName, "current-v0"), old.Name);
            Assert.Null(data.Current());
            var first = data.Install(path => File.WriteAllText(Path.Combine(path, "file"), "complete"));
            Assert.Throws<IOException>(() => data.Install(path =>
            {
                File.WriteAllText(Path.Combine(path, "file"), "partial");
                Assert.Equal(first, data.Current());
                throw new IOException();
            }));
            Assert.Equal(first, new DataInstallation(root.FullName).Current());
            var next = data.Install(_ => { });
            Assert.NotEqual(first, next);
            Assert.Equal(next, data.Current());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
