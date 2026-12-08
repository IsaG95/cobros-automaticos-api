using System.Text.Json;
using CobrosApi.Data;
using CobrosApi.Domain.Entities;
using CobrosApi.Domain.Enums;
using CobrosApi.DTOs;
using CobrosApi.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CobrosApi.Services;

public interface ICobrosService
{
    Task<ClienteResponse> CrearClienteAsync(CrearClienteRequest request, string usuarioSistema);
    Task<CobroResponse> RegistrarCobroAsync(CrearCobroRequest request, string usuarioSistema);
    Task<CobroResponse> ProcesarCobroAsync(int cobroId, string usuarioSistema);
    Task<ProcesarLoteResponse> ProcesarLoteAsync(ProcesarLoteRequest request, string usuarioSistema);
    Task<List<CobroResponse>> ConsultarCobrosPorClienteAsync(
        int clienteId, string? estado, DateTime? desde, DateTime? hasta);
}

public class CobrosService : ICobrosService
{
    private readonly AppDbContext _context;
    private const decimal LimiteAprobacion = 1000m;

    public CobrosService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ClienteResponse> CrearClienteAsync(CrearClienteRequest request, string usuarioSistema)
    {
        var dpiNormalizado = request.Dpi.Trim();

        var existeDpi = await _context.Clientes.AnyAsync(c => c.Dpi == dpiNormalizado);
        if (existeDpi)
        {
            throw new ConflictException($"Ya existe un cliente registrado con el DPI '{dpiNormalizado}'.");
        }

        var cliente = new Cliente
        {
            Nombre = request.Nombre.Trim(),
            Dpi = dpiNormalizado,
            Email = request.Email?.Trim(),
            Telefono = request.Telefono?.Trim()
        };

        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        RegistrarAuditoria("CLIENTE_CREADO", new { cliente.Id, cliente.Nombre, cliente.Dpi }, usuarioSistema);
        await _context.SaveChangesAsync();

        return new ClienteResponse(cliente.Id, cliente.Nombre, cliente.Dpi, cliente.Email, cliente.Telefono);
    }

    public async Task<CobroResponse> RegistrarCobroAsync(CrearCobroRequest request, string usuarioSistema)
    {
        if (request.Monto <= 0)
        {
            throw new BadRequestException("El monto del cobro debe ser mayor a 0.");
        }

        var clienteExiste = await _context.Clientes.AnyAsync(c => c.Id == request.ClienteId);
        if (!clienteExiste)
        {
            throw new NotFoundException($"No existe un cliente con ID {request.ClienteId}.");
        }

        var cobro = new Cobro
        {
            ClienteId = request.ClienteId,
            Monto = request.Monto,
            Moneda = request.Moneda.Trim().ToUpperInvariant(),
            Estado = EstadoCobro.PENDIENTE,
            FechaCreacion = DateTime.UtcNow,
            FechaProceso = null,
            ReferenciaExterna = request.ReferenciaExterna.Trim()
        };

        _context.Cobros.Add(cobro);
        await _context.SaveChangesAsync();

        RegistrarAuditoria("COBRO_REGISTRADO", new
        {
            cobro.Id,
            cobro.ClienteId,
            cobro.Monto,
            cobro.Moneda,
            Estado = cobro.Estado.ToString(),
            cobro.ReferenciaExterna
        }, usuarioSistema);
        await _context.SaveChangesAsync();

        return MapToResponse(cobro);
    }

    public async Task<CobroResponse> ProcesarCobroAsync(int cobroId, string usuarioSistema)
    {
        var cobro = await _context.Cobros.FirstOrDefaultAsync(c => c.Id == cobroId);
        if (cobro is null)
        {
            throw new NotFoundException($"No existe un cobro con ID {cobroId}.");
        }

        // Idempotencia: si ya fue procesado o falló, no se reprocesa ni se altera fecha_proceso
        if (cobro.Estado != EstadoCobro.PENDIENTE)
        {
            return MapToResponse(cobro);
        }

        AplicarReglaDeProcesamiento(cobro);

        RegistrarAuditoria($"COBRO_{cobro.Estado}", new
        {
            cobro.Id,
            cobro.ClienteId,
            cobro.Monto,
            EstadoFinal = cobro.Estado.ToString(),
            cobro.FechaProceso
        }, usuarioSistema);

        await _context.SaveChangesAsync();

        return MapToResponse(cobro);
    }

    public async Task<ProcesarLoteResponse> ProcesarLoteAsync(ProcesarLoteRequest request, string usuarioSistema)
    {
        if (request.CobroIds is null || request.CobroIds.Count == 0)
        {
            throw new BadRequestException("La lista de IDs de cobro no puede estar vacía.");
        }

        // Deduplicación de IDs en el mismo payload para garantizar idempotencia intra-lote
        var idsUnicos = request.CobroIds.Distinct().ToList();

        var cobros = await _context.Cobros
            .Where(c => idsUnicos.Contains(c.Id))
            .ToListAsync();

        var cobrosPorId = cobros.ToDictionary(c => c.Id);

        int procesados = 0;
        int fallidos = 0;
        int omitidosIdempotencia = 0;
        var noEncontrados = new List<int>();
        var detalles = new List<DetalleLoteItem>();

        foreach (var id in idsUnicos)
        {
            if (!cobrosPorId.TryGetValue(id, out var cobro))
            {
                noEncontrados.Add(id);
                continue;
            }

            // Si ya salió de PENDIENTE, se omite sin modificar estado ni duplicar auditoría
            if (cobro.Estado != EstadoCobro.PENDIENTE)
            {
                omitidosIdempotencia++;
                detalles.Add(new DetalleLoteItem(
                    cobro.Id,
                    cobro.Estado.ToString(),
                    "OMITIDO_YA_PROCESADO"
                ));
                continue;
            }

            AplicarReglaDeProcesamiento(cobro);

            if (cobro.Estado == EstadoCobro.PROCESADO)
                procesados++;
            else
                fallidos++;

            detalles.Add(new DetalleLoteItem(
                cobro.Id,
                cobro.Estado.ToString(),
                "PROCESADO_EN_LOTE"
            ));

            RegistrarAuditoria($"COBRO_LOTE_{cobro.Estado}", new
            {
                cobro.Id,
                cobro.ClienteId,
                cobro.Monto,
                EstadoFinal = cobro.Estado.ToString(),
                cobro.FechaProceso
            }, usuarioSistema);
        }

        RegistrarAuditoria("LOTE_PROCESADO", new
        {
            TotalSolicitados = request.CobroIds.Count,
            TotalUnicos = idsUnicos.Count,
            Procesados = procesados,
            Fallidos = fallidos,
            OmitidosIdempotencia = omitidosIdempotencia,
            NoEncontrados = noEncontrados
        }, usuarioSistema);

        await _context.SaveChangesAsync();

        return new ProcesarLoteResponse(
            TotalSolicitados: request.CobroIds.Count,
            Procesados: procesados,
            Fallidos: fallidos,
            OmitidosPorIdempotencia: omitidosIdempotencia,
            NoEncontrados: noEncontrados,
            Detalles: detalles
        );
    }

    public async Task<List<CobroResponse>> ConsultarCobrosPorClienteAsync(
        int clienteId, string? estado, DateTime? desde, DateTime? hasta)
    {
        var clienteExiste = await _context.Clientes.AnyAsync(c => c.Id == clienteId);
        if (!clienteExiste)
        {
            throw new NotFoundException($"No existe un cliente con ID {clienteId}.");
        }

        var query = _context.Cobros
            .AsNoTracking()
            .Where(c => c.ClienteId == clienteId);

        if (!string.IsNullOrWhiteSpace(estado))
        {
            if (!Enum.TryParse<EstadoCobro>(estado.Trim(), ignoreCase: true, out var estadoEnum))
            {
                throw new BadRequestException(
                    $"Estado '{estado}' no válido. Valores permitidos: PENDIENTE, PROCESADO, FALLIDO.");
            }
            query = query.Where(c => c.Estado == estadoEnum);
        }

        if (desde.HasValue)
        {
            var desdeUtc = DateTime.SpecifyKind(desde.Value, DateTimeKind.Utc);
            query = query.Where(c => c.FechaCreacion >= desdeUtc);
        }

        if (hasta.HasValue)
        {
            // Si se envía solo fecha (00:00:00), incluir todo el día hasta las 23:59:59.9999999
            var hastaAjustado = hasta.Value.TimeOfDay == TimeSpan.Zero
                ? hasta.Value.Date.AddDays(1).AddTicks(-1)
                : hasta.Value;
            var hastaUtc = DateTime.SpecifyKind(hastaAjustado, DateTimeKind.Utc);
            query = query.Where(c => c.FechaCreacion <= hastaUtc);
        }

        var resultados = await query
            .OrderByDescending(c => c.FechaCreacion)
            .ToListAsync();

        return resultados.Select(MapToResponse).ToList();
    }

    private static void AplicarReglaDeProcesamiento(Cobro cobro)
    {
        cobro.Estado = cobro.Monto <= LimiteAprobacion
            ? EstadoCobro.PROCESADO
            : EstadoCobro.FALLIDO;

        cobro.FechaProceso = DateTime.UtcNow;
    }

    private void RegistrarAuditoria(string evento, object payload, string usuarioSistema)
    {
        _context.Auditorias.Add(new Auditoria
        {
            Evento = evento,
            ResumenPayload = JsonSerializer.Serialize(payload),
            Fecha = DateTime.UtcNow,
            UsuarioSistema = usuarioSistema
        });
    }

    private static CobroResponse MapToResponse(Cobro cobro) => new(
        cobro.Id,
        cobro.ClienteId,
        cobro.Monto,
        cobro.Moneda,
        cobro.Estado.ToString(),
        cobro.FechaCreacion,
        cobro.FechaProceso,
        cobro.ReferenciaExterna
    );
}