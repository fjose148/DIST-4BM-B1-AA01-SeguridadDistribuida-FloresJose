using System.Net;
using System.Net.Mail;

namespace Notificaciones.Api.Services;

public interface ISmtpService
{
    Task<(bool Success, string? Error)> EnviarCorreoAsync(string destinatario, string asunto, string cuerpoHtml);
}

public class SmtpService : ISmtpService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpService> _logger;

    public SmtpService(IConfiguration configuration, ILogger<SmtpService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<(bool Success, string? Error)> EnviarCorreoAsync(string destinatario, string asunto, string cuerpoHtml)
    {
        var server = _configuration["SmtpSettings:Server"] ?? "smtp.gmail.com";
        var port = int.TryParse(_configuration["SmtpSettings:Port"], out var p) ? p : 587;
        var username = _configuration["SmtpSettings:Username"];
        var password = _configuration["SmtpSettings:Password"];
        var displayName = _configuration["SmtpSettings:DisplayName"] ?? "Distribuidas";
        var useSsl = !bool.TryParse(_configuration["SmtpSettings:UseSsl"], out var ssl) || ssl;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            _logger.LogError("Configuración SMTP incompleta en User Secrets.");
            return (false, "Configuración SMTP incompleta en el servidor.");
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(username, displayName),
                Subject = asunto,
                Body = cuerpoHtml,
                IsBodyHtml = true
            };
            message.To.Add(new MailAddress(destinatario));

            using var client = new SmtpClient(server, port)
            {
                EnableSsl = useSsl,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(username, password),
                Timeout = 10000
            };

            await client.SendMailAsync(message);
            _logger.LogInformation("Correo enviado exitosamente a {Destinatario}", destinatario);
            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar correo SMTP a {Destinatario}", destinatario);
            return (false, "Error al enviar el correo mediante SMTP.");
        }
    }
}
