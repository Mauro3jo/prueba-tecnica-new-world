namespace NewWorld.Api.Models;
public enum EventKind { Created, Approved, Rejected }
public sealed class InspectionEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InspectionId { get; set; }
    public Guid ActorId { get; set; }
    public EventKind Kind { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}
