namespace Momap.IntegrationTests;

[CollectionDefinition("PostGIS", DisableParallelization = true)]
public sealed class PostgisTestCollection : ICollectionFixture<PostgisDatabaseFixture>
{
}
