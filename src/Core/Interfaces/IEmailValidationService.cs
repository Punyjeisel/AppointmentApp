namespace AppointmentApp.Core.Interfaces;

// Contrato para validar si el dominio de un correo puede recibir mensajes (registro MX).
public interface IEmailValidationService
{
    // Devuelve true si el dominio del email tiene registros MX configurados.
    Task<bool> EsDominioValidoAsync(string email);
}
