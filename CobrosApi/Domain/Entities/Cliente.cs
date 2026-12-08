using System.Drawing;

namespace CobrosApi.Domain.Entities
{
    public class Cliente
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Dpi { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Telefono { get; set; }

        public ICollection<Cobro> Cobros { get; set; } = new List<Cobro>();
    }
}
