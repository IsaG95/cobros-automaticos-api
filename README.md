# API de Cobros Automáticos

API REST desarrollada en **.NET 8** para gestionar clientes, registrar cobros y procesarlos de forma individual o por lotes, guardando trazabilidad en una tabla de auditoría.

## Requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (también compila en .NET 9)

## Cómo levantar el proyecto

1. Clona el repositorio y entra a la carpeta:
   ```bash
   git clone [https://github.com/IsaG95/cobros-automaticos-api.git](https://github.com/IsaG95/cobros-automaticos-api.git)
   cd cobros-automaticos-api
   ```

2. Ejecuta la API:
   ```bash
   dotnet run --project CobrosApi
   ```
   > Al arrancar por primera vez, se crea automáticamente el archivo `cobros.db` (SQLite) con todas sus tablas e índices. No hace falta correr scripts ni configurar un servidor de base de datos externo.

3. Abre Swagger en tu navegador usando el puerto que aparezca en consola (ej. `http://localhost:5000/swagger`).

## Autenticación

Todos los endpoints (excepto `/swagger` y `/health`) piden un token configurado en `appsettings.json`:

- **Token:** `token-prueba-tecnica-2026`

**Para probar desde Swagger:** haz clic en el botón **Authorize**, pega `token-prueba-tecnica-2026` y dale a *Authorize*.  
**Para probar desde Postman / cURL:** envía el header `Authorization: Bearer token-prueba-tecnica-2026` (también acepta `X-Api-Key`). Opcionalmente puedes mandar `X-User: tu-nombre` para que quede registrado en la auditoría.

## Endpoints disponibles

| Método | Ruta | Qué hace |
| :--- | :--- | :--- |
| `POST` | `/clientes` | Registra un cliente (valida que el DPI no exista). |
| `POST` | `/cobros` | Crea un cobro con `monto > 0` en estado `PENDIENTE`. |
| `POST` | `/cobros/{id}/procesar` | Procesa el cobro (`<= 1000` -> `PROCESADO`, `> 1000` -> `FALLIDO`). |
| `POST` | `/cobros/lotes/procesar` | Procesa varios cobros a la vez de forma idempotente. |
| `GET` | `/clientes/{id}/cobros` | Consulta los cobros de un cliente (`?estado=&desde=&hasta=`). |

### Ejemplos rápidos de uso

**1. Crear cliente**
```bash
curl -X POST http://localhost:5000/clientes \
  -H "Authorization: Bearer token-prueba-tecnica-2026" \
  -H "Content-Type: application/json" \
  -d '{
    "nombre": "Carlos Mendoza",
    "dpi": "2548963210101",
    "email": "carlos@correo.com",
    "telefono": "55551234"
  }'
```

**2. Registrar cobro**
```bash
curl -X POST http://localhost:5000/cobros \
  -H "Authorization: Bearer token-prueba-tecnica-2026" \
  -H "Content-Type: application/json" \
  -d '{
    "clienteId": 1,
    "monto": 850.00,
    "moneda": "GTQ",
    "referenciaExterna": "FAC-001"
  }'
```

**3. Procesar lote (con idempotencia)**
```bash
curl -X POST http://localhost:5000/cobros/lotes/procesar \
  -H "Authorization: Bearer token-prueba-tecnica-2026" \
  -H "Content-Type: application/json" \
  -d '{
    "cobroIds": [1, 2, 3]
  }'
```
Si envías IDs repetidos en la misma lista o vuelves a ejecutar el mismo lote, los cobros que ya salieron de `PENDIENTE` se omiten para no duplicar procesos ni registros en auditoría.

**4. Consultar cobros por cliente**
```bash
curl -X GET "http://localhost:5000/clientes/1/cobros?estado=PROCESADO&desde=2026-01-01&hasta=2026-12-31" \
  -H "Authorization: Bearer token-prueba-tecnica-2026"
```

## Pruebas unitarias

Para correr los tests (usa xUnit y SQLite en memoria para probar las restricciones reales de BD):

```bash
dotnet test
```

Se cubren los escenarios principales: DPI duplicado, montos inválidos, cliente inexistente, reglas de aprobación/rechazo (`<= 1000` vs `> 1000`), idempotencia en lotes y filtros de consulta.

## Decisiones técnicas y trade-offs

- **SQLite con EF Core:** Elegí SQLite para que cualquiera pueda clonar y correr la solución sin tener que instalar SQL Server o levantar Docker, manteniendo integridad referencial e índices únicos reales. Para pasar a SQL Server o PostgreSQL en producción solo habría que cambiar el proveedor en `Program.cs`.
- **Idempotencia por estado:** Todo cobro en estado `PROCESADO` o `FALLIDO` se toma como cerrado. En el procesamiento por lotes primero se filtran IDs repetidos del request (`.Distinct()`) y luego se ignoran los que ya no estén en `PENDIENTE`, reportándolos en `omitidosPorIdempotencia`.
- **Manejo global de errores:** Centralicé las excepciones de negocio en un middleware (`GlobalExceptionMiddleware`) que devuelve códigos HTTP claros (`400`, `404`, `409`, `500`) bajo el estándar `ProblemDetails` en lugar de llenar los controladores de bloques `try/catch`.
- **Token estático por configuración:** Para no complicar la prueba con un servidor OAuth/JWT externo, implementé un middleware sencillo que valida el token desde `appsettings.json`. En un entorno real esto se cambiaría por JWT con expiración o OAuth2.
- **Filtro de fecha `hasta`:** Si se pasa solo la fecha sin hora (`YYYY-MM-DD`), el servicio la ajusta automáticamente al final del día (`23:59:59`) para no dejar fuera cobros registrados ese mismo día.
