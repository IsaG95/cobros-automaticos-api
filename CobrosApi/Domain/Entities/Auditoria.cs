namespace CobrosApi.Domain.Entities
{
    public class Auditoria
    {
        public int Id { get; set; }
        public string Evento { get; set; } = string.Empty;
        public string ResumenPayload { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string UsuarioSistema { get; set; } = string.Empty;
    }
}
