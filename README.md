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

## Documentación técnica

El detalle de la arquitectura, manejo de idempotencia, persistencia y trade-offs está documentado en **[DECISIONES_TECNICAS.md](./DECISIONES_TECNICAS.md)**.
