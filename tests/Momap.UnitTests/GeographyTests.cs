using Momap.Domain.Geography;

namespace Momap.UnitTests;

public sealed class GeographyTests
{
    [Theory]
    [InlineData(-180, -90)]
    [InlineData(180, 90)]
    [InlineData(19.04, 47.5)]
    public void GeoPoint_Create_accepts_wgs84_coordinates(double longitude, double latitude)
    {
        var point = GeoPoint.Create(longitude, latitude);

        Assert.Equal(longitude, point.Longitude);
        Assert.Equal(latitude, point.Latitude);
    }

    [Theory]
    [InlineData(-180.01, 0)]
    [InlineData(180.01, 0)]
    [InlineData(0, -90.01)]
    [InlineData(0, 90.01)]
    [InlineData(double.NaN, 0)]
    public void GeoPoint_Create_rejects_out_of_range_or_non_finite_coordinates(double longitude, double latitude)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GeoPoint.Create(longitude, latitude));
    }

    [Fact]
    public void GeoBounds_Create_requires_ordered_longitude_and_latitude_ranges()
    {
        var bounds = GeoBounds.Create(16, 45, 23, 49);

        Assert.Equal(16, bounds.MinLongitude);
        Assert.Equal(45, bounds.MinLatitude);
        Assert.Equal(23, bounds.MaxLongitude);
        Assert.Equal(49, bounds.MaxLatitude);
        Assert.Throws<ArgumentOutOfRangeException>(() => GeoBounds.Create(23, 45, 16, 49));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeoBounds.Create(16, 49, 23, 45));
    }
}
