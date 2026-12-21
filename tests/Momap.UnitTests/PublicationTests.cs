using Momap.DataEngine.Publication;

namespace Momap.UnitTests;

public sealed class PublicationTests
{
    [Fact]
    public async Task Local_snapshot_storage_round_trips_bytes_and_rejects_path_traversal()
    {
        var root = Path.Combine(Path.GetTempPath(), $"momap-snapshot-test-{Guid.NewGuid():N}");
        var storage = new LocalSnapshotManifestStorage(root);
        var content = new byte[] { 0, 1, 2, 255 };

        try
        {
            var key = await storage.PutAsync("snapshots/version.json", content, CancellationToken.None);
            var restored = await storage.GetAsync(key, CancellationToken.None);

            Assert.Equal(content, restored);
            await Assert.ThrowsAsync<ArgumentException>(() =>
                storage.PutAsync("../outside.json", content, CancellationToken.None));
            await Assert.ThrowsAsync<ArgumentException>(() =>
                storage.GetAsync("snapshots/../outside.json", CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
