using Diyarak.Market.Application.Moderation;

namespace Diyarak.Platform.Storage.FileSystem;

/// <summary>Reads the space of the disk that holds the photo directory.</summary>
public sealed class FileSystemStorageSpaceReader : IStorageSpaceReader
{
    private readonly string _root;

    public FileSystemStorageSpaceReader(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        _root = Path.GetFullPath(rootPath);
    }

    public StorageSpace? Read()
    {
        try
        {
            // The first photo creates the directory. Until then its nearest existing parent is on the same disk.
            string existing = _root;
            while (!Directory.Exists(existing) && Path.GetDirectoryName(existing) is { } parent)
                existing = parent;

            // Windows only knows drives; elsewhere any path stands for the volume mounted there.
            var drive = new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(existing)! : existing);
            return new StorageSpace(drive.AvailableFreeSpace, drive.TotalSize);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
