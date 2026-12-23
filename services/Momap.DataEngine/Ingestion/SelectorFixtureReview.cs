namespace Momap.DataEngine.Ingestion;

public sealed record SelectorFixtureResult(
    string FixtureHash, int Extracted, int Publishable, IReadOnlyList<string> ExtractedTitles, bool MatchesFixture);

public static class SelectorFixtureReview
{
    public static SelectorFixtureResult Evaluate(
        byte[] reviewedHtml, Uri documentUri, MunicipalSourceOptions proposal, IReadOnlyList<string> expectedTitles)
    {
        if (reviewedHtml.Length is < 1 or > 1_000_000 ||
            !documentUri.IsAbsoluteUri || documentUri.Scheme != Uri.UriSchemeHttps ||
            documentUri.UserInfo.Length != 0 || documentUri.Query.Length != 0 || documentUri.Fragment.Length != 0 ||
            !proposal.IsValid() || expectedTitles.Count is < 1 or > 100 ||
            expectedTitles.Any(title => string.IsNullOrWhiteSpace(title) || title.Length > 300))
        {
            throw new ArgumentException("Invalid selector proposal, fixture, or expectations.");
        }

        // Read one extra record so a selector that matches unrelated elements cannot pass on truncation.
        var (events, _) = MunicipalAcquisition.Extract(
            new SourcePayload(reviewedHtml, "text/html", documentUri, 0), proposal, expectedTitles.Count + 1);
        var normalized = events.Select(EventNormalizer.Normalize).ToArray();
        var titles = normalized.Select(item => item.Title).Order(StringComparer.Ordinal).ToArray();
        var publishable = normalized.Count(item => item.ReasonCodes.Count == 0);
        return new SelectorFixtureResult(
            LocalRawPayloadStore.Sha256(reviewedHtml), events.Count, publishable, titles,
            publishable == expectedTitles.Count && titles.SequenceEqual(expectedTitles.Order(StringComparer.Ordinal)));
    }
}
