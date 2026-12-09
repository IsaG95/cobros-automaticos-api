# Decisiones Técnicas y Trade-offs

Este documento resume las decisiones de diseño, arquitectura y compromisos técnicos tomados para construir la API de cobros automáticos en **.NET 8**.

## 1. Arquitectura en Capas y Middlewares

Se optó por una estructura limpia dividida por responsabilidad:
- **Controllers:** Solo reciben peticiones HTTP, validan contratos de entrada (`DTOs`) y delegan al servicio. No contienen lógica de negocio ni bloques `try/catch`.
- **Services (`CobrosService`):** Concentra las reglas de validación, cálculo de estado de cobros, idempotencia y registro de auditoría.
- **Data (`AppDbContext`):** Configuración explícita de tablas, longitudes, precisión decimal (`18,2`) e índices mediante Fluent API.
- **Middlewares transversales:**
  - `GlobalExceptionMiddleware`: Captura excepciones de dominio (`NotFoundException`, `ConflictException`, `BadRequestException`) y las traduce a respuestas HTTP estándar (`404`, `409`, `400`, `500`) bajo el formato **ProblemDetails (RFC 7807)**.
  - `RequestLoggingMiddleware`: Registra método, ruta, código HTTP, tiempo de respuesta en milisegundos y usuario por cada request.
  - `ApiTokenAuthMiddleware`: Centraliza la validación del token antes de llegar a los controladores.

## 2. Persistencia: SQLite con Entity Framework Core

- **Decisión:** Utilizar **SQLite** como motor relacional autocontenido con creación automática de esquema al iniciar (`EnsureCreated`).
- **Por qué:** Permite validar integridad referencial real (llaves foráneas entre `cobros` y `clientes`) e índices únicos (`DPI`) sin obligar a quien evalúa el proyecto a instalar SQL Server, PostgreSQL o levantar contenedores Docker.
- **Trade-off:** SQLite no está diseñado para alta concurrencia de escritura simultánea en producción, pero al usar EF Core, migrar a SQL Server o PostgreSQL requiere únicamente cambiar el proveedor y la cadena de conexión en `Program.cs`.

## 3. Idempotencia en Procesamiento Individual y por Lotes

- **Decisión:** Cualquier cobro cuyo estado sea distinto de `PENDIENTE` (`PROCESADO` o `FALLIDO`) se considera cerrado e inmutable.
- **Funcionamiento:**
  - Si un cobro ya procesado se vuelve a enviar individualmente (`POST /cobros/{id}/procesar`), devuelve su estado actual sin recalcular ni sobrescribir `fecha_proceso`.
  - En el endpoint de lotes (`POST /cobros/lotes/procesar`), primero se eliminan IDs duplicados dentro del mismo payload (`.Distinct()`) y luego se omiten los que ya salieron de `PENDIENTE`, reportándolos en el campo `omitidosPorIdempotencia` sin duplicar registros individuales en la tabla `auditoria`.

## 4. Trazabilidad y Auditoría

- **Decisión:** Persistir cada evento relevante (`CLIENTE_CREADO`, `COBRO_REGISTRADO`, `COBRO_PROCESADO`, `COBRO_FALLIDO`, `LOTE_PROCESADO`) en la tabla `auditoria` dentro de la misma unidad de trabajo (`SaveChangesAsync`) de la operación.
- **Actor del sistema:** El middleware de autenticación lee el header opcional `X-User` para registrar qué operador o proceso ejecutó la acción; si no se envía, asigna `sistema-api` por defecto.

## 5. Seguridad y Filtros de Consulta

- **Autenticación por Token:** Se implementó validación mediante header (`Authorization: Bearer <token>` o `X-Api-Key`) contra un valor configurable en `appsettings.json`. Esto evita depender de un servidor OAuth2/Identity externo durante la revisión.
- **Ajuste de fechas (`hasta`):** Cuando se consulta `GET /clientes/{id}/cobros` enviando solo fecha sin hora (`YYYY-MM-DD`), el servicio ajusta el límite superior a las `23:59:59.9999999 UTC` para no excluir cobros creados durante ese mismo día.

## 6. Mejoras para un Entorno Productivo

Para llevar este servicio a producción con alto volumen de transacciones se aplicarían los siguientes cambios:
1. **Concurrencia optimista:** Agregar un campo `RowVersion` (`[Timestamp]`) en `Cobro` para evitar que dos procesos paralelos modifiquen el mismo registro al mismo tiempo.
2. **Procesamiento asíncrono:** Para lotes grandes, recibir la solicitud, encolar los IDs en un broker (**RabbitMQ** o **Azure Service Bus**) y procesarlos mediante un `BackgroundService`.
3. **Migraciones versionadas y JWT:** Reemplazar `EnsureCreated()` por migraciones formales de EF Core sobre SQL Server/PostgreSQL y sustituir el token estático por **JWT** con expiración.
