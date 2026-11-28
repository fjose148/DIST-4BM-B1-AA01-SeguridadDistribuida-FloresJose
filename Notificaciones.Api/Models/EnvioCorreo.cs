using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.Models;

public class EnvioCorreo
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(256)]
    public string Destinatario { get; set; } = string.Empty;

    [Required]
    [MaxLength(256)]
    public string Asunto { get; set; } = string.Empty;

    [Required]
    public string Cuerpo { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string Tipo { get; set; } = string.Empty; // Bienvenida, Recuperacion, AvisoPerfil, Aviso2FA

    [Required]
    [MaxLength(30)]
    public string Estado { get; set; } = "Pendiente"; // Pendiente, Enviado, Fallido

    public DateTime FechaEnvio { get; set; } = DateTime.UtcNow;

    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }
}
