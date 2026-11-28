using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Data;
using Notificaciones.Api.DTOs;
using Notificaciones.Api.Models;
using Notificaciones.Api.Services;

namespace Notificaciones.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "SoloServicios")]
public partial class NotificacionesController : ControllerBase
{
    private readonly NotificacionesDBContext _context;
    private readonly ISmtpService _smtpService;
    private readonly ILogger<NotificacionesController> _logger;

    public NotificacionesController(
        NotificacionesDBContext context,
        ISmtpService smtpService,
        ILogger<NotificacionesController> logger)
    {
        _context = context;
        _smtpService = smtpService;
        _logger = logger;
    }

    [HttpPost("enviar")]
    public async Task<ActionResult<EnvioResponseDto>> Enviar([FromBody] EnviarCorreoDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        // No almacenar tokens de recuperación ni códigos sensibles en NotificacionesDB
        var cuerpoSanitizado = TokenQueryRegex().Replace(dto.Cuerpo, "$1[TOKEN_OMITIDO]");

        var registro = new EnvioCorreo
        {
            Destinatario = dto.Destinatario,
            Asunto = dto.Asunto,
            Cuerpo = cuerpoSanitizado,
            Tipo = dto.Tipo,
            Estado = "Pendiente",
            FechaEnvio = DateTime.UtcNow
        };

        _context.EnviosCorreo.Add(registro);
        await _context.SaveChangesAsync();

        var (success, error) = await _smtpService.EnviarCorreoAsync(dto.Destinatario, dto.Asunto, dto.Cuerpo);

        registro.Estado = success ? "Enviado" : "Fallido";
        registro.ErrorMessage = error;
        await _context.SaveChangesAsync();

        if (!success)
        {
            _logger.LogWarning("Fallo en envío de correo {EnvioId} para {Destinatario}", registro.Id, dto.Destinatario);
            return StatusCode(StatusCodes.Status502BadGateway, new EnvioResponseDto
            {
                Exito = false,
                EnvioId = registro.Id,
                Estado = registro.Estado,
                Mensaje = "No se pudo completar el envío del correo."
            });
        }

        return Ok(new EnvioResponseDto
        {
            Exito = true,
            EnvioId = registro.Id,
            Estado = registro.Estado,
            Mensaje = "Correo enviado correctamente."
        });
    }

    [HttpGet("historial/{destinatario}")]
    public async Task<ActionResult<IEnumerable<EnvioCorreoDto>>> ObtenerHistorial(string destinatario)
    {
        var envios = await _context.EnviosCorreo
            .Where(e => e.Destinatario == destinatario)
            .OrderByDescending(e => e.FechaEnvio)
            .Select(e => new EnvioCorreoDto
            {
                Id = e.Id,
                Destinatario = e.Destinatario,
                Asunto = e.Asunto,
                Tipo = e.Tipo,
                Estado = e.Estado,
                FechaEnvio = e.FechaEnvio,
                ErrorMessage = e.ErrorMessage
            })
            .ToListAsync();

        return Ok(envios);
    }

    [HttpGet("historial")]
    public async Task<ActionResult<IEnumerable<EnvioCorreoDto>>> ObtenerTodoHistorial()
    {
        var envios = await _context.EnviosCorreo
            .OrderByDescending(e => e.FechaEnvio)
            .Take(100)
            .Select(e => new EnvioCorreoDto
            {
                Id = e.Id,
                Destinatario = e.Destinatario,
                Asunto = e.Asunto,
                Tipo = e.Tipo,
                Estado = e.Estado,
                FechaEnvio = e.FechaEnvio,
                ErrorMessage = e.ErrorMessage
            })
            .ToListAsync();

        return Ok(envios);
    }

    [GeneratedRegex(@"(token=)[^&\s""'<]+", RegexOptions.IgnoreCase)]
    private static partial Regex TokenQueryRegex();
}
