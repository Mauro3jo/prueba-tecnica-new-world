using NewWorld.Api.Vin;
namespace NewWorld.Api.Tests;
public sealed class VinDecoderTests
{
    private readonly VinDecoder decoder = new(new WmiCatalog());
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("SHORT")]
    [InlineData("AAAAAAAAAAAAAAAAAA")]
    [InlineData("AAAAAAAAIAAAAAAAA")]
    [InlineData("AAAAAAAAOAAAAAAAA")]
    [InlineData("AAAAAAAAQAAAAAAAA")]
    [InlineData("AAAAAAAA-AAAAAAAA")]
    [InlineData("AAAAAAAA AAAAAAAA")]
    [InlineData("AAAAAAAAＡAAAAAAAA")]
    [InlineData("AAAAAAAAKAAAAAAAA")]
    public void Invalid_input_has_field_error_without_partial_report(string? vin)
    {
        var result = decoder.Decode(new(vin));
        Assert.Null(result.Report); Assert.True(result.Errors.ContainsKey("vin"));
    }
    [Fact]
    public void Length_and_character_errors_are_both_preserved_for_the_same_field()
    {
        var messages = decoder.Decode(new("short")).Errors["vin"];
        Assert.Contains(messages, x => x.Contains("17 caracteres"));
        Assert.Contains(messages, x => x.Contains("sin I, O ni Q"));
    }
    [Fact]
    public void ASCII_normalization_is_visible_and_does_not_infer_US_from_known_WMI()
    {
        var report = decoder.Decode(new(" \t1hgzzzaa8tz000001\r\n")).Report!;
        Assert.Equal("1HGZZZAA8TZ000001", report.Vin);
        Assert.True(report.WasNormalized); Assert.True(report.StructureValid);
        Assert.Equal("Referenced", report.Manufacturer.Status);
        Assert.Equal("AMERICAN HONDA MOTOR CO., INC.", report.Manufacturer.Name);
        Assert.Equal("UNITED STATES (USA)", report.Manufacturer.ReportedCountry);
        Assert.Equal("UnknownApplicability", report.CheckDigit.Status);
        Assert.Null(report.CheckDigit.Expected);
        Assert.Equal("NotEvaluated", report.ModelYear.Status);
        Assert.Contains("no certifica", report.AuthenticityNotice);
    }
    [Fact]
    public void Unknown_WMI_does_not_invalidate_structure_or_invent_country()
    {
        var report = decoder.Decode(new("ZZZAAAAA1AA000001")).Report!;
        Assert.True(report.StructureValid); Assert.Equal("Unknown", report.Manufacturer.Status);
        Assert.Null(report.Manufacturer.Name); Assert.Null(report.Manufacturer.ReportedCountry);
        Assert.Contains(report.Findings, x => x.Code == "WMI_NOT_IN_CATALOG");
    }
    [Fact]
    public void Low_volume_candidate_preserves_extended_identifier_without_prefix_fallback()
    {
        var report = decoder.Decode(new("1H9AAAAA0AA123456")).Report!;
        Assert.Equal("1H9123", report.Manufacturer.Identifier);
        Assert.Equal("Unknown", report.Manufacturer.Status);
    }
    [Theory]
    [InlineData("AAAAAAAA1AAAAAAAA", "1")]
    [InlineData("ABAAAABAXAAAAAAAA", "X")]
    [InlineData("1HGZZZAA8TZ000001", "8")]
    public void Synthetic_vectors_match_integer_mod11_digit(string vin, string expected)
    {
        var report = decoder.Decode(new(vin, "us")).Report!;
        Assert.Equal("Matches", report.CheckDigit.Status); Assert.Equal(expected, report.CheckDigit.Expected);
    }
    [Fact]
    public void Check_digit_mismatch_is_a_contextual_finding_not_a_request_or_authenticity_verdict()
    {
        var result = decoder.Decode(new("1HGZZZAA0TZ000001", "us"));
        Assert.Empty(result.Errors); Assert.Equal("Mismatch", result.Report!.CheckDigit.Status);
        Assert.Equal("8", result.Report.CheckDigit.Expected);
        Assert.Contains(result.Report.Findings, x => x.Code == "CHECK_DIGIT_MISMATCH");
        Assert.Contains("no certifica", result.Report.AuthenticityNotice);
    }
    [Fact]
    public void Cycle_stays_ambiguous_without_confirmed_light_vehicle_profile()
    {
        var year = decoder.Decode(new("1HGZZZAA8TZ000001", "us")).Report!.ModelYear;
        Assert.Null(year.Year); Assert.Equal(new[] { 1996, 2026 }, year.Candidates);
        Assert.Equal("AmbiguousWithinReferenceWindow", year.Status);
    }
    [Theory]
    [InlineData("1HGZZZAA8TZ000001", 2026)]
    [InlineData("1HGZZZ1A8TZ000001", 1996)]
    [InlineData("ZZZAAAAA1AA000001", 2010)]
    [InlineData("ZZZAAA1A1AA000001", 1980)]
    public void Seventh_position_resolves_only_declared_class_and_period(string vin, int expected)
    {
        var year = decoder.Decode(new(vin, "us-light-1980-2039")).Report!.ModelYear;
        Assert.Equal(expected, year.Year); Assert.Equal("ResolvedForDeclaredContext", year.Status);
    }
    [Theory]
    [InlineData('0')]
    [InlineData('U')]
    [InlineData('Z')]
    public void Unmapped_year_is_preserved_as_unknown(char code)
    {
        var vin = "1HGZZZAA8" + code + "Z000001";
        var year = decoder.Decode(new(vin, "us")).Report!.ModelYear;
        Assert.Null(year.Year); Assert.Empty(year.Candidates); Assert.Equal("UnknownCode", year.Status);
    }
    [Fact]
    public void Declared_non_requirement_needs_basis_and_never_runs_US_digit_or_year()
    {
        Assert.True(decoder.Decode(new("1HGZZZAA0TZ000001", "declared-not-required")).Errors.ContainsKey("nonApplicabilityBasis"));
        var report = decoder.Decode(new("1HGZZZAA0TZ000001", "declared-not-required", "Documento sintético de no exigencia: ejercicio de prueba.")).Report!;
        Assert.Equal("NotRequiredDeclared", report.CheckDigit.Status); Assert.Null(report.CheckDigit.Expected);
        Assert.Equal("NotEvaluated", report.ModelYear.Status);
    }
    [Fact]
    public void Unknown_profile_and_invalid_vin_are_reported_together()
    {
        var result = decoder.Decode(new("short", "made-up"));
        Assert.True(result.Errors.ContainsKey("vin")); Assert.True(result.Errors.ContainsKey("profile"));
    }
    [Fact]
    public void US_numeric_suffix_rule_is_a_report_finding_without_affecting_unknown_context()
    {
        Assert.Contains(decoder.Decode(new("AAAAAAAA1AAAAAAAA", "us-light-1980-2039")).Report!.Findings, x => x.Code == "US_NUMERIC_SUFFIX_REQUIRED");
        Assert.DoesNotContain(decoder.Decode(new("AAAAAAAA1AAAAAAAA")).Report!.Findings, x => x.Code == "US_NUMERIC_SUFFIX_REQUIRED");
    }
    [Theory]
    [InlineData("1HGZZZAA8TZ000001", "AMERICAN HONDA MOTOR CO., INC.", "UNITED STATES (USA)")]
    [InlineData("JTDZZZAA0TZ000001", "TOYOTA MOTOR CORPORATION", "JAPAN")]
    [InlineData("3VWZZZAA0TZ000001", "VOLKSWAGEN DE MEXICO SA DE CV", "MEXICO")]
    [InlineData("WVWZZZAA0TZ000001", "VOLKSWAGEN AG", "GERMANY")]
    public void References_have_official_source_and_fixed_retrieval_date(string vin, string name, string country)
    {
        var reference = decoder.Decode(new(vin)).Report!.Manufacturer;
        Assert.Equal(name, reference.Name); Assert.Equal(country, reference.ReportedCountry);
        Assert.StartsWith("https://vpic.nhtsa.dot.gov/api/", reference.SourceUrl!);
        Assert.Equal("2026-12-22", reference.RetrievedOn);
    }
}
