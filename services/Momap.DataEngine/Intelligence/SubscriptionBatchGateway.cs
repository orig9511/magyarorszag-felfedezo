using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Momap.DataEngine.Intelligence;

public enum IntelligenceMode { Disabled, SubscriptionBatch, Local, Api }

public sealed record BatchTask(
    Guid JobId,
    int SchemaVersion,
    Uri SourceUrl,
    string ContentHash,
    string Evidence,
    DateTimeOffset ExpiresAt,
    string[] ExpectedFields);

public sealed record ProposedField(string Value, int Start, int Length);

public sealed record BatchResult(
    Guid JobId,
    int SchemaVersion,
    string ContentHash,
    Dictionary<string, ProposedField?> Fields);

public interface IIntelligenceGateway
{
    Task<BatchTask> ExportAsync(
        Guid jobId, Uri source, string approvedEvidence, DateTimeOffset expiresAt, CancellationToken cancellationToken);
    Task<int> ImportAsync(string resultsPath, CancellationToken cancellationToken);
    Task<BatchResult> ProposeAsync(BatchTask task, CancellationToken cancellationToken);
}

public interface IIntelligenceProvider
{
    Task<BatchResult> ProposeAsync(BatchTask task, CancellationToken cancellationToken);
}

public sealed class DisabledApiProvider : IIntelligenceProvider
{
    public Task<BatchResult> ProposeAsync(BatchTask task, CancellationToken cancellationToken) =>
        Task.FromException<BatchResult>(new InvalidOperationException("Paid API execution is disabled. No budget is reserved."));
}

public sealed class SubscriptionBatchGateway(
    string workspace,
    TimeProvider clock,
    IntelligenceMode mode = IntelligenceMode.SubscriptionBatch,
    IIntelligenceProvider? localProvider = null) : IIntelligenceGateway
{
    private const int Version = 1;
    private const int MaximumEvidenceCharacters = 16_384;
    private const int MaximumTaskBytes = 131_072;
    private const int MaximumBatchBytes = 1_048_576;
    private const int MaximumResults = 256;
    private const int PosixFileExists = 17;
    private static readonly string[] Fields = ["title", "startsAt", "endsAt", "venueName"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false,
        MaxDepth = 8
    };

    public async Task<BatchTask> ExportAsync(
        Guid jobId, Uri source, string approvedEvidence, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        RequireBatchMode();
        var task = new BatchTask(jobId, Version, source, Hash(approvedEvidence), approvedEvidence, expiresAt.ToUniversalTime(), [.. Fields]);
        ValidateTask(task, requireActive: true);
        if (!await WriteNewAsync(PathFor("tasks", jobId, "jsonl"), task, cancellationToken))
        {
            throw new InvalidDataException("A task already exists for this job.");
        }

        return task;
    }

    public async Task<BatchResult> ProposeAsync(BatchTask task, CancellationToken cancellationToken)
    {
        if (mode == IntelligenceMode.Api)
        {
            return await new DisabledApiProvider().ProposeAsync(task, cancellationToken);
        }

        if (mode != IntelligenceMode.Local || localProvider is null)
        {
            throw new InvalidOperationException("No local provider is configured for this mode.");
        }

        ValidateTask(task, requireActive: true);
        cancellationToken.ThrowIfCancellationRequested();
        var result = await localProvider.ProposeAsync(task with { ExpectedFields = [.. task.ExpectedFields] }, cancellationToken);
        Validate(result, task);
        return result;
    }

    public async Task<int> ImportAsync(string resultsPath, CancellationToken cancellationToken)
    {
        RequireBatchMode();
        var input = await ReadBoundedAsync(resultsPath, MaximumBatchBytes, cancellationToken);
        var results = new Dictionary<Guid, BatchResult>();
        foreach (var line in input.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var result = JsonSerializer.Deserialize<BatchResult>(line, JsonOptions);
            if (result is null || result.JobId == Guid.Empty || results.Count >= MaximumResults ||
                !results.TryAdd(result.JobId, result))
            {
                throw new InvalidDataException("Invalid, repeated, or excessive result records.");
            }

            var task = await ReadTaskAsync(result.JobId, cancellationToken);
            Validate(result, task);
        }

        // All rows are validated before writes. An atomic, no-overwrite write arbitrates replays,
        // including concurrent imports. A retry can complete any records left after interruption.
        var accepted = 0;
        foreach (var result in results.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = PathFor("accepted", result.JobId, "json");
            if (await WriteNewAsync(path, result, cancellationToken))
            {
                accepted++;
                continue;
            }

            var previous = JsonSerializer.Deserialize<BatchResult>(
                await ReadBoundedAsync(path, MaximumTaskBytes, cancellationToken), JsonOptions);
            if (previous is null || previous.JobId != result.JobId || previous.SchemaVersion != result.SchemaVersion ||
                previous.ContentHash != result.ContentHash || previous.Fields is null ||
                Fields.Any(field => !previous.Fields.TryGetValue(field, out var value) || value != result.Fields[field]))
            {
                throw new InvalidDataException("A different result was already accepted for this job.");
            }
        }

        return accepted;
    }

    public async Task<BatchResult> ReadAcceptedAsync(Guid jobId, CancellationToken cancellationToken)
    {
        RequireBatchMode();
        var task = await ReadTaskAsync(jobId, cancellationToken);
        var result = JsonSerializer.Deserialize<BatchResult>(
            await ReadBoundedAsync(PathFor("accepted", jobId, "json"), MaximumTaskBytes, cancellationToken), JsonOptions)
            ?? throw new InvalidDataException("The accepted result is missing.");
        Validate(result, task, requireActive: false);
        return result;
    }

    private async Task<BatchTask> ReadTaskAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var path = PathFor("tasks", jobId, "jsonl");
        if (!File.Exists(path))
        {
            throw new InvalidDataException("No exported task matches the result.");
        }

        return JsonSerializer.Deserialize<BatchTask>(await ReadBoundedAsync(path, MaximumTaskBytes, cancellationToken), JsonOptions)
            ?? throw new InvalidDataException("The exported task is missing.");
    }

    private void ValidateTask(BatchTask task, bool requireActive)
    {
        var now = clock.GetUtcNow();
        if (task.JobId == Guid.Empty || task.SchemaVersion != Version ||
            task.SourceUrl is not { IsAbsoluteUri: true, Scheme: "https" } ||
            task.SourceUrl.UserInfo.Length != 0 || task.SourceUrl.Query.Length != 0 ||
            task.SourceUrl.Fragment.Length != 0 || task.SourceUrl.AbsoluteUri.Length > 2048 ||
            string.IsNullOrWhiteSpace(task.Evidence) || task.Evidence.Length > MaximumEvidenceCharacters ||
            task.ContentHash != Hash(task.Evidence) ||
            task.ExpectedFields is null || !task.ExpectedFields.SequenceEqual(Fields, StringComparer.Ordinal) ||
            requireActive && (task.ExpiresAt <= now || task.ExpiresAt > now.AddDays(7)))
        {
            throw new InvalidDataException("Invalid batch task metadata or evidence bounds.");
        }
    }

    private void Validate(BatchResult result, BatchTask task, bool requireActive = true)
    {
        ValidateTask(task, requireActive);
        if (task.JobId != result.JobId || result.SchemaVersion != Version ||
            result.ContentHash != task.ContentHash || result.Fields is null || result.Fields.Count != Fields.Length ||
            Fields.Any(field => !result.Fields.ContainsKey(field)))
        {
            throw new InvalidDataException("Batch result does not match the task or its schema.");
        }

        foreach (var proposal in result.Fields.Values.OfType<ProposedField>())
        {
            if (string.IsNullOrWhiteSpace(proposal.Value) || proposal.Length is < 1 or > 300 ||
                proposal.Start < 0 || proposal.Start > task.Evidence.Length - proposal.Length ||
                !task.Evidence.AsSpan(proposal.Start, proposal.Length).SequenceEqual(proposal.Value.AsSpan()))
            {
                throw new InvalidDataException("Proposed value is not supported by its evidence span.");
            }
        }
    }

    private void RequireBatchMode()
    {
        if (mode != IntelligenceMode.SubscriptionBatch)
        {
            throw new InvalidOperationException("SubscriptionBatch mode is required for file exchange.");
        }
    }

    private string PathFor(string directory, Guid jobId, string extension) =>
        Path.Combine(workspace, directory, $"{jobId:D}.{extension}");

    private static string Hash(string evidence) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(evidence)));

    private static async Task<string> ReadBoundedAsync(string path, int limit, CancellationToken cancellationToken)
    {
        using var input = File.OpenRead(path);
        if (input.Length > limit)
        {
            throw new InvalidDataException("Batch file exceeds its byte limit.");
        }

        var bytes = new byte[limit + 1];
        var read = await input.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false, cancellationToken);
        if (read > limit)
        {
            throw new InvalidDataException("Batch file exceeds its byte limit.");
        }

        return new UTF8Encoding(false, true).GetString(bytes, 0, read);
    }

    private static async Task<bool> WriteNewAsync<T>(string path, T value, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(value, JsonOptions) + "\n", cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!OperatingSystem.IsWindows())
            {
                // Unix File.Move can check existence before renaming. A hard link claims the
                // destination in one operation and exposes only the complete, closed file.
                if (Link(temporary, path) == 0)
                {
                    return true;
                }

                var error = Marshal.GetLastPInvokeError();
                if (error == PosixFileExists)
                {
                    return false;
                }

                throw new IOException($"Could not publish the immutable batch file (link errno {error}).");
            }

            try
            {
                File.Move(temporary, path, overwrite: false);
                return true;
            }
            catch (IOException) when (File.Exists(path))
            {
                return false;
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    [DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int Link(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string source,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string destination);
}
