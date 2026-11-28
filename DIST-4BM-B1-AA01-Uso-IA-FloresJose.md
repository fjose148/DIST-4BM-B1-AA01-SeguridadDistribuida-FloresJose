# INSTITUTO SUPERIOR TECNOLÓGICO CORDILLERA
## CARRERA DE DESARROLLO DE SOFTWARE
### APLICACIONES DISTRIBUIDAS – UNIDAD 1 – AA01
**Paralelo:** 4BM (Cuarto Matutino "B")  
**Actividad:** AA01 - Sistema Distribuido de Autenticación y Seguridad  
**Estudiante:** Flores Rodriguez Jose Mauricio  
**Fecha:** Noviembre 2026  
**Repositorio GitHub:** [https://github.com/fjose148/DIST-4BM-B1-AA01-SeguridadDistribuida-FloresJose.git](https://github.com/fjose148/DIST-4BM-B1-AA01-SeguridadDistribuida-FloresJose.git)

---

# DECLARACIÓN DE USO DE INTELIGENCIA ARTIFICIAL (IA) Y FUENTES

En concordancia con las políticas éticas y académicas institucionales respecto al uso de herramientas basadas en Inteligencia Artificial Generativa (IAG), declaro lo siguiente:

### 1. Herramientas de IA Utilizadas
* **Nombre de la herramienta:** Antigravity / Gemini 3.8.
* **Propósito del uso:** Asistencia en la arquitectura técnica de microservicios en ASP.NET Core, estructuración de esquemas de datos con EF Core, configuración de ASP.NET Core Identity y JWT Bearer, diseño de servicios HTTP resilientes con IHttpClientFactory, integración de Google OpenID Connect, servicio SMTP real para recuperación de cuentas, 2FA TOTP y generación de colección de pruebas Postman v2.1.

### 2. Solicitudes Realizadas (Prompts) y Propósito
1. **Separación de Persistencia y Modelos:**
   - *Prompt:* Configurar la arquitectura de tres microservicios independientes (`Auth.Api`, `Usuarios.Api`, `Notificaciones.Api`) en ASP.NET Core (.NET 10) con Entity Framework Core y persistencias separadas (`AuthDB`, `UsuariosDB`, `NotificacionesDB`) usando identificadores compartidos `UsuarioId` sin DbContext ni llaves foráneas cruzadas.
   - *Propósito:* Garantizar el aislamiento estricto de datos entre microservicios según las especificaciones de diseño distribuido.
2. **Seguridad, ASP.NET Core Identity y JWT:**
   - *Prompt:* Implementar autenticación local con ASP.NET Core Identity, hash seguro PBKDF2, emisión de tokens JWT firmados (HMAC-SHA256) con claims (`sub`, `email`, `role`, `jti`), expiración de 60 minutos, y validación estricta de Audience, Issuer y firma en las APIs protegidas.
   - *Propósito:* Proveer una capa de autenticación y autorización robusta basada en estándares de la industria.
3. **Autenticación Externa con Google (OpenID Connect):**
   - *Prompt:* Diseñar el flujo OAuth2 / OpenID Connect con Google Identity, validación en servidor del `IdToken` mediante `GoogleJsonWebSignature`, vinculación por `GoogleSub` (identificador estable de Google), asignación automática del rol local `Cliente` y emisión del JWT de la aplicación.
   - *Propósito:* Habilitar inicio de sesión federado real sin confiar ciegamente en emails modificables y sin otorgar privilegios administrativos no autorizados.
4. **Comunicación HTTP Resiliente con IHttpClientFactory:**
   - *Prompt:* Configurar `IHttpClientFactory` con `BaseAddress` y `Timeout` de 5 segundos para llamadas entre microservicios (Auth -> Usuarios, Auth -> Notificaciones), capturando `TaskCanceledException` y `HttpRequestException` para aplicar compensación (marcar cuenta inactiva) en caso de caída o lentitud.
   - *Propósito:* Prevenir inconsistencias entre bases de datos y demostrar manejo de fallos distribuidos.
5. **Recuperación Segura por Correo Real y SMTP:**
   - *Prompt:* Implementar recuperación de contraseña mediante `MailKit` apuntando a `smtp.gmail.com` (TLS puerto 587), generando tokens aleatorios criptográficos con hash SHA-256 en BD y expiración de 1 hora, respuestas genéricas contra enumeración y sin almacenar tokens en `NotificacionesDB`.
   - *Propósito:* Envío de notificaciones reales y restablecimiento seguro cumpliendo la normativa de no exponer tokens en bitácoras.
6. **2FA TOTP y Suite de Pruebas Postman:**
   - *Prompt:* Implementar 2FA opcional con claves TOTP Base32 compatibles con Google Authenticator y diseñar la colección Postman exportada cubriendo los 16 casos de prueba del documento.
   - *Propósito:* Validar y evidenciar el 100% de los requerimientos funcionales.

### 3. Aportes Propios del Estudiante
* **Infraestructura Cloud de Google:** Creación del proyecto en Google Cloud Console, configuración de la pantalla de consentimiento OAuth, creación de las credenciales de cliente OAuth (Web Application) y configuración de las URIs de redirección autorizadas (`https://localhost:7004/signin-google`).
* **Configuración SMTP Real de Gmail:** Habilitación de verificación en dos pasos en la cuenta de Google personal y generación de una contraseña de aplicación de 16 caracteres para envío real de correos mediante SMTP.
* **Seguridad de Secretos con User Secrets:** Configuración local de todas las credenciales sensibles mediante `dotnet user-secrets` (`JwtSettings:SecretKey`, `GoogleSettings:ClientId`, `GoogleSettings:ClientSecret`, `SmtpSettings:Username`, `SmtpSettings:Password`), garantizando que ningún secreto ni token sea subido al repositorio de GitHub.
* **Pruebas y Validación Integral:** Ejecución metódica de los 16 casos de prueba en Postman y navegador, verificación de la recepción efectiva de correos en bandeja de entrada y validación manual de tokens en `jwt.io`.
* **Generación de Scripts de Base de Datos:** Generación de scripts SQL idempotentes (`01_AuthDB_Script.sql`, `02_UsuariosDB_Script.sql`, `03_NotificacionesDB_Script.sql`) para despliegue automatizado.

### 4. Errores Identificados y Corregidos
* **Prevención de Orfandad Administrativa:** Se identificó que un administrador podía revocar su propio rol o desactivar al único administrador activo en `Auth.Api`. Se implementó una validación en servidor que impide deshabilitar o quitar el rol al último administrador activo.
* **Manejo de Inconsistencia en Registro:** Se diseñó el flujo para que si `Usuarios.Api` se encuentra caído o excede el timeout de 5 segundos, la cuenta creada en `AuthDB` se marque inmediatamente como `Activo = false` y no quede en un estado inconsistente accesible.
* **Restricción de Acceso a Notificaciones:** Se protegió el endpoint `/api/notificaciones/enviar` exigiendo roles autorizados (`Administrador` o `ServicioInterno`) para impedir que clientes comunes o usuarios sin autenticación puedan saturar el servicio de correo.

### 5. Verificaciones Realizadas
1. Cumplimiento de los 16 casos de prueba descritos en la guía académica.
2. Verificación de códigos HTTP correctos (`200 OK`, `201 Created`, `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`).
3. Comprobación de que no existen credenciales quemadas en `appsettings.json`.

### 6. Referencias Oficiales
* Microsoft Learn: *Configure JWT Bearer Authentication in ASP.NET Core*. https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication
* Microsoft Learn: *Make HTTP requests using IHttpClientFactory in ASP.NET Core*. https://learn.microsoft.com/aspnet/core/fundamentals/http-requests
* Microsoft Learn: *Introduction to Identity on ASP.NET Core*. https://learn.microsoft.com/aspnet/core/security/authentication/identity
* Google Identity: *OpenID Connect*. https://developers.google.com/identity/openid-connect/openid-connect

---

**Estudiante:** Flores Rodriguez Jose Mauricio  
**C.I.:** 1751169804 

