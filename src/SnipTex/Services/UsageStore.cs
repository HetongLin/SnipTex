using System.Text.Json;
using System.IO;
using SnipTex.Domain;

namespace SnipTex.Services;

public sealed class UsageStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnipTex");
    private string UsagePath => Path.Combine(_directory, "usage.jsonl");

    public async Task AppendAsync(UsageRecord record, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            await File.AppendAllTextAsync(UsagePath, JsonSerializer.Serialize(record) + Environment.NewLine, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<UsageRecord>> ReadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(UsagePath)) return Array.Empty<UsageRecord>();
            var records = new List<UsageRecord>();
            foreach (var line in await File.ReadAllLinesAsync(UsagePath, cancellationToken))
            {
                try
                {
                    var record = JsonSerializer.Deserialize<UsageRecord>(line);
                    if (record is not null) records.Add(record);
                }
                catch
                {
                }
            }
            return records;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<decimal> CurrentMonthCostAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var localNow = now.ToLocalTime();
        var records = await ReadAsync(cancellationToken);
        return records.Where(record =>
        {
            var local = record.TimestampUtc.ToLocalTime();
            return local.Year == localNow.Year && local.Month == localNow.Month;
        }).Sum(record => record.EstimatedCostCny);
    }

    public async Task PruneAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(UsagePath)) return;
            var cutoff = now.AddDays(-30);
            var retained = new List<string>();
            foreach (var line in await File.ReadAllLinesAsync(UsagePath, cancellationToken))
            {
                try
                {
                    var record = JsonSerializer.Deserialize<UsageRecord>(line);
                    if (record is not null && record.TimestampUtc >= cutoff) retained.Add(JsonSerializer.Serialize(record));
                }
                catch
                {
                }
            }
            await File.WriteAllLinesAsync(UsagePath, retained, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
