using System.Text.Json;
using NewWorld.Api.Vin;
namespace NewWorld.Api.Tests;
public sealed class ReferenceCatalogTests
{
    [Fact]
    public void Offline_catalog_has_unique_bounded_public_references_and_dated_official_sources()
    {
        using var stream = typeof(WmiCatalog).Assembly.GetManifestResourceStream("newworld.wmi.json")!;
        using var json = JsonDocument.Parse(stream);
        var entries = json.RootElement.EnumerateArray().ToArray();
        Assert.Equal(17, entries.Length);
        Assert.Equal(entries.Length, entries.Select(x => x.GetProperty("identifier").GetString()).Distinct().Count());
        var catalog = new WmiCatalog();
        foreach (var entry in entries)
        {
            var id = entry.GetProperty("identifier").GetString()!;
            var uri = new Uri(entry.GetProperty("sourceUrl").GetString()!);
            Assert.Equal("https", uri.Scheme); Assert.Equal("vpic.nhtsa.dot.gov", uri.Host);
            Assert.True(DateOnly.TryParseExact(entry.GetProperty("retrievedOn").GetString(), "yyyy-MM-dd", out _));
            // The suffix is synthetic. Only the public WMI prefix participates in reference lookup.
            var first = catalog.Lookup(id + "AAAAA1AA000001");
            var second = catalog.Lookup(id + "BBBBB2BB000002");
            Assert.Equal("Referenced", first.Status); Assert.Equal(first, second);
            Assert.Equal(entry.GetProperty("manufacturer").GetString(), first.Name);
        }
        Assert.Equal("Unknown", catalog.Lookup("ZZZAAAAA1AA000001").Status);
        Assert.Equal("Unknown", catalog.Lookup("9BWAAAAA1AA000001").Status);
    }
    [Theory]
    [InlineData("9BF", "BRAZIL")]
    [InlineData("3N1", "MEXICO")]
    [InlineData("KMH", "SOUTH KOREA")]
    [InlineData("WBA", "GERMANY")]
    public void Expanded_reference_never_infers_a_regulatory_profile(string wmi, string reportedCountry)
    {
        var report = new VinDecoder(new WmiCatalog()).Decode(new(wmi + "AAAAA1AA000001")).Report!;
        Assert.Equal(reportedCountry, report.Manufacturer.ReportedCountry);
        Assert.Equal("UnknownApplicability", report.CheckDigit.Status);
        Assert.Null(report.ModelYear.Year);
    }
}
