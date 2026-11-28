using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Models;

public class ApplicationUser : IdentityUser
{
    public string Nombres { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
    public string? GoogleSub { get; set; }
    public string? TwoFactorSecret { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
