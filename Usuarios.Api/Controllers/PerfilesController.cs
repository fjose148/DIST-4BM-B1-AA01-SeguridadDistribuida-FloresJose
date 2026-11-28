using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Usuarios.Api.Data;
using Usuarios.Api.DTOs;
using Usuarios.Api.Models;

namespace Usuarios.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PerfilesController : ControllerBase
{
    private readonly UsuariosDBContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PerfilesController> _logger;

    public PerfilesController(
        UsuariosDBContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<PerfilesController> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost]
    [Authorize(Policy = "SoloServicios")]
    public async Task<ActionResult<PerfilDto>> CrearPerfil([FromBody] CrearPerfilDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var existe = await _context.Perfiles.AnyAsync(p => p.UsuarioId == dto.UsuarioId);
        if (existe)
            return Conflict(new { mensaje = "El perfil para este usuario ya existe." });

        var perfil = new Perfil
        {
            UsuarioId = dto.UsuarioId,
            Email = dto.Email,
            Nombres = dto.Nombres,
            Apellidos = dto.Apellidos,
            Telefono = dto.Telefono,
            Direccion = dto.Direccion,
            FechaNacimiento = dto.FechaNacimiento,
            FechaCreacion = DateTime.UtcNow,
            FechaActualizacion = DateTime.UtcNow
        };

        _context.Perfiles.Add(perfil);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(ObtenerPorUsuarioId), new { usuarioId = perfil.UsuarioId }, MapToDto(perfil));
    }

    [HttpGet("me")]
    public async Task<ActionResult<PerfilDto>> ObtenerMiPerfil()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var perfil = await _context.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == userId);
        if (perfil == null)
            return NotFound(new { mensaje = "Perfil no encontrado." });

        return Ok(MapToDto(perfil));
    }

    [HttpPut("me")]
    public async Task<ActionResult<PerfilDto>> ActualizarMiPerfil([FromBody] ActualizarPerfilDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var perfil = await _context.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == userId);
        if (perfil == null)
            return NotFound(new { mensaje = "Perfil no encontrado." });

        if (perfil.UsuarioId != userId)
            return Forbid();

        perfil.Nombres = dto.Nombres;
        perfil.Apellidos = dto.Apellidos;
        perfil.Telefono = dto.Telefono;
        perfil.Direccion = dto.Direccion;
        perfil.FechaNacimiento = dto.FechaNacimiento;
        perfil.FechaActualizacion = DateTime.UtcNow;

        _context.HistorialCambios.Add(new HistorialCambioPerfil
        {
            UsuarioId = userId,
            DetalleCambio = "Actualización de datos personales del perfil.",
            FechaCambio = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        // Aviso opcional a Notificaciones.Api sin bloquear la respuesta si falla
        await EnviarAvisoPerfilAsync(perfil.Email, perfil.Nombres);

        return Ok(MapToDto(perfil));
    }

    [HttpGet("{usuarioId}")]
    public async Task<ActionResult<PerfilDto>> ObtenerPorUsuarioId(string usuarioId)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var esAdmin = User.IsInRole("Administrador");

        if (!esAdmin && currentUserId != usuarioId)
            return Forbid();

        var perfil = await _context.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
        if (perfil == null)
            return NotFound(new { mensaje = "Perfil no encontrado." });

        return Ok(MapToDto(perfil));
    }

    [HttpGet]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IEnumerable<PerfilDto>>> ListarPerfiles()
    {
        var perfiles = await _context.Perfiles
            .OrderBy(p => p.Nombres)
            .Select(p => MapToDto(p))
            .ToListAsync();

        return Ok(perfiles);
    }

    [HttpDelete("{usuarioId}")]
    [Authorize(Policy = "SoloServicios")]
    public async Task<IActionResult> EliminarPerfil(string usuarioId)
    {
        var perfil = await _context.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
        if (perfil == null)
            return NotFound();

        _context.Perfiles.Remove(perfil);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private async Task EnviarAvisoPerfilAsync(string email, string nombres)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("NotificacionesApi");
            var token = GenerarTokenServicio();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var payload = new EnviarCorreoInternalDto
            {
                Destinatario = email,
                Asunto = "Perfil actualizado - Sistema Distribuido",
                Cuerpo = $"<p>Hola <strong>{nombres}</strong>, los datos de tu perfil han sido actualizados.</p>",
                Tipo = "AvisoPerfil"
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await client.PostAsync("api/notificaciones/enviar", content);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Notificaciones.Api respondió {StatusCode} al enviar aviso de perfil.", response.StatusCode);
            }
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Timeout al contactar Notificaciones.Api para aviso de perfil.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Notificaciones.Api no disponible al enviar aviso de perfil.");
        }
    }

    private string GenerarTokenServicio()
    {
        var secret = _configuration["JwtSettings:SecretKey"] ?? throw new InvalidOperationException("JwtSettings:SecretKey faltante.");
        var issuer = _configuration["JwtSettings:Issuer"] ?? "Auth.Api";
        var audience = _configuration["JwtSettings:Audience"] ?? "SeguridadDistribuida.Apis";

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "usuarios-api-service"),
            new Claim("Service", "true"),
            new Claim(ClaimTypes.Role, "Servicio")
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static PerfilDto MapToDto(Perfil perfil) => new()
    {
        Id = perfil.Id,
        UsuarioId = perfil.UsuarioId,
        Email = perfil.Email,
        Nombres = perfil.Nombres,
        Apellidos = perfil.Apellidos,
        Telefono = perfil.Telefono,
        Direccion = perfil.Direccion,
        FechaNacimiento = perfil.FechaNacimiento,
        FechaCreacion = perfil.FechaCreacion,
        FechaActualizacion = perfil.FechaActualizacion
    };
}
