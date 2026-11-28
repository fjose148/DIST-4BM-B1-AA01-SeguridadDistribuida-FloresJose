# Sistema Distribuido de Autenticación y Seguridad (AA01)

**Institución:** Instituto Superior Tecnológico Cordillera  
**Carrera:** Desarrollo de Software  
**Materia:** Aplicaciones Distribuidas (Presencial)  
**Paralelo:** 4BM  
**Estudiante:** Flores Rodriguez Jose Mauricio  
**Repositorio Oficial:** [https://github.com/fjose148/DIST-4BM-B1-AA01-SeguridadDistribuida-FloresJose.git](https://github.com/fjose148/DIST-4BM-B1-AA01-SeguridadDistribuida-FloresJose.git)

---

## 1. Descripción del Proyecto

Solución distribuida en **ASP.NET Core (.NET 10)** con persistencia independiente en **SQL Server LocalDB**, **Entity Framework Core**, **ASP.NET Core Identity** (hash PBKDF2), **JWT Bearer**, federación externa con **Google OpenID Connect**, recuperación de contraseña mediante envío real por **SMTP (Gmail TLS :587)**, autenticación de dos factores (**2FA TOTP**) y comunicación HTTP inter-servicios resiliente mediante **IHttpClientFactory**.

Este repositorio es exclusivo para la actividad **AA01** y contiene los tres microservicios centrales de identidad y seguridad:
1. **`Auth.Api`**: Gestión de identidad, credenciales, roles (`Administrador` / `Cliente`), bloqueo por intentos fallidos, emisión y verificación de JWT, federación Google OpenID Connect y 2FA TOTP.
2. **`Usuarios.Api`**: Gestión de perfiles de usuario, persistencia separada y control de autorización estricta por propietario (`sub` del JWT) o rol `Administrador`.
3. **`Notificaciones.Api`**: Despacho de correos electrónicos transaccionales reales mediante SMTP con TLS, registro de envíos y protección de acceso para servicios autorizados sin almacenamiento de tokens ni credenciales en bitácoras.

---

## 2. Arquitectura de Microservicios

```mermaid
flowchart LR
    Cliente["Cliente / Navegador / Postman"] --> Auth["Auth.Api (:5004 / :7004)\nAuthDB (Identity, Roles, Tokens, 2FA)"]
    Cliente --> Usuarios["Usuarios.Api (:5005 / :7005)\nUsuariosDB (Perfiles de Usuario)"]
    Auth -- "IHttpClientFactory + Timeout (5s)" --> Usuarios
    Auth -- "IHttpClientFactory + Service JWT" --> Notif["Notificaciones.Api (:5006 / :7006)\nNotificacionesDB (EnviosCorreo)"]
    Usuarios -. "IHttpClientFactory (Opcional)" .-> Notif
    Notif -- "SMTP TLS :587" --> Gmail["Gmail SMTP Server"]
    Auth -- "OpenID Connect (OAuth 2.0)" --> Google["Google Identity Provider"]
```

### Puertos y Persistencias Independientes

| Microservicio | HTTP | HTTPS | Base de Datos | Responsabilidad Principal |
|---|---|---|---|---|
| **Auth.Api** | `http://localhost:5004` | `https://localhost:7004` | `AuthDB` | Identidad, login local, Google OIDC, roles, emisión JWT, 2FA TOTP, tokens recuperación |
| **Usuarios.Api** | `http://localhost:5005` | `https://localhost:7005` | `UsuariosDB` | Perfiles personales, validación de autorización por propietario / rol Administrador |
| **Notificaciones.Api** | `http://localhost:5006` | `https://localhost:7006` | `NotificacionesDB` | Envíos reales vía SMTP (Gmail), bitácora de envíos (sin persistir tokens ni contraseñas) |

> **Nota Arquitectónica:** No se comparten `DbContext` ni existen claves foráneas físicas cruzadas entre bases de datos. La relación se mantiene mediante el identificador lógico compartido `UsuarioId` emitido por `Auth.Api`.

---

## 3. Configuración Segura de Secretos (User Secrets)

**Ningún secreto sensible está almacenado en `appsettings.json` ni subido a GitHub.** Antes de ejecutar los servicios, configure los secretos en su máquina mediante .NET User Secrets:

```powershell
# 1. Auth.Api (Clave JWT y credenciales Google Cloud OAuth)
dotnet user-secrets set "JwtSettings:SecretKey" "ClaveSuperSecretaDistribuida2026Minimo32Caracteres!" --project Auth.Api/Auth.Api.csproj
dotnet user-secrets set "GoogleSettings:ClientId" "<TU_GOOGLE_CLIENT_ID>.apps.googleusercontent.com" --project Auth.Api/Auth.Api.csproj
dotnet user-secrets set "GoogleSettings:ClientSecret" "<TU_GOOGLE_CLIENT_SECRET>" --project Auth.Api/Auth.Api.csproj

# 2. Usuarios.Api (Clave JWT para validación de firma y audiencia)
dotnet user-secrets set "JwtSettings:SecretKey" "ClaveSuperSecretaDistribuida2026Minimo32Caracteres!" --project Usuarios.Api/Usuarios.Api.csproj

# 3. Notificaciones.Api (Clave JWT y credenciales SMTP reales de Gmail)
dotnet user-secrets set "JwtSettings:SecretKey" "ClaveSuperSecretaDistribuida2026Minimo32Caracteres!" --project Notificaciones.Api/Notificaciones.Api.csproj
dotnet user-secrets set "SmtpSettings:Username" "<TU_CORREO_GMAIL>@gmail.com" --project Notificaciones.Api/Notificaciones.Api.csproj
dotnet user-secrets set "SmtpSettings:Password" "<CONTRASENA_DE_APLICACION_GMAIL_16_CHARS>" --project Notificaciones.Api/Notificaciones.Api.csproj
```

---

## 4. Inicialización de Bases de Datos

Se incluyen dos opciones para aplicar los esquemas:

### Opción A: Mediante Entity Framework Core Migrations
```powershell
dotnet ef database update --project Auth.Api/Auth.Api.csproj
dotnet ef database update --project Usuarios.Api/Usuarios.Api.csproj
dotnet ef database update --project Notificaciones.Api/Notificaciones.Api.csproj
```

### Opción B: Mediante Scripts SQL Idempotentes (Carpeta `sql/`)
En la carpeta `/sql` se incluyen los scripts SQL generados para ejecutar directamente en SQL Server / SQL Server LocalDB:
- `sql/01_AuthDB_Script.sql`
- `sql/02_UsuariosDB_Script.sql`
- `sql/03_NotificacionesDB_Script.sql`

---

## 5. Ejecución de los Microservicios

Abra tres consolas PowerShell y ejecute cada servicio en su perfil HTTPS:

```powershell
# Terminal 1: Notificaciones.Api (Puerto 7006)
dotnet run --project Notificaciones.Api/Notificaciones.Api.csproj --launch-profile https

# Terminal 2: Usuarios.Api (Puerto 7005)
dotnet run --project Usuarios.Api/Usuarios.Api.csproj --launch-profile https

# Terminal 3: Auth.Api (Puerto 7004)
dotnet run --project Auth.Api/Auth.Api.csproj --launch-profile https
```

---

## 6. Usuarios Iniciales y Datos de Prueba (Seeding)

Al iniciar `Auth.Api`, se inicializan automáticamente los roles (`Administrador`, `Cliente`, `ServicioInterno`) y usuarios predeterminados:

- **Administrador del Sistema:**
  - **Correo:** `admin@sistema.com`
  - **Contraseña:** `Admin123!`
  - **Rol:** `Administrador`
- **Clientes de Prueba:**
  - **Cliente 1:** `cliente1@sistema.com` / `Cliente123!` (Rol: `Cliente`)
  - **Cliente 2:** `cliente2@sistema.com` / `Cliente123!` (Rol: `Cliente`)

---

## 7. Flujos de Negocio Distribuidos y Manejo de Fallos

1. **Registro Distribuido Resiliente (`POST /api/auth/register`):**
   - Valida identidad y contraseña en `Auth.Api`.
   - Realiza llamada HTTP síncrona mediante `IHttpClientFactory` a `Usuarios.Api` con timeout de 5 segundos.
   - En caso de caída (`HttpRequestException`) o latencia excesiva (`TaskCanceledException`), la cuenta en `AuthDB` se marca como `Activo = false` para evitar inconsistencias en el sistema.
   - Envía correo de bienvenida en segundo plano a través de `Notificaciones.Api`.
2. **Inicio de Sesión Local y Bloqueo (`POST /api/auth/login`):**
   - Bloqueo preventivo tras 5 intentos fallidos consecutivos durante 15 minutos.
   - Emisión de JWT firmado con HMAC-SHA256 y vigencia de 60 minutos.
3. **Autenticación con Google OpenID Connect (`GET /api/auth/google-login` / `POST /api/auth/google-token`):**
   - Flujo federado desde navegador (`https://localhost:7004/index.html`).
   - Validación criptográfica del token de Google en el servidor con `GoogleJsonWebSignature`.
   - Vinculación por identificador estable de proveedor `sub` (`GoogleSub`), asignando rol `Cliente` y emitiendo el JWT de la aplicación.
4. **Recuperación Segura por Correo Real (`POST /api/auth/forgot-password` y `POST /api/auth/reset-password`):**
   - Respuestas genéricas en `forgot-password` para evitar enumeración de usuarios.
   - Token de un solo uso con expiración de 1 hora y hash SHA-256 en base de datos.
   - Enlace recibido en correo real (`https://localhost:7004/reset-password.html?token=...`).
5. **Protección del Último Administrador:**
   - La API impide que el último administrador activo sea bloqueado o despojado de su rol.

---

## 8. Evidencias de Pruebas y Colección Postman

En la raíz del repositorio se encuentra la colección Postman oficial:
- **Archivo:** `AA01_SeguridadDistribuida_PostmanCollection.json`

La colección incluye variables dinámicas de entorno sin secretos (`authUrl`, `usuariosUrl`, `notificacionesUrl`, `tokenAdmin`, `tokenCliente`) y cubre los 16 casos de prueba del documento:

| N.º | Caso de Prueba | Endpoint | Resultado Esperado |
|---|---|---|---|
| **01** | Registrar Cliente válido | `POST /api/auth/register` | `201 Created` - Usuario y perfil creados |
| **02** | Registro con correo duplicado / datos inválidos | `POST /api/auth/register` | `400 Bad Request` con mensajes claros |
| **03** | Login local correcto y bloqueo por fallos | `POST /api/auth/login` | `200 OK` con JWT / Bloqueo tras 5 intentos |
| **04** | Consultar perfil sin token / con token válido | `GET /api/perfiles/me` | `401 Unauthorized` sin token / `200 OK` con JWT |
| **05** | Cliente consulta perfil ajeno o ruta admin | `GET /api/perfiles/{otroId}` | `403 Forbidden` |
| **06** | Administrador lista y modifica roles/cuentas | `GET /api/auth/users`, `PUT .../role` | `200 OK` persistido |
| **07-08** | Google login y rechazo de token inválido | `POST /api/auth/google-token` | `200 OK` si es válido / `401 Unauthorized` si es inválido |
| **09** | Recuperación por correo real | `POST /api/auth/forgot-password` | Correo recibido con enlace funcional |
| **10** | Restablecer con token válido | `POST /api/auth/reset-password` | Contraseña actualizada y login exitoso |
| **11** | Token vencido, alterado o reutilizado | `POST /api/auth/reset-password` | `400 Bad Request` - Rechazado |
| **12** | Detener Usuarios.Api y registrar cuenta | `POST /api/auth/register` | Error controlado y cuenta no queda activa inconsistente |
| **13** | Detener Notificaciones.Api y recuperar cuenta | `POST /api/auth/forgot-password` | Fallo controlado sin divulgar token |
| **14** | Simular latencia superior al Timeout | `POST /api/auth/register` | Timeout manejado (`TaskCanceledException`) |
| **15** | Consumir Notificaciones.Api sin autorización | `POST /api/notificaciones/enviar` | `401 Unauthorized` / `403 Forbidden` |
| **16** | Cambiar contraseña con contraseña actual errónea | `POST /api/auth/change-password` | `400 Bad Request` |
| **17-19** | Funcionalidad 2FA TOTP (Opcional) | `POST /api/auth/2fa/...` | Generación de clave Base32, validación y activación |

---

## 9. Declaración de Uso de Inteligencia Artificial

Cumpliendo con las directrices académicas de la institución, se adjunta:
- **Documento PDF Oficial:** `DIST-4BM-B1-AA01-Uso-IA-FloresJose.pdf`
- **Fuente en Markdown:** `DIST-4BM-B1-AA01-Uso-IA-FloresJose.md`
