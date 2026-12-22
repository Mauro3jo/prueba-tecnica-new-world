using Microsoft.AspNetCore.Identity;
namespace NewWorld.Api.Data;
public sealed class AppUser : IdentityUser<Guid>
{
    public AppUser() { Id = Guid.NewGuid(); }
}
