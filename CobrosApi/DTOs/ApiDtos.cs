using System.ComponentModel.DataAnnotations;

namespace CobrosApi.DTOs;

public record CrearClienteRequest(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [MaxLength(150)]
    string Nombre,

    [Required(ErrorMessage = "El DPI es obligatorio.")]
    [MaxLength(25)]
    string Dpi,

    [EmailAddress(ErrorMessage = "Formato de email inválido.")]
    string? Email,

    [MaxLength(30)]
    string? Telefono
);

public record ClienteResponse(
    int Id,
    string Nombre,
    string Dpi,
    string? Email,
    string? Telefono
);

public record CrearCobroRequest(
    [Required]
    int ClienteId,

    [Required]
    decimal Monto,

    [Required]
    [MaxLength(10)]
    string Moneda,

    [Required]
    [MaxLength(100)]
    string ReferenciaExterna
);

public record CobroResponse(
    int Id,
    int ClienteId,
    decimal Monto,
    string Moneda,
    string Estado,
    DateTime FechaCreacion,
    DateTime? FechaProceso,
    string ReferenciaExterna
);

public record ProcesarLoteRequest(
    [Required]
    [MinLength(1, ErrorMessage = "Debe enviar al menos un ID de cobro.")]
    List<int> CobroIds
);

public record DetalleLoteItem(
    int CobroId,
    string EstadoFinal,
    string ResultadoEjecucion
);

public record ProcesarLoteResponse(
    int TotalSolicitados,
    int Procesados,
    int Fallidos,
    int OmitidosPorIdempotencia,
    List<int> NoEncontrados,
    List<DetalleLoteItem> Detalles
);