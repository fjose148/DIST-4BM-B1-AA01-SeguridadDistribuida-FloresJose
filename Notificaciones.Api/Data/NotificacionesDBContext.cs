using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Models;

namespace Notificaciones.Api.Data;

public class NotificacionesDBContext : DbContext
{
    public NotificacionesDBContext(DbContextOptions<NotificacionesDBContext> options) : base(options)
    {
    }

    public DbSet<EnvioCorreo> EnviosCorreo { get; set; }
    public DbSet<PlantillaCorreo> PlantillasCorreo { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PlantillaCorreo>().HasData(
            new PlantillaCorreo
            {
                Id = 1,
                Tipo = "Bienvenida",
                Asunto = "Bienvenido a Sistema Distribuido",
                CuerpoTemplate = "Hola {{Nombre}}, tu cuenta ha sido registrada exitosamente."
            },
            new PlantillaCorreo
            {
                Id = 2,
                Tipo = "Recuperacion",
                Asunto = "Recuperación de contraseña",
                CuerpoTemplate = "Usa el siguiente enlace para restablecer tu contraseña: {{Enlace}}"
            },
            new PlantillaCorreo
            {
                Id = 3,
                Tipo = "AvisoPerfil",
                Asunto = "Actualización de perfil",
                CuerpoTemplate = "Tu perfil ha sido actualizado correctamente."
            },
            new PlantillaCorreo
            {
                Id = 4,
                Tipo = "Aviso2FA",
                Asunto = "Cambio en autenticación de dos factores",
                CuerpoTemplate = "Se ha modificado la configuración 2FA de tu cuenta."
            }
        );
    }
}
