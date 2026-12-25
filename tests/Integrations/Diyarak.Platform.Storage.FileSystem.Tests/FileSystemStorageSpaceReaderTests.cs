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
}
