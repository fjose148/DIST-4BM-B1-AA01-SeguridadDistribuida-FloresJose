using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.DTOs;

public class EnviarCorreoDto
{
    [Required]
    [EmailAddress]
    public string Destinatario { get; set; } = string.Empty;

    [Required]
    [MaxLength(256)]
    public string Asunto { get; set; } = string.Empty;

    [Required]
    public string Cuerpo { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string Tipo { get; set; } = "General";
}

public class EnvioCorreoDto
{
    public int Id { get; set; }
    public string Destinatario { get; set; } = string.Empty;
    public string Asunto { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public DateTime FechaEnvio { get; set; }
    public string? ErrorMessage { get; set; }
}

public class EnvioResponseDto
{
    public bool Exito { get; set; }
    public int EnvioId { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
}
