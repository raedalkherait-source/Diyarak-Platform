using Diyarak.Market.Application.Moderation;
using Xunit;

namespace Diyarak.Platform.Storage.FileSystem.Tests;

public sealed class FileSystemStorageSpaceReaderTests
{
    [Fact]
    public void Reads_the_space_of_the_disk_that_holds_the_directory()
    {
        StorageSpace? space = new FileSystemStorageSpaceReader(Path.GetTempPath()).Read();

        Assert.NotNull(space);
        Assert.InRange(space.FreeBytes, 0, space.TotalBytes);
        Assert.True(space.TotalBytes > 0);
    }

    [Fact]
    public void Reads_it_before_the_directory_exists()
    {
        string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "listings");

        StorageSpace? space = new FileSystemStorageSpaceReader(missing).Read();

        Assert.NotNull(space);
        Assert.True(space.TotalBytes > 0);
        Assert.False(Directory.Exists(missing));
    }
}
