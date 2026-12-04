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

    // DELETE /api/appointments/cancel
    [HttpDelete("cancel")]
    public async Task<IActionResult> DeleteAppointment([FromBody] CancelAppointmentRequest request)
    {
        var razonesPermitidas = new[]
        {
            "Urgencia personal",
            "Ya no requiero el servicio",
            "No llegaré a tiempo",
            "Cambio de planes",
            "Otro motivo"
        };

        if (!razonesPermitidas.Contains(request.Reason))
            return BadRequest(new { error = "Debes seleccionar una razón válida para cancelar." });

        var remove = _availabilityService.TryCancelAppointment(request.Start, request.ClientEmail, out var reason);

        if (!remove)
            return BadRequest(new { error = reason });

        try
        {
            var emailService = HttpContext.RequestServices.GetRequiredService<IEmailService>();
            await emailService.SendCancellationAsync(
                request.ClientEmail,
                new AppointmentDto
                {
                    Start = request.Start,
                    End = request.Start.AddMinutes(60)
                },
                request.Reason);
        }
        catch
        {
            // La cancelación ya se guardó; el correo no debe revertirla.
        }

        return Ok(new OperationResponse
        {
            Message = "Cita cancelada correctamente",
            Success = true
        });
    }

    // PUT /api/appointments/reschedule
    [HttpPut("reschedule")]
    public async Task<IActionResult> RescheduleAppointment([FromBody] RescheduleAppointmentRequest request)
    {
        var updated = _availabilityService.TryRescheduleAppointment(
            request.CurrentStart,
            request.NewStart,
            request.ClientEmail,
            out var reason);

        if (!updated)
            return BadRequest(new { error = reason });

        try
        {
            var emailService = HttpContext.RequestServices.GetRequiredService<IEmailService>();
            await emailService.SendRescheduleAsync(
                request.ClientEmail,
                new AppointmentDto
                {
                    Start = request.CurrentStart,
                    End = request.CurrentStart.AddMinutes(60)
                },
                new AppointmentDto
                {
                    Start = request.NewStart,
                    End = request.NewStart.AddMinutes(60)
                });
        }
        catch
        {
            // La reprogramación ya se guardó; el correo no debe revertirla.
        }

        return Ok(new OperationResponse
        {
            Message = "Cita reprogramada correctamente",
            Success = true
        });
    }
}
