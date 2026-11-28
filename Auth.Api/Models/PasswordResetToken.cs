using System.ComponentModel.DataAnnotations;

namespace Auth.Api.Models;

public class PasswordResetToken
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string UsuarioId { get; set; } = string.Empty;

    [Required]
    [MaxLength(128)]
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiraEn { get; set; }

    public bool Usado { get; set; } = false;

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
