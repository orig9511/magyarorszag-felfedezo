using System.Security.Cryptography;

namespace Momap.DataEngine.Publication;

public interface ISnapshotManifestStorage
{
    Task<string> PutAsync(string key, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);
    Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken);
}

public sealed class LocalSnapshotManifestStorage(string rootDirectory) : ISnapshotManifestStorage
{
    private readonly string _rootDirectory = Path.GetFullPath(rootDirectory);

    public async Task<string> PutAsync(
        string key,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllBytesAsync(temporaryPath, content.ToArray(), cancellationToken);
            File.Move(temporaryPath, path, overwrite: false);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }

        return key;
    }

    public async Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        return File.Exists(path)
            ? await File.ReadAllBytesAsync(path, cancellationToken)
            : null;
    }

    private string ResolvePath(string key)
    {
        if (string.IsNullOrWhiteSpace(key) ||
            key.Contains('\\', StringComparison.Ordinal) ||
            Path.IsPathRooted(key) ||
            key.Split('/').Any(segment => segment is "" or "." or ".."))
        {
            throw new ArgumentException("Snapshot key must be a normalized relative path.", nameof(key));
        }

        var path = Path.GetFullPath(Path.Combine(_rootDirectory, key.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = _rootDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? _rootDirectory
            : _rootDirectory + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new ArgumentException("Snapshot key escapes its configured storage directory.", nameof(key));
        }

        return path;
    }
}
