using CobrosApi.Domain.Enums;

namespace CobrosApi.Domain.Entities
{
    public class Cobro
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public decimal Monto { get; set; }
        public string Moneda { get; set; } = "GTQ";
        public EstadoCobro Estado { get; set; } = EstadoCobro.PENDIENTE;
        public DateTime FechaCreacion { get; set; }
        public DateTime? FechaProceso { get; set; }
        public string ReferenciaExterna { get; set; } = string.Empty;

        public Cliente? Cliente { get; set; }
    }
}
