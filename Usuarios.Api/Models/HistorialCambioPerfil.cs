using System.ComponentModel.DataAnnotations;

namespace Usuarios.Api.Models;

public class HistorialCambioPerfil
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(128)]
    public string UsuarioId { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string DetalleCambio { get; set; } = string.Empty;

    public DateTime FechaCambio { get; set; } = DateTime.UtcNow;
}
