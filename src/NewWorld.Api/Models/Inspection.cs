namespace NewWorld.Api.Models;
public enum InspectionState { Pending, Approved, Rejected }
public sealed class Inspection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Vin { get; set; }
    public InspectionState State { get; set; } = InspectionState.Pending;
    public string Observations { get; set; } = "";
    public string Differences { get; set; } = "";
    public Guid CreatedById { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public long Version { get; private set; } = 1;
}
