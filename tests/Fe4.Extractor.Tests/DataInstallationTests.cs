using Fe4.Extractor;

namespace Fe4.Extractor.Tests;

public sealed class DataInstallationTests
{
    [Fact]
    public void CleanupFailurePreservesTheExtractionError()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var data = new DataInstallation(root.FullName);
            Assert.Throws<InvalidDataException>(() => data.Install(path =>
            {
                Directory.Delete(path);
                throw new InvalidDataException();
            }));
            Assert.Null(data.Current());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void OnlyCompletedInstallationsOfTheCurrentVersionAreVisible()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var data = new DataInstallation(root.FullName);
            var old = Directory.CreateDirectory(Path.Combine(root.FullName, Guid.NewGuid().ToString("N")));
            File.WriteAllText(Path.Combine(root.FullName, "current-v11"), old.Name);
            Assert.Null(data.Current());
            Assert.Throws<IOException>(() => data.Install(_ => throw new IOException()));
            Assert.Null(new DataInstallation(root.FullName).Current());
            Assert.Single(root.GetDirectories());

            var first = data.Install(path => File.WriteAllText(Path.Combine(path, "file"), "complete"));
            Assert.Throws<IOException>(() => data.Install(path =>
            {
                File.WriteAllText(Path.Combine(path, "file"), "partial");
                Assert.Equal(first, data.Current());
                throw new IOException();
            }));
            Assert.Equal(first, new DataInstallation(root.FullName).Current());
            Assert.Equal(2, root.GetDirectories().Length);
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
