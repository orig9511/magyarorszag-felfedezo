namespace Momap.Domain.Geography;

public sealed record GeoBounds
{
    private GeoBounds(double minLongitude, double minLatitude, double maxLongitude, double maxLatitude)
    {
        MinLongitude = minLongitude;
        MinLatitude = minLatitude;
        MaxLongitude = maxLongitude;
        MaxLatitude = maxLatitude;
    }

    public double MinLongitude { get; }
    public double MinLatitude { get; }
    public double MaxLongitude { get; }
    public double MaxLatitude { get; }

    public static GeoBounds Create(double minLongitude, double minLatitude, double maxLongitude, double maxLatitude)
    {
        if (!double.IsFinite(minLongitude) || !double.IsFinite(maxLongitude) ||
            minLongitude is < -180 or > 180 || maxLongitude is < -180 or > 180 ||
            minLongitude >= maxLongitude)
        {
            throw new ArgumentOutOfRangeException(nameof(minLongitude), "Bounds require -180 <= minLongitude < maxLongitude <= 180.");
        }

        if (!double.IsFinite(minLatitude) || !double.IsFinite(maxLatitude) ||
            minLatitude is < -90 or > 90 || maxLatitude is < -90 or > 90 ||
            minLatitude >= maxLatitude)
        {
            throw new ArgumentOutOfRangeException(nameof(minLatitude), "Bounds require -90 <= minLatitude < maxLatitude <= 90.");
        }

        return new GeoBounds(minLongitude, minLatitude, maxLongitude, maxLatitude);
    }
}
