using CobrosApi.Data;
using CobrosApi.Domain.Enums;
using CobrosApi.DTOs;
using CobrosApi.Exceptions;
using CobrosApi.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CobrosApi.Tests;

public class CobrosServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CobrosService _service;

    public CobrosServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();
        _service = new CobrosService(_context);
    }

    [Fact]
    public async Task CrearCliente_DpiDuplicado_LanzaConflictException()
    {
        await _service.CrearClienteAsync(
            new CrearClienteRequest("Ana López", "2548963210101", "ana@correo.com", "55551234"),
            "test-user");

        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.CrearClienteAsync(
                new CrearClienteRequest("Ana Clon", "2548963210101", null, null),
                "test-user"));
    }

    [Fact]
    public async Task RegistrarCobro_MontoMenorOIgualACero_LanzaBadRequestException()
    {
        var cliente = await _service.CrearClienteAsync(
            new CrearClienteRequest("Carlos Ruiz", "1987456320101", null, null),
            "test-user");

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _service.RegistrarCobroAsync(
                new CrearCobroRequest(cliente.Id, 0m, "GTQ", "REF-001"),
                "test-user"));
    }

    [Fact]
    public async Task RegistrarCobro_ClienteInexistente_LanzaNotFoundException()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.RegistrarCobroAsync(
                new CrearCobroRequest(999, 250m, "GTQ", "REF-002"),
                "test-user"));
    }

    [Fact]
    public async Task ProcesarCobro_MontoMenorOIgualA1000_MarcaProcesadoYRegistraAuditoria()
    {
        var cliente = await _service.CrearClienteAsync(
            new CrearClienteRequest("María Gómez", "3012457890101", null, null),
            "test-user");

        var cobro = await _service.RegistrarCobroAsync(
            new CrearCobroRequest(cliente.Id, 1000m, "GTQ", "REF-1000"),
            "test-user");

        Assert.Equal("PENDIENTE", cobro.Estado);

        var procesado = await _service.ProcesarCobroAsync(cobro.Id, "worker-cobros");

        Assert.Equal("PROCESADO", procesado.Estado);
        Assert.NotNull(procesado.FechaProceso);
        Assert.Contains(_context.Auditorias, a => a.Evento == "COBRO_PROCESADO");
    }

    [Fact]
    public async Task ProcesarCobro_MontoMayorA1000_MarcaFallidoYRegistraAuditoria()
    {
        var cliente = await _service.CrearClienteAsync(
            new CrearClienteRequest("Luis Pérez", "3012457890102", null, null),
            "test-user");

        var cobro = await _service.RegistrarCobroAsync(
            new CrearCobroRequest(cliente.Id, 1000.01m, "GTQ", "REF-1001"),
            "test-user");

        var procesado = await _service.ProcesarCobroAsync(cobro.Id, "worker-cobros");

        Assert.Equal("FALLIDO", procesado.Estado);
        Assert.NotNull(procesado.FechaProceso);
        Assert.Contains(_context.Auditorias, a => a.Evento == "COBRO_FALLIDO");
    }

    [Fact]
    public async Task ProcesarLote_EsIdempotenteYCalculaResumenCorrecto()
    {
        var cliente = await _service.CrearClienteAsync(
            new CrearClienteRequest("Sofía Méndez", "3012457890103", null, null),
            "test-user");

        var c1 = await _service.RegistrarCobroAsync(new CrearCobroRequest(cliente.Id, 500m, "GTQ", "L-1"), "test-user");
        var c2 = await _service.RegistrarCobroAsync(new CrearCobroRequest(cliente.Id, 1500m, "GTQ", "L-2"), "test-user");

        // Primera ejecución con ID duplicado en la petición [c1, c1, c2]
        var primerLote = await _service.ProcesarLoteAsync(
            new ProcesarLoteRequest(new List<int> { c1.Id, c1.Id, c2.Id }),
            "batch-runner");

        Assert.Equal(3, primerLote.TotalSolicitados);
        Assert.Equal(1, primerLote.Procesados);
        Assert.Equal(1, primerLote.Fallidos);
        Assert.Equal(0, primerLote.OmitidosPorIdempotencia);

        var auditoriasDespuesPrimerLote = await _context.Auditorias.CountAsync();

        // Segunda ejecución con los mismos IDs: debe ser idempotente (0 reprocesados)
        var segundoLote = await _service.ProcesarLoteAsync(
            new ProcesarLoteRequest(new List<int> { c1.Id, c2.Id }),
            "batch-runner");

        Assert.Equal(0, segundoLote.Procesados);
        Assert.Equal(0, segundoLote.Fallidos);
        Assert.Equal(2, segundoLote.OmitidosPorIdempotencia);

        // No debe haber generado eventos individuales duplicados
        var auditoriasDespuesSegundoLote = await _context.Auditorias.CountAsync();
        Assert.Equal(auditoriasDespuesPrimerLote + 1, auditoriasDespuesSegundoLote);
    }

    [Fact]
    public async Task ConsultarCobrosPorCliente_FiltraPorEstadoYFechas()
    {
        var cliente = await _service.CrearClienteAsync(
            new CrearClienteRequest("Jorge Morales", "3012457890104", null, null),
            "test-user");

        var c1 = await _service.RegistrarCobroAsync(new CrearCobroRequest(cliente.Id, 200m, "GTQ", "F-1"), "test-user");
        await _service.RegistrarCobroAsync(new CrearCobroRequest(cliente.Id, 300m, "GTQ", "F-2"), "test-user");

        await _service.ProcesarCobroAsync(c1.Id, "test-user");

        var hoy = DateTime.UtcNow.Date;
        var procesados = await _service.ConsultarCobrosPorClienteAsync(
            cliente.Id, "PROCESADO", hoy, hoy);

        Assert.Single(procesados);
        Assert.Equal(c1.Id, procesados[0].Id);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}