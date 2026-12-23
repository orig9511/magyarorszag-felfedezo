using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Momap.DataEngine.Ingestion;

public enum CandidateGeography { Budapest, Debrecen }
public enum CandidatePublisher { Municipality, Organizer }

public sealed record CandidateRight(
    SourceRightStatus Decision = SourceRightStatus.Pending,
    Uri? EvidenceUrl = null,
    string? Reviewer = null,
    DateTimeOffset? ReviewedAt = null);

public sealed record CandidateSubmission(
    string Id,
    SourceCandidate Candidate,
    CandidateGeography Geography,
    CandidatePublisher Publisher,
    string DocumentHash,
    DateTimeOffset RecordedAt)
{
    public CandidateRight Access { get; } = new();
    public CandidateRight Extraction { get; } = new();
    public CandidateRight Storage { get; } = new();
    public CandidateRight Republication { get; } = new();
}

// The inbox records immutable offline observations. The live registry never reads it.
public sealed class SourceCandidateInbox(string directory, TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public async Task<int> RecordAsync(
        ReadOnlyMemory<byte> document,
        Uri evidenceUrl,
        bool html,
        CandidateGeography geography,
        CandidatePublisher publisher,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(geography) || !Enum.IsDefined(publisher) || document.Length > 1_000_000)
        {
            throw new ArgumentException("Invalid candidate scope or document length.");
        }

        var candidates = html ? SourceDiscovery.FromHtml(document, evidenceUrl) : SourceDiscovery.FromSitemap(document.ToArray(), evidenceUrl);
        var hash = LocalRawPayloadStore.Sha256(document.Span);
        var recordedAt = clock.GetUtcNow();
        var written = 0;
        Directory.CreateDirectory(directory);
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = LocalRawPayloadStore.Sha256(Encoding.UTF8.GetBytes(
                $"{candidate.Url.AbsoluteUri}\n{candidate.EvidenceUrl.AbsoluteUri}\n{candidate.Kind}\n{geography}\n{publisher}\n{hash}"));
            var path = Path.Combine(directory, id + ".json");
            if (File.Exists(path))
            {
                continue;
            }

            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(
                    new CandidateSubmission(id, candidate, geography, publisher, hash, recordedAt), JsonOptions), cancellationToken);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    File.Move(temporary, path, overwrite: false);
                    written++;
                }
                catch (IOException) when (File.Exists(path))
                {
                    // Another operator recorded the same observation.
                }
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        return written;
    }
}
