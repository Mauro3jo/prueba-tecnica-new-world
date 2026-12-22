using System.Text.Json;
namespace NewWorld.Api.Vin;
public sealed class WmiCatalog
{
    private readonly IReadOnlyDictionary<string, WmiEntry> entries;
    public WmiCatalog()
    {
        using var stream = typeof(WmiCatalog).Assembly.GetManifestResourceStream("newworld.wmi.json")
            ?? throw new InvalidOperationException("Missing embedded WMI references.");
        var values = JsonSerializer.Deserialize<WmiEntry[]>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Invalid embedded WMI references.");
        entries = values.ToDictionary(x => x.Identifier, StringComparer.Ordinal);
    }
    public ManufacturerReport Lookup(string vin)
    {
        // Low-volume identification needs both sections; never fall back to a 3-character match.
        var identifier = vin[2] == '9' ? vin[..3] + vin.Substring(11, 3) : vin[..3];
        return entries.TryGetValue(identifier, out var entry)
            ? new(identifier, "Referenced", entry.Manufacturer, entry.ReportedCountry, entry.SourceUrl, entry.RetrievedOn)
            : new(identifier, "Unknown", null, null, null, null);
    }
}
