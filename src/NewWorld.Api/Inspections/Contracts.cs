using System.Text.Json.Serialization;
using NewWorld.Api.Vin;
namespace NewWorld.Api.Inspections;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateInspectionInput(string? Vin = null, string? Profile = null, string? NonApplicabilityBasis = null,
    string? DocumentManufacturer = null, string? DocumentCountry = null, int? DocumentYear = null,
    string? Observations = null, string? Differences = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DecisionInput(long Version = 0, string? Decision = null, string? Reason = null);
public sealed record InspectionMutation(Guid Id, string State, long Version);
public sealed record InspectionHistoryItem(Guid Id, string Kind, string Note, DateTimeOffset OccurredAt, Guid ActorId, string? ActorEmail);
public sealed record InspectionDetail(Guid Id, string Vin, string DecodeProfile, string NonApplicabilityBasis,
    string DocumentManufacturer, string DocumentCountry, int? DocumentYear, string Observations, string Differences,
    string State, long Version, DateTimeOffset CreatedAt, Guid CreatedById, string? CreatedByEmail,
    VinReport? Report, InspectionHistoryItem[] Events);
public sealed class InspectionConflictException : Exception;
