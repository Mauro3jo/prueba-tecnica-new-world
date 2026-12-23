namespace NewWorld.Api.Vin;
public sealed record VinInput(string? Vin = null, string? Profile = null, string? NonApplicabilityBasis = null);
public sealed record VinOutcome(VinReport? Report, Dictionary<string, string[]> Errors);
public sealed record WmiEntry(string Identifier, string Manufacturer, string ReportedCountry, string SourceUrl, string RetrievedOn);
public sealed record ManufacturerReport(string Identifier, string Status, string? Name, string? ReportedCountry, string? SourceUrl, string? RetrievedOn);
public sealed record YearReport(string Status, string Code, int? Year, int[] Candidates, string ReferenceWindow, string[] Sources);
public sealed record DigitReport(string Status, string Actual, string? Expected, string? SourceUrl, string? Basis);
public sealed record VinFinding(string Code, string Message, string? SourceUrl = null);
public sealed record VinReport(string Vin, bool WasNormalized, string Profile, bool StructureValid,
    ManufacturerReport Manufacturer, YearReport ModelYear, DigitReport CheckDigit, VinFinding[] Findings, string AuthenticityNotice);
