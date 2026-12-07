# API GPS

API minimal en **.NET 10** para registrar y consultar las posiciones GPS de los choferes durante sus rutas.
Usa Clean Architecture, CQRS con LiteBus, Riok.Mapperly, NSwag y SQLite, y se despliega con Docker con
almacenamiento persistente.

## Endpoints

| Método | Ruta           | Autenticación    | Descripción                                                          |
|--------|----------------|------------------|----------------------------------------------------------------------|
| PUT    | `/coordinate`  | Header `ApiKey`  | Registra una posición del chofer en una ruta. Responde `200 OK` sin cuerpo. |
| PUT    | `/route`       | Header `ApiKey`  | Registra el estado (`Activo` o `Completado`) de una ruta del chofer. Responde `200 OK` sin cuerpo. |
| POST   | `/users`       | Header `ApiKey`  | Crea una cuenta con su rol y permite inicializar el primer administrador. Devuelve el perfil con `201 Created`. |
| POST   | `/auth/login`  | Usuario y contraseña | Emite un token Bearer válido durante una hora. |
| GET    | `/auth/me`     | Header `Authorization: Bearer <token>` | Devuelve el perfil del usuario autenticado. |
| GET    | `/panel/users` | Bearer | El administrador ve todas las cuentas. Oficina ve las cuentas de choferes. |
| POST   | `/panel/users` | Bearer de administrador | Crea una cuenta con un rol. |
| PUT    | `/panel/users/{id}/nombre` | Bearer de administrador | Cambia el nombre que muestra el visor. Responde `204 No Content`. |
| PUT    | `/panel/users/{id}/password` | Bearer | Cambia la contraseña. Oficina solo puede cambiar la de un chofer. |
| PUT    | `/panel/users/{id}/role` | Bearer de administrador | Asigna o reemplaza el rol de una cuenta. |
| GET    | `/panel/routes` | Bearer | Lista rutas con chofer, vehículo, estado y cantidad de puntos. Los filtros `userId` y `routeId` son opcionales. |
| PUT    | `/panel/routes` | Bearer | Inicia o finaliza una ruta desde el visor. Responde `204 No Content`. |
| PUT    | `/panel/routes/name` | Bearer | Cambia el nombre visible de una ruta registrada. Responde `204 No Content`. |
| GET    | `/panel/coordinates?userId={userId}&routeId={routeId}` | Bearer | Lista los puntos de un recorrido registrado. |
| GET    | `/panel/vehicles`, `/panel/vehicles/{id}` | Bearer | Lista vehículos o consulta uno por UUID. |
| POST   | `/panel/vehicles` | Bearer de administrador | Registra un vehículo y devuelve su perfil con `201 Created`. |
| PUT    | `/panel/vehicles/{id}` | Bearer de administrador | Actualiza los datos de un vehículo. |
| DELETE | `/panel/vehicles/{id}` | Bearer de administrador | Elimina un vehículo sin historial de rutas. |
| GET    | `/settings/message-interval` | `ApiKey` o Bearer del panel | Devuelve el intervalo en minutos como número JSON. |
| PUT    | `/settings/message-interval` | Bearer de administrador | Guarda el intervalo y responde `204 No Content`. |
| GET    | `/settings/message-phone` | `ApiKey` o Bearer del panel | Devuelve el teléfono de destino como texto JSON. Si todavía no se configuró, responde `404`. |
| PUT    | `/settings/message-phone` | Bearer de administrador | Guarda el teléfono de destino y responde `204 No Content`. |
| GET    | `/health`      | —                | Estado de la API y de la base de datos.                              |
| GET    | `/swagger`     | —                | Swagger UI generado con NSwag (`/swagger/v1/swagger.json`).          |

**PUT /coordinate**

```json
{
  "userId": "583427b1-5c2a-4e96-a9e5-d7ad66bc12d5",
  "routeId": "ruta-001",
  "coordinate": "9.9281,-84.0907",
  "createdAt": "2026-11-18T15:30:00Z"
}
```

**GET /panel/coordinates?userId=583427b1-5c2a-4e96-a9e5-d7ad66bc12d5&routeId=ruta-001**

```json
[
  { "userId": "583427b1-5c2a-4e96-a9e5-d7ad66bc12d5", "routeId": "ruta-001", "coordinate": "9.9281,-84.0907", "createdAt": "2026-11-18T15:30:00+00:00" },
  { "userId": "583427b1-5c2a-4e96-a9e5-d7ad66bc12d5", "routeId": "ruta-001", "coordinate": "9.9290,-84.0900", "createdAt": "2026-11-18T15:31:00+00:00" }
]
```

**PUT /route**

```json
{
  "routeId": "ruta-001",
  "routeName": "Entregas zona norte",
  "userId": "583427b1-5c2a-4e96-a9e5-d7ad66bc12d5",
  "vehicleId": "99472b34-185c-410a-9e63-8618512212a1",
  "status": "Activo"
}
```

### Usuarios e inicio de sesión

`POST /auth/login` recibe el nombre de usuario y la contraseña.

```json
{
  "username": "operador",
  "password": "ejemplo-de-clave-larga"
}
```

`POST /users` y `POST /panel/users` requieren además el campo `role`. Usá `POST /users` con
`role: "ADMINISTRADOR"` y la clave de servicio para inicializar el primer administrador del visor.

- El perfil contiene `id` (UUID), `username`, `nombre` y `roles`. La contraseña se almacena como hash mediante ASP.NET Core Identity.
- El visor pide `nombre` al crear una cuenta. Si una integración lo omite, la API usa `username` como nombre inicial.
  La migración aplica ese mismo valor a las cuentas existentes. Administración puede actualizarlo enviando
  `{"nombre":"María Pérez"}` a `PUT /panel/users/{id}/nombre`. El inicio de sesión sigue usando `username`.
- El nombre de usuario admite de 3 a 64 caracteres entre letras de la A a la Z, números, puntos, guiones y guiones bajos.
  La búsqueda y la unicidad ignoran las mayúsculas. Si el nombre está ocupado, el CRUD devuelve `409 Conflict`.
- La contraseña admite de 12 a 128 caracteres y conserva los espacios. Para cambiarla, enviá `password`
  a `PUT /panel/users/{id}/password`. El cambio invalida los tokens ya emitidos.
- El login devuelve `tokenType`, `accessToken` y `expiresIn` (en segundos). Enviá `Authorization: Bearer <accessToken>`
  al consultar `GET /auth/me`. Volvé a iniciar sesión cuando venza el token.
- El login responde `401` ante credenciales inválidas y limita los intentos a 60 solicitudes por minuto por instancia.
  Al alcanzar el límite, responde `429`.

### Roles de usuario

Cada cuenta admite un rol. Un administrador puede asignarlo o reemplazarlo con `PUT /panel/users/{id}/role`.

```json
{
  "role": "CHOFER"
}
```

Los roles se almacenan como `ADMINISTRADOR = 0`, `OFICINA = 1` y `CHOFER = 2`. Repetir el rol actual devuelve
`204`. Cambiar el rol invalida las sesiones anteriores de la cuenta.

El panel admite únicamente cuentas con rol `ADMINISTRADOR` u `OFICINA`. La migración conserva en
`LegacyMultipleUserRoles` las asignaciones anteriores de cuentas con varios roles y deja activo el de menor
privilegio. Las cuentas anteriores sin rol necesitan una asignación antes de acceder al panel o registrar GPS.

### Vehículos

En el visor, la sección **Vehículos** permite al administrador añadir, editar y eliminar vehículos. Oficina puede consultarlos.
`POST /panel/vehicles` y `PUT /panel/vehicles/{id}` reciben los siguientes campos.

```json
{
  "marca": "Toyota",
  "modelo": "Hilux",
  "año": 2024,
  "chapa": "AB123CD"
}
```

Al crear un vehículo, la API genera el `id`. La chapa es única e ignora mayúsculas, guiones y espacios.
Eliminar un vehículo con rutas registradas devuelve `409` para preservar su historial.

### Reglas de negocio

- Para iniciar una ruta, enviá `status: "Activo"`, `routeId`, el `userId` de un usuario con rol
  `CHOFER` y el `vehicleId` de un vehículo registrado. Si el vehículo tiene otra ruta en progreso,
  la API devuelve `409`. El visor permite seleccionar ambos al iniciar la ruta.
- El visor pide un nombre al iniciar y permite cambiarlo en cualquier ruta registrada. La API admite
  `routeName` de hasta 120 caracteres al iniciar. Si se omite, el visor muestra `routeId`.
  Para renombrar, enviá `userId`, `routeId` y `routeName` a `PUT /panel/routes/name`.
  Las posiciones GPS siguen asociadas por `userId` y `routeId`.
- Para finalizarla, enviá `status: "Completado"` con los mismos `userId` y `routeId`. El vehículo queda
  disponible. Repetir la misma operación devuelve el mismo código de éxito.
- El panel muestra **En progreso** para los recorridos abiertos y **Finalizada** para los cerrados.
  El historial conserva los recorridos anteriores, incluidos los que solo tenían posiciones o quedaron sin vehículo.
- `PUT /coordinate` requiere una ruta registrada para el chofer. Las posiciones recibidas con demora
  pueden agregarse al historial después de finalizarla.
- Cada PUT de coordenadas agrega una posición al historial de `routeId`, un texto obligatorio de hasta 100 caracteres.
- **Idempotencia del PUT**: la combinación `userId` + `routeId` + `createdAt` es única. Reenviar la
  misma lectura (por ejemplo, un reintento) **actualiza** esa posición en lugar de duplicarla. Es un
  upsert atómico de SQLite (`INSERT ... ON CONFLICT DO UPDATE`), seguro ante peticiones concurrentes.
- `GET /panel/coordinates` exige `userId` y `routeId` como parámetros de consulta y devuelve solo las
  posiciones de esa ruta, ordenadas por `createdAt` de la más antigua a la más reciente (las del mismo
  instante, por orden de llegada). `routeId` distingue mayúsculas y minúsculas e ignora los espacios
  alrededor. Si la ruta no tiene posiciones, devuelve `[]`.
- **Coordenada**: formato `latitud,longitud` en grados decimales con punto como separador decimal
  (latitud entre -90 y 90, longitud entre -180 y 180). Se eliminan los espacios alrededor de cada valor.
- **Fechas**: ISO 8601. Se guardan y se devuelven en UTC, por lo que `09:30:00-06:00` y
  `15:30:00Z` son el mismo instante (y el mismo registro). Si la fecha no trae zona horaria se
  asume la del servidor (UTC dentro de Docker).
- **Errores**: siempre en formato ProblemDetails (RFC 9457).
  - `400`: validación, con el detalle por campo en `errors`, o un JSON mal formado.
  - `401`: falta el header `ApiKey` o su valor no es válido.
  - `500`: error inesperado del servidor.

### Intervalo de mensajes

El valor inicial es **30 minutos**. Para cambiarlo desde el visor, entrá a **Configuración** con una cuenta administradora.
El endpoint de escritura recibe un entero positivo. SQLite conserva el valor entre reinicios.

```json
{
  "minutes": 45
}
```

Después de guardar ese ejemplo, `GET /settings/message-interval` devuelve `45`.

### Teléfono de destino

En el visor, abrí **Configuración → Envío de mensajes**. Administración puede guardar o cambiar el teléfono y Oficina puede consultarlo.

Para configurar el destino de los mensajes, enviá el teléfono a `PUT /settings/message-phone`.

```json
{
  "phoneNumber": "0981 234 567"
}
```

Se aceptan números locales con o sin el cero inicial y números con prefijo `+595`, `595` o `00595`.
La API guarda y devuelve `"+595981234567"`. Un teléfono inválido devuelve `400`.

## Arquitectura

```
src/WebApi/
├── Application     Comandos, consultas, validadores e interfaces de persistencia.
├── Domain          Entidades, objetos de valor y reglas de negocio.
├── Endpoints       Rutas HTTP, contratos, autenticación por ApiKey y Bearer, NSwag y manejo de errores.
├── Infrastructure  EF Core, SQLite, repositorios y migraciones.
├── Program.cs      Registro de servicios y configuración de la aplicación.
└── WebApi.csproj   Proyecto ASP.NET Core Minimal API.
```

Las capas son carpetas y espacios de nombres del proyecto `WebApi`. `Endpoints` invoca los casos de uso
de `Application`, que aplica las reglas de `Domain`. `Infrastructure` implementa las interfaces de
persistencia de `Application`. `Program.cs` compone las capas.

### CQRS

| Operación | Flujo |
|-----------|-------|
| Guardar coordenada | `ICommandMediator` → `UpsertCoordinateCommandValidator` → `UpsertCoordinateCommandHandler` → `ICoordinateRepository` |
| Actualizar estado de ruta | `ICommandMediator` → `UpsertRouteCommandValidator` → `UpsertRouteCommandHandler` → `IRouteRepository` |
| Consultar coordenadas | `GET /panel/coordinates` → `ICoordinateReadRepository` |

`Application/DependencyInjection.cs` registra el módulo de comandos de LiteBus y
descubre sus manejadores y validadores en el ensamblado de `WebApi`. LiteBus valida cada mensaje
antes de ejecutar su manejador. La capa HTTP convierte los errores de validación en
`400 Bad Request` con `ProblemDetails` y los errores agrupados por campo.

### Mapperly y validaciones

- `Endpoints/Mapping/ContractMapper`: request → comando y DTO → response.
- `Application/Coordinates/CoordinateMapper`: entidad → DTO, incluida la proyección `IQueryable`
  que EF Core traduce a SQL.
- **Validación de mapeos en compilación**: los mappers usan `RequiredMappingStrategy.Both` y
  `.editorconfig` eleva los diagnósticos `RMG012` y `RMG020` a error. Si una propiedad de un contrato
  queda sin mapear, el proyecto no compila.
- **Validación de datos**: Mapperly genera código de mapeo, no valida datos en tiempo de ejecución.
  Los validadores de LiteBus reportan todos los errores de entrada a la vez. Las entidades y los
  objetos de valor aplican las invariantes del dominio al crearse.

## Configuración

| Clave                        | Variable de entorno           | Valor por defecto         | Descripción                                   |
|------------------------------|-------------------------------|---------------------------|-----------------------------------------------|
| `ApiKey:Value`               | `ApiKey__Value`               | *(obligatoria)*           | Clave que deben enviar los clientes. La API no arranca si no se define. |
| `ApiKey:HeaderName`          | `ApiKey__HeaderName`          | `ApiKey`                  | Header en el que se envía la clave.           |
| `ConnectionStrings:Database` | `ConnectionStrings__Database` | `Data Source=data/gps.db` | Archivo SQLite (en Docker: `/app/data/gps.db`). |
| `Authentication:DataProtectionKeysPath` | `Authentication__DataProtectionKeysPath` | Ruta predeterminada de ASP.NET Core (en Docker, `/app/data/keys`) | Directorio de claves privadas para los tokens Bearer. Restringí el acceso al usuario de la API. |
| `Swagger:Enabled`            | `Swagger__Enabled`            | `true`                    | Publica Swagger UI y el documento OpenAPI.    |

## Ejecución local

Requisitos: SDK de .NET 10.

```bash
dotnet run --project src/WebApi
```

Swagger UI queda en http://localhost:5242/swagger. En desarrollo la ApiKey está en
`src/WebApi/appsettings.Development.json`. La base de datos se crea en `src/WebApi/data/`.
Si actualizás una copia local que todavía tiene la base en `src/Api/data/`, detené la API
y trasladá esa carpeta a `src/WebApi/data/` antes de iniciar el proyecto nuevo.

## Logs con Serilog y Logdy

WebApi escribe un evento JSON por línea en la salida estándar. Cada solicitud HTTP genera un
evento con método, ruta, código de respuesta y duración en milisegundos. El nivel se configura
en `Serilog:MinimumLevel` o mediante la variable `Serilog__MinimumLevel__Default`.
Los eventos incluyen `ApplicationName` con el valor `api-gps`, que también identifica el
origen de los lotes en Logdy. Para cambiar el nombre, usá `Logging__ApplicationName`.

### Chequeo periódico de salud

Al arrancar, WebApi ejecuta el chequeo de SQLite y lo repite cada 10 segundos, aunque nadie
consulte `/health`. Cambiá `HealthChecks:IntervalSeconds` en `src/WebApi/appsettings.json`
para ejecución local o en `deploy/appsettings.docker.json` para la imagen Docker. También se
puede definir `HealthChecks__IntervalSeconds` en el entorno de la API.

Serilog registra cada resultado con `HealthStatus`, `HealthDurationMs` y el detalle de los
chequeos en `HealthChecks`. Estos eventos también se envían a Logdy cuando está configurado.

### Envío directo a un servidor Logdy

Configurá en el servidor Logdy una clave de ingesta con `LOGDY_API_KEY` o `--api-key`.
WebApi usa esa clave como token Bearer para enviar lotes JSON a `POST /api/log`.

Para probar desde PowerShell, ejecutá en la misma sesión en la que vas a iniciar la API:

```powershell
$env:Logdy__Endpoint = "https://logdy-desa.duckdns.org/api/log"
$env:Logdy__ApiKey = Read-Host "Clave de ingesta de Logdy" -MaskInput
dotnet run --project src/WebApi
```

El destino debe incluir el path completo de ingesta. Al iniciar WebApi directamente, un endpoint
vacío desactiva el envío remoto. El envío usa una cola en memoria con reintentos acotados
y Serilog sigue escribiendo en consola.

### Visor Logdy local

Con [Logdy](https://logdy.dev/docs/quick-start) disponible en el `PATH`, ejecutá desde la raíz
del repositorio el comando que corresponda.

Para la API en Docker Compose:

```sh
docker compose logs --follow --tail=100 --no-log-prefix --no-color api-gps | logdy --config=logdy.config.json --ui-ip=127.0.0.1 --port=8081
```

Para ejecutar la API localmente y ver sus logs:

```sh
dotnet build ApiGps.slnx
dotnet run --no-build --project src/WebApi | logdy --config=logdy.config.json --ui-ip=127.0.0.1 --port=8081
```

Abrí Logdy en http://127.0.0.1:8081. En el filtro **Aplicación**, seleccioná `api-gps`
para ver los eventos de esta API. Al abrir una fila se puede ver el evento JSON completo.

## Despliegue en el VPS

Requisitos: Docker con Compose. En Windows, Docker Desktop necesita WSL 2.

```bash
cp .env.example .env
```

En `.env`, definí `GPS_API_KEY` para los clientes de la API y `GPS_LOGDY_API_KEY` con la
clave de ingesta que ya usa Logdy. Compose usa `http://logdy:8080/api/log` por defecto.
Si Logdy escucha en otro puerto interno o usa un prefijo de ruta, ajustá `GPS_LOGDY_ENDPOINT`.

`apps_net` debe existir en el VPS. Si todavía no existe, creala con `docker network create apps_net`.
Agregá esa red externa al Compose de Logdy y conectá su servicio con el nombre o alias DNS `logdy`.
Si Logdy ya tiene otras redes, conservá esas conexiones al agregar `apps_net`.

Desde este repositorio en el VPS:

```bash
docker compose up -d --build
curl -fsS http://127.0.0.1:5002/health
```

Compose publica el puerto 8080 del contenedor en el puerto 5002 de loopback del VPS.
Nginx sirve `api-gps-desa-duckdns.org` y apunta a `http://127.0.0.1:5002`.
Si cambiás `GPS_API_PORT`, actualizá también el upstream de Nginx.

Con el DNS del dominio apuntando al VPS y el certificado TLS emitido, instalá
`deploy/nginx/api-gps.conf` en `/etc/nginx/sites-enabled/api-gps.conf` o en la ruta que
incluya tu instalación de Nginx. Si el certificado está en otra ruta, ajustá el archivo antes
de activarlo. Luego validá y recargá Nginx.

```bash
sudo nginx -t && sudo systemctl reload nginx
curl -fsS https://api-gps-desa-duckdns.org/health
```

### Persistencia de datos

La base de datos SQLite vive en el volumen con nombre **`api-gps-data`**, montado en `/app/data`.
El volumen es independiente del contenedor:

| Acción                                                              | ¿Se conservan los datos? |
|---------------------------------------------------------------------|--------------------------|
| `docker compose restart` / `stop` / `down`                          | Sí                       |
| Recrear o eliminar el contenedor (`up -d --build`, `docker rm -f api-gps`) | Sí                 |
| Actualizar la imagen o la aplicación                                | Sí (las migraciones nuevas se aplican al arrancar) |
| `docker compose down -v` o `docker volume rm api-gps-data`          | **No**: se elimina el volumen |

Respaldo del volumen (detenga la API para obtener una copia consistente):

```bash
docker compose stop
```

```bash
docker run --rm -v api-gps-data:/data -v "$(pwd)":/backup alpine tar czf /backup/gps-data.tgz -C /data .
```

```bash
docker compose start
```

Notas de despliegue:

- Ejecute **una sola instancia**. SQLite no admite varias réplicas escribiendo sobre el mismo archivo.
- Nginx termina HTTPS para los clientes. El tráfico HTTP de ingesta pasa por la red de Docker compartida con Logdy.
- La imagen usa `deploy/appsettings.docker.json`. Las claves se inyectan al arrancar desde `.env`.
- El contenedor se ejecuta con el usuario sin privilegios `app` (UID 1654). Si en lugar del volumen
  con nombre monta una carpeta del host, esa carpeta debe tener permisos de escritura para ese UID.

## Migraciones de base de datos

La migración a `userId` vincula las filas cuyo antiguo `client` coincide con el UUID de un usuario con rol
`CHOFER`. Si varios valores históricos identificaban al mismo chofer en la misma ruta o instante, se vincula
el registro más reciente. Las filas restantes se preservan en `LegacyRoutes` y `LegacyCoordinates`.
Si una reversión encuentra una clave duplicada al reincorporar el historial, SQLite revierte la operación completa.

Las migraciones se aplican automáticamente al iniciar la API. Para crear una nueva tras cambiar el modelo:

```bash
dotnet tool restore
```

```bash
dotnet ef migrations add NombreDeLaMigracion --project src/WebApi --output-dir Infrastructure/Persistence/Migrations
```

## Ejemplos con curl

```bash
curl -X PUT http://127.0.0.1:5002/coordinate -H "ApiKey: <su-clave>" -H "Content-Type: application/json" -d '{"userId":"583427b1-5c2a-4e96-a9e5-d7ad66bc12d5","routeId":"ruta-001","coordinate":"9.9281,-84.0907","createdAt":"2026-11-18T15:30:00Z"}'
```

```bash
curl "http://127.0.0.1:5002/panel/coordinates?userId=583427b1-5c2a-4e96-a9e5-d7ad66bc12d5&routeId=ruta-001" -H "Authorization: Bearer <su-token>"
```

```bash
curl -X PUT http://127.0.0.1:5002/route -H "ApiKey: <su-clave>" -H "Content-Type: application/json" -d '{"routeId":"ruta-001","userId":"583427b1-5c2a-4e96-a9e5-d7ad66bc12d5","status":"Completado"}'
```
