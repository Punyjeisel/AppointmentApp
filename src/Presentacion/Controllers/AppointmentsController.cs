using AppointmentApp.Core.Dto;
using AppointmentApp.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace AppointmentApp.Presentacion.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AppointmentsController : ControllerBase
{
    private readonly IAvailabilityService _availabilityService;
    private readonly IEmailValidationService _emailValidationService;

    public AppointmentsController(IAvailabilityService availabilityService, IEmailValidationService emailValidationService)
    {
        _availabilityService = availabilityService;
        _emailValidationService = emailValidationService;
    }

    // GET /api/appointments/available-slots?date=2026-11-23
    [HttpGet("available-slots")]
    public IActionResult GetAvailableSlots(DateTime date)
    {
        var slots = _availabilityService.GetAvailableSlots(date);
        return Ok(slots);
    }

    // GET /api/appointments
    [HttpGet]
    public IActionResult GetAppointments()
    {
        var appointments = _availabilityService.GetAppointments();
        return Ok(appointments);
    }

    // GET /api/appointments/by-email?email=juan@email.com
    [HttpGet("by-email")]
    public IActionResult GetAppointmentsByEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return BadRequest(new { error = "El email es requerido." });

        var appointments = _availabilityService.GetAppointmentsByEmail(email);
        return Ok(appointments);
    }

    // GET /api/appointments/validate-email?email=juan@gmail.com
    [HttpGet("validate-email")]
    public async Task<IActionResult> ValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains("@"))
            return Ok(new { valido = false, motivo = "Correo no verificado." });

        var esValido = await _emailValidationService.EsDominioValidoAsync(email);

        if (!esValido)
            return Ok(new { valido = false, motivo = "Correo no verificado." });

        return Ok(new { valido = true, motivo = string.Empty });
    }

    // POST /api/appointments
    [HttpPost]
    public async Task<IActionResult> CreateAppointment([FromBody] CreateAppointmentRequest request)
    {
        // Validar que el dominio del correo tenga registros MX.
        var esCorreoValido = await _emailValidationService.EsDominioValidoAsync(request.ClientEmail);
        if (!esCorreoValido)
            return BadRequest(new { error = "Correo no verificado." });

        // Crear cita de forma atómica: valida disponibilidad e inserta bajo bloqueo
        // para evitar duplicados por peticiones concurrentes.
        var created = _availabilityService.TryCreateAppointment(request, out var reason);
        if (!created)
        {
            return BadRequest(new { error = reason });
        }

        var end = request.Start.AddMinutes(60);

        // Enviar confirmación por correo (Enfoque A: no bloquea si falla).
        try
        {
            var emailService = HttpContext.RequestServices.GetRequiredService<IEmailService>();
            await emailService.SendConfirmationAsync(request.ClientEmail, new AppointmentDto
            {
                Start = request.Start,
                End = end,
                ClientName = request.ClientName
            });
        }
        catch
        {
            // Ignorar: la cita ya está creada y el correo se puede reintentar.
        }

        return Created($"/api/appointments/{request.Start:yyyy-MM-ddTHH:mm:ss}", new AppointmentCreatedResponse
        {
            Message = "Cita creada correctamente",
            Start = request.Start,
            End = end,
            ClientName = request.ClientName
        });
    }

    // DELETE /api/appointments/cancel?start=2026-11-23T10:00:00
    [HttpDelete("cancel")]
    public IActionResult DeleteAppointment(DateTime start)
    {
        var ok = _availabilityService.CanCancelAppointment(start, out var reason);

        if (!ok)
            return BadRequest(new { error = reason });

        var remove = _availabilityService.RemoveAppointment(start);

        if (!remove)
            return NotFound(new { error = "Cita no encontrada" });

        return Ok(new OperationResponse
        {
            Message = "Cita cancelada correctamente",
            Success = true
        });
    }

    // PUT /api/appointments/reschedule?start=2026-11-23T10:00:00&newStart=2026-11-23T14:00:00
    [HttpPut("reschedule")]
    public IActionResult RescheduleAppointment(DateTime start, DateTime newStart)
    {
        var ok = _availabilityService.CanRescheduleAppointment(start, newStart, out var reason);

        if (!ok)
            return BadRequest(new { error = reason });

        var remove = _availabilityService.RemoveAppointment(start);

        if (!remove)
            return NotFound(new { error = "Cita no encontrada" });

        _availabilityService.AddAppointment(new CreateAppointmentRequest
        {
            Start = newStart,
            ClientName = string.Empty,
            ClientEmail = string.Empty
        });

        return Ok(new OperationResponse
        {
            Message = "Cita reprogramada correctamente",
            Success = true
        });
    }
}
