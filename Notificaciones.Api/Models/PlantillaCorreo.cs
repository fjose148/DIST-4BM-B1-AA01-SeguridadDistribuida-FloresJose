using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.Models;

public class PlantillaCorreo
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string Tipo { get; set; } = string.Empty;

    [Required]
    [MaxLength(256)]
    public string Asunto { get; set; } = string.Empty;

    [Required]
    public string CuerpoTemplate { get; set; } = string.Empty;
}
