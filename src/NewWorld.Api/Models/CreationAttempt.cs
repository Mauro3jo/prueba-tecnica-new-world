namespace NewWorld.Api.Models;
public sealed class CreationAttempt
{
    public Guid ActorId { get; set; }
    public Guid Key { get; set; }
    public required string PayloadHash { get; set; }
    public Guid InspectionId { get; set; }
}
