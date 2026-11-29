namespace AppointmentApp.Presentacion.Services;

using AppointmentApp.Core.Interfaces;
using DnsClient;

// Servicio de validación de correo basado en registros MX (DNS).
// Consulta si el dominio del email puede recibir mensajes.
public sealed class EmailValidationService : IEmailValidationService
{
    private readonly LookupClient _dnsClient;

    public EmailValidationService()
    {
        _dnsClient = new LookupClient();
    }

    public async Task<bool> EsDominioValidoAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains("@"))
            return false;

        var dominio = email.Split("@")[1].Trim();

        try
        {
            var resultado = await _dnsClient.QueryAsync(dominio, QueryType.MX);
            return resultado.Answers.Any(r => r is DnsClient.Protocol.MxRecord);
        }
        catch
        {
            // Si falla la consulta DNS (dominio inexistente, sin internet, etc.), no es válido.
            return false;
        }
    }
}
