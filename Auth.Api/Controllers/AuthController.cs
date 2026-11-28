using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Auth.Api.Data;
using Auth.Api.DTOs;
using Auth.Api.Models;
using Auth.Api.Services;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly AuthDBContext _context;
    private readonly IJwtService _jwtService;
    private readonly ITwoFactorService _twoFactorService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        AuthDBContext context,
        IJwtService jwtService,
        ITwoFactorService twoFactorService,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _jwtService = jwtService;
        _twoFactorService = twoFactorService;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var existingUser = await _userManager.FindByEmailAsync(dto.Email);
        if (existingUser != null)
            return BadRequest(new AuthResponseDto { Exito = false, Mensaje = "El correo ya se encuentra registrado." });

        var user = new ApplicationUser
        {
            UserName = dto.Email,
            Email = dto.Email,
            Nombres = dto.Nombres,
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, dto.Password);
        if (!createResult.Succeeded)
        {
            return BadRequest(new
            {
                Exito = false,
                Mensaje = "No se pudo completar el registro.",
                Errores = createResult.Errors.Select(e => e.Description)
            });
        }

        await _userManager.AddToRoleAsync(user, "Cliente");

        // Paso distribuido obligatorio: crear perfil en Usuarios.Api
        var (perfilOk, statusCode, errorTipo, errorMsg) = await CrearPerfilEnUsuariosApiAsync(user, dto.Apellidos, dto.Telefono, dto.Direccion);
        if (!perfilOk)
        {
            // Compensación: la cuenta NO debe quedar activa si el perfil obligatorio falló
            user.Activo = false;
            await _userManager.UpdateAsync(user);

            _logger.LogWarning("Registro incompleto para {UserId}: Usuarios.Api falló ({ErrorTipo}). Cuenta marcada como inactiva.", user.Id, errorTipo);

            return StatusCode(statusCode, new
            {
                Exito = false,
                CuentaPendiente = true,
                TipoError = errorTipo,
                Mensaje = errorMsg
            });
        }

        // Paso distribuido: enviar correo de bienvenida mediante Notificaciones.Api (no bloqueante si falla)
        await EnviarCorreoAsync(
            user.Email!,
            "Bienvenido al Sistema Distribuido",
            $"<h2>Bienvenido, {user.Nombres}</h2><p>Tu cuenta con rol <strong>Cliente</strong> ha sido registrada exitosamente.</p>",
            "Bienvenida");

        var roles = await _userManager.GetRolesAsync(user);
        var (token, expiration) = _jwtService.GenerateUserToken(user, roles);

        return Ok(new AuthResponseDto
        {
            Exito = true,
            Token = token,
            ExpiraEn = expiration,
            Mensaje = "Usuario registrado exitosamente.",
            Usuario = MapUserInfo(user, roles)
        });
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null)
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "Credenciales inválidas." });

        if (!user.Activo)
            return StatusCode(StatusCodes.Status403Forbidden, new AuthResponseDto { Exito = false, Mensaje = "La cuenta se encuentra deshabilitada o pendiente de activación." });

        var signInResult = await _signInManager.CheckPasswordSignInAsync(user, dto.Password, lockoutOnFailure: true);
        if (signInResult.IsLockedOut)
            return StatusCode(StatusCodes.Status423Locked, new AuthResponseDto { Exito = false, Mensaje = "Cuenta bloqueada temporalmente por múltiples intentos fallidos." });

        if (!signInResult.Succeeded)
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "Credenciales inválidas." });

        if (user.TwoFactorEnabled)
        {
            return Ok(new AuthResponseDto
            {
                Exito = false,
                RequiereTwoFactor = true,
                Mensaje = "Se requiere código de verificación 2FA en /api/auth/login-2fa."
            });
        }

        var roles = await _userManager.GetRolesAsync(user);
        var (token, expiration) = _jwtService.GenerateUserToken(user, roles);

        return Ok(new AuthResponseDto
        {
            Exito = true,
            Token = token,
            ExpiraEn = expiration,
            Mensaje = "Inicio de sesión exitoso.",
            Usuario = MapUserInfo(user, roles)
        });
    }

    [HttpPost("login-2fa")]
    public async Task<ActionResult<AuthResponseDto>> Login2FA([FromBody] Login2FADto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null || !user.Activo)
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "Credenciales inválidas." });

        var signInResult = await _signInManager.CheckPasswordSignInAsync(user, dto.Password, lockoutOnFailure: true);
        if (signInResult.IsLockedOut)
            return StatusCode(StatusCodes.Status423Locked, new AuthResponseDto { Exito = false, Mensaje = "Cuenta bloqueada temporalmente por intentos fallidos." });

        if (!signInResult.Succeeded)
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "Credenciales inválidas." });

        if (!user.TwoFactorEnabled || string.IsNullOrEmpty(user.TwoFactorSecret))
            return BadRequest(new AuthResponseDto { Exito = false, Mensaje = "El usuario no tiene 2FA habilitado." });

        if (!_twoFactorService.VerifyCode(user.TwoFactorSecret, dto.TwoFactorCode))
        {
            await _userManager.AccessFailedAsync(user);
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "Código 2FA inválido." });
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        var roles = await _userManager.GetRolesAsync(user);
        var (token, expiration) = _jwtService.GenerateUserToken(user, roles);

        return Ok(new AuthResponseDto
        {
            Exito = true,
            Token = token,
            ExpiraEn = expiration,
            Mensaje = "Inicio de sesión con 2FA exitoso.",
            Usuario = MapUserInfo(user, roles)
        });
    }

    [HttpGet("google-login")]
    public IActionResult GoogleLogin()
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(GoogleCallback))
        };
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    [HttpGet("google-callback")]
    public async Task<IActionResult> GoogleCallback()
    {
        var authResult = await HttpContext.AuthenticateAsync("ExternalCookie");
        if (!authResult.Succeeded || authResult.Principal == null)
        {
            return Redirect("/index.html?error=" + Uri.EscapeDataString("Autenticación externa con Google fallida."));
        }

        var sub = authResult.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = authResult.Principal.FindFirstValue(ClaimTypes.Email);
        var name = authResult.Principal.FindFirstValue(ClaimTypes.Name) ?? email ?? "Usuario Google";

        await HttpContext.SignOutAsync("ExternalCookie");

        if (string.IsNullOrEmpty(sub) || string.IsNullOrEmpty(email))
        {
            return Redirect("/index.html?error=" + Uri.EscapeDataString("Google no devolvió identificador sub o correo."));
        }

        var (ok, token, errorMsg) = await ProcessGoogleUserAsync(sub, email, name);
        if (!ok || token == null)
        {
            return Redirect("/index.html?error=" + Uri.EscapeDataString(errorMsg ?? "No se pudo iniciar sesión con Google."));
        }

        return Redirect("/index.html#token=" + Uri.EscapeDataString(token));
    }

    [HttpPost("google-token")]
    public async Task<ActionResult<AuthResponseDto>> GoogleToken([FromBody] GoogleTokenDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var googleClientId = _configuration["GoogleSettings:ClientId"];
        if (string.IsNullOrWhiteSpace(googleClientId))
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthResponseDto { Exito = false, Mensaje = "GoogleSettings:ClientId no configurado." });

        GoogleJsonWebSignature.Payload payload;
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = new[] { googleClientId }
            };
            payload = await GoogleJsonWebSignature.ValidateAsync(dto.IdToken, settings);
        }
        catch (InvalidJwtException)
        {
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "ID token de Google inválido o expirado." });
        }
        catch (Exception)
        {
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "No se pudo validar el token de Google." });
        }

        if (!payload.EmailVerified)
            return Unauthorized(new AuthResponseDto { Exito = false, Mensaje = "El correo de Google no está verificado." });

        var (ok, token, errorMsg) = await ProcessGoogleUserAsync(payload.Subject, payload.Email, payload.Name ?? payload.Email);
        if (!ok || token == null)
            return StatusCode(StatusCodes.Status403Forbidden, new AuthResponseDto { Exito = false, Mensaje = errorMsg ?? "Acceso denegado." });

        var user = await _userManager.Users.FirstAsync(u => u.GoogleSub == payload.Subject);
        var roles = await _userManager.GetRolesAsync(user);

        return Ok(new AuthResponseDto
        {
            Exito = true,
            Token = token,
            ExpiraEn = DateTime.UtcNow.AddMinutes(60),
            Mensaje = "Autenticación con Google exitosa.",
            Usuario = MapUserInfo(user, roles)
        });
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        const string genericMessage = "Si el correo existe en el sistema, recibirás instrucciones para restablecer tu contraseña.";

        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null || !user.Activo)
        {
            return Ok(new { Exito = true, Mensaje = genericMessage });
        }

        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Convert.ToBase64String(rawBytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
        var tokenHash = HashToken(rawToken);

        var resetEntity = new PasswordResetToken
        {
            UsuarioId = user.Id,
            TokenHash = tokenHash,
            ExpiraEn = DateTime.UtcNow.AddHours(1),
            Usado = false,
            FechaCreacion = DateTime.UtcNow
        };

        _context.PasswordResetTokens.Add(resetEntity);
        await _context.SaveChangesAsync();

        var publicUrl = (_configuration["Servicios:AuthPublicUrl"] ?? "https://localhost:7004").TrimEnd('/');
        var resetLink = $"{publicUrl}/reset-password.html?token={Uri.EscapeDataString(rawToken)}";

        var enviado = await EnviarCorreoAsync(
            user.Email!,
            "Recuperación de contraseña - Sistema Distribuido",
            $"<p>Hola {user.Nombres},</p><p>Haz clic en el siguiente enlace para restablecer tu contraseña (válido por 1 hora):</p><p><a href=\"{resetLink}\">Restablecer contraseña</a></p>",
            "Recuperacion");

        if (!enviado)
        {
            _logger.LogError("Fallo al enviar correo de recuperación para usuario {UserId}. Token no divulgado.", user.Id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                Exito = false,
                Mensaje = "No se pudo enviar el correo de recuperación en este momento. Intenta nuevamente más tarde."
            });
        }

        return Ok(new { Exito = true, Mensaje = genericMessage });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var tokenHash = HashToken(dto.Token);
        var resetRecord = await _context.PasswordResetTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

        if (resetRecord == null || resetRecord.Usado || resetRecord.ExpiraEn <= DateTime.UtcNow)
        {
            return BadRequest(new { Exito = false, Mensaje = "El token de recuperación es inválido, está vencido o ya fue utilizado." });
        }

        var user = await _userManager.FindByIdAsync(resetRecord.UsuarioId);
        if (user == null || !user.Activo)
        {
            return BadRequest(new { Exito = false, Mensaje = "No se pudo restablecer la contraseña." });
        }

        var identityToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, identityToken, dto.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                Exito = false,
                Mensaje = "La nueva contraseña no cumple con las políticas de seguridad.",
                Errores = result.Errors.Select(e => e.Description)
            });
        }

        resetRecord.Usado = true;
        await _context.SaveChangesAsync();

        return Ok(new { Exito = true, Mensaje = "Contraseña restablecida correctamente." });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId != null ? await _userManager.FindByIdAsync(userId) : null;
        if (user == null)
            return Unauthorized();

        var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                Exito = false,
                Mensaje = "La contraseña actual es incorrecta o la nueva contraseña no es válida.",
                Errores = result.Errors.Select(e => e.Description)
            });
        }

        return Ok(new { Exito = true, Mensaje = "Contraseña actualizada correctamente." });
    }

    [Authorize]
    [HttpPost("2fa/enable")]
    public async Task<ActionResult<TwoFactorEnableDto>> Enable2FA()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId != null ? await _userManager.FindByIdAsync(userId) : null;
        if (user == null)
            return Unauthorized();

        var secret = _twoFactorService.GenerateSecret();
        user.TwoFactorSecret = secret;
        await _userManager.UpdateAsync(user);

        var qrUri = _twoFactorService.GenerateQrCodeUri(user.Email!, secret);
        var qrBase64 = _twoFactorService.GenerateQrCodeBase64(qrUri);

        return Ok(new TwoFactorEnableDto
        {
            Secret = secret,
            QrCodeUri = qrUri,
            QrCodeBase64 = qrBase64
        });
    }

    [Authorize]
    [HttpPost("2fa/verify")]
    public async Task<IActionResult> Verify2FA([FromBody] TwoFactorVerifyDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId != null ? await _userManager.FindByIdAsync(userId) : null;
        if (user == null)
            return Unauthorized();

        if (string.IsNullOrEmpty(user.TwoFactorSecret))
            return BadRequest(new { Exito = false, Mensaje = "Primero debes iniciar la activación de 2FA." });

        if (!_twoFactorService.VerifyCode(user.TwoFactorSecret, dto.Code))
            return BadRequest(new { Exito = false, Mensaje = "Código TOTP inválido." });

        user.TwoFactorEnabled = true;
        await _userManager.UpdateAsync(user);

        await EnviarCorreoAsync(
            user.Email!,
            "2FA Habilitado - Sistema Distribuido",
            $"<p>Hola {user.Nombres}, se ha habilitado la autenticación de dos factores (2FA) en tu cuenta.</p>",
            "Aviso2FA");

        return Ok(new { Exito = true, Mensaje = "Autenticación de dos factores habilitada." });
    }

    [Authorize]
    [HttpPost("2fa/disable")]
    public async Task<IActionResult> Disable2FA()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId != null ? await _userManager.FindByIdAsync(userId) : null;
        if (user == null)
            return Unauthorized();

        user.TwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        await _userManager.UpdateAsync(user);

        await EnviarCorreoAsync(
            user.Email!,
            "2FA Deshabilitado - Sistema Distribuido",
            $"<p>Hola {user.Nombres}, se ha deshabilitado la autenticación de dos factores (2FA) en tu cuenta.</p>",
            "Aviso2FA");

        return Ok(new { Exito = true, Mensaje = "Autenticación de dos factores deshabilitada." });
    }

    [Authorize(Roles = "Administrador")]
    [HttpGet("users")]
    public async Task<ActionResult<IEnumerable<UserInfoDto>>> ListarUsuarios()
    {
        var users = await _userManager.Users.OrderBy(u => u.Email).ToListAsync();
        var list = new List<UserInfoDto>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            list.Add(MapUserInfo(u, roles));
        }
        return Ok(list);
    }

    [Authorize(Roles = "Administrador")]
    [HttpPut("users/{id}/role")]
    public async Task<IActionResult> CambiarRol(string id, [FromBody] UpdateRoleDto dto)
    {
        if (dto.Role != "Administrador" && dto.Role != "Cliente")
            return BadRequest(new { Exito = false, Mensaje = "Rol inválido. Use 'Administrador' o 'Cliente'." });

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
            return NotFound(new { Exito = false, Mensaje = "Usuario no encontrado." });

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Contains("Administrador") && dto.Role != "Administrador")
        {
            if (await EsUltimoAdminActivoAsync(user.Id))
            {
                return BadRequest(new { Exito = false, Mensaje = "No se puede quitar el rol al último administrador activo del sistema." });
            }
        }

        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, dto.Role);

        return Ok(new { Exito = true, Mensaje = $"Rol actualizado a {dto.Role}." });
    }

    [Authorize(Roles = "Administrador")]
    [HttpPut("users/{id}/status")]
    public async Task<IActionResult> CambiarEstado(string id, [FromBody] UpdateStatusDto dto)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
            return NotFound(new { Exito = false, Mensaje = "Usuario no encontrado." });

        if (!dto.Activo && await _userManager.IsInRoleAsync(user, "Administrador"))
        {
            if (await EsUltimoAdminActivoAsync(user.Id))
            {
                return BadRequest(new { Exito = false, Mensaje = "No se puede deshabilitar al último administrador activo del sistema." });
            }
        }

        user.Activo = dto.Activo;
        await _userManager.UpdateAsync(user);

        return Ok(new { Exito = true, Mensaje = dto.Activo ? "Cuenta habilitada." : "Cuenta deshabilitada." });
    }

    private async Task<bool> EsUltimoAdminActivoAsync(string targetUserId)
    {
        var admins = await _userManager.GetUsersInRoleAsync("Administrador");
        var otrosAdminsActivos = admins.Count(a => a.Id != targetUserId && a.Activo);
        return otrosAdminsActivos == 0;
    }

    private async Task<(bool Ok, string? Token, string? Error)> ProcessGoogleUserAsync(string sub, string email, string name)
    {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.GoogleSub == sub);

        if (user == null)
        {
            // No vincular automáticamente una cuenta local preexistente por coincidencia de correo
            var existingByEmail = await _userManager.FindByEmailAsync(email);
            if (existingByEmail != null)
            {
                return (false, null, "Ya existe una cuenta local registrada con este correo. Inicia sesión con tus credenciales locales.");
            }

            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                Nombres = name,
                EmailConfirmed = true,
                Activo = true,
                GoogleSub = sub,
                FechaCreacion = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                return (false, null, "No se pudo crear la cuenta vinculada a Google.");
            }

            await _userManager.AddToRoleAsync(user, "Cliente");

            var (perfilOk, _, _, _) = await CrearPerfilEnUsuariosApiAsync(user, "", null, null);
            if (!perfilOk)
            {
                user.Activo = false;
                await _userManager.UpdateAsync(user);
                return (false, null, "No se pudo crear el perfil en Usuarios.Api. La cuenta quedó pendiente.");
            }
        }

        if (!user.Activo)
            return (false, null, "La cuenta se encuentra deshabilitada.");

        var roles = await _userManager.GetRolesAsync(user);
        var (jwt, _) = _jwtService.GenerateUserToken(user, roles);
        return (true, jwt, null);
    }

    private async Task<(bool Ok, int StatusCode, string ErrorTipo, string ErrorMsg)> CrearPerfilEnUsuariosApiAsync(
        ApplicationUser user, string apellidos, string? telefono, string? direccion)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UsuariosApi");
            var serviceToken = _jwtService.GenerateServiceToken();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", serviceToken);

            var payload = new CrearPerfilInternalDto
            {
                UsuarioId = user.Id,
                Email = user.Email!,
                Nombres = user.Nombres,
                Apellidos = apellidos,
                Telefono = telefono,
                Direccion = direccion
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await client.PostAsync("api/perfiles", content);

            if (response.IsSuccessStatusCode)
                return (true, 200, string.Empty, string.Empty);

            return (false, StatusCodes.Status503ServiceUnavailable, "UsuariosApiError",
                $"Usuarios.Api rechazó la creación del perfil (HTTP {(int)response.StatusCode}). La cuenta quedó pendiente.");
        }
        catch (TaskCanceledException)
        {
            return (false, StatusCodes.Status408RequestTimeout, "HttpClientTimeout",
                "Tiempo de espera agotado (Timeout) al comunicarse con Usuarios.Api. La cuenta quedó pendiente.");
        }
        catch (HttpRequestException)
        {
            return (false, StatusCodes.Status503ServiceUnavailable, "HttpRequestException",
                "Usuarios.Api no se encuentra disponible. La cuenta quedó pendiente.");
        }
    }

    private async Task<bool> EnviarCorreoAsync(string destinatario, string asunto, string cuerpo, string tipo)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("NotificacionesApi");
            var serviceToken = _jwtService.GenerateServiceToken();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", serviceToken);

            var payload = new EnviarCorreoInternalDto
            {
                Destinatario = destinatario,
                Asunto = asunto,
                Cuerpo = cuerpo,
                Tipo = tipo
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await client.PostAsync("api/notificaciones/enviar", content);
            return response.IsSuccessStatusCode;
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Timeout al comunicarse con Notificaciones.Api.");
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Notificaciones.Api no disponible.");
            return false;
        }
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }

    private static UserInfoDto MapUserInfo(ApplicationUser user, IList<string> roles) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        Nombres = user.Nombres,
        Activo = user.Activo,
        TwoFactorEnabled = user.TwoFactorEnabled,
        Roles = roles
    };
}
