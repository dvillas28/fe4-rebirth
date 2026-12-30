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
    public void WhatTheSystemCutShortDoesNotCountAndIsRemoved()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var data = new DataInstallation(Path.Combine(root.FullName, "data"));
            data.RemoveUnused();
            // As if the game were closed at the last moment, with everything written except the final pointer.
            var id = Guid.NewGuid().ToString("N");
            var cut = Directory.CreateDirectory(Path.Combine(root.FullName, "data", id));
            File.WriteAllText(Path.Combine(cut.FullName, "file"), "partial");
            File.WriteAllText(cut.FullName + ".tmp", id);
            Assert.Null(data.Current());
            data.RemoveUnused();
            Assert.Empty(cut.Parent!.GetFileSystemInfos());

            var old = Directory.CreateDirectory(Path.Combine(cut.Parent.FullName, Guid.NewGuid().ToString("N")));
            File.WriteAllText(Path.Combine(cut.Parent.FullName, "current-v9"), old.Name);
            var current = data.Install(path => File.WriteAllText(Path.Combine(path, "file"), "complete"));
            cut.Create();
            data.RemoveUnused();
            Assert.Equal(current, data.Current());
            Assert.Equal("complete", File.ReadAllText(Path.Combine(current, "file")));
            Assert.Equal(2, cut.Parent.GetFileSystemInfos().Length);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void AFullDiskIsRecognized()
    {
        Assert.False(DataInstallation.IsDiskFull(new FileNotFoundException()));
        Assert.True(DataInstallation.IsDiskFull(new IOException("", unchecked((int)0x80070070))));
        if (OperatingSystem.IsLinux())
        {
            // A device where every write fails like that.
            Assert.True(DataInstallation.IsDiskFull(Assert.Throws<IOException>(() => File.WriteAllText("/dev/full", "x"))));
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
            File.WriteAllText(Path.Combine(root.FullName, "current-v12"), old.Name);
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
