using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Notificaciones.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EnviosCorreo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Destinatario = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Asunto = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Cuerpo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FechaEnvio = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnviosCorreo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlantillasCorreo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tipo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Asunto = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    CuerpoTemplate = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantillasCorreo", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "PlantillasCorreo",
                columns: new[] { "Id", "Asunto", "CuerpoTemplate", "Tipo" },
                values: new object[,]
                {
                    { 1, "Bienvenido a Sistema Distribuido", "Hola {{Nombre}}, tu cuenta ha sido registrada exitosamente.", "Bienvenida" },
                    { 2, "Recuperación de contraseña", "Usa el siguiente enlace para restablecer tu contraseña: {{Enlace}}", "Recuperacion" },
                    { 3, "Actualización de perfil", "Tu perfil ha sido actualizado correctamente.", "AvisoPerfil" },
                    { 4, "Cambio en autenticación de dos factores", "Se ha modificado la configuración 2FA de tu cuenta.", "Aviso2FA" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnviosCorreo");

            migrationBuilder.DropTable(
                name: "PlantillasCorreo");
        }
    }
}
