namespace AppointmentApp.Core.Services;

using System.Diagnostics.CodeAnalysis;
using AppointmentApp.Core.Dto;
using AppointmentApp.Core.Entities;
using AppointmentApp.Core.Interfaces;
using AppointmentApp.Core.Persistence;

// Servicio de disponibilidad con base de datos PostgreSQL (Entity Framework Core).
// Zona horaria del negocio: America/Santo_Domingo (UTC-4, sin horario de verano).
public sealed class AvailabilityService : IAvailabilityService
{

    private AppointmentDbContext _context;

    public AvailabilityService (AppointmentDbContext context)
    {
        _context = context;
    }

    // Offset de la zona horaria del negocio: America/Santo_Domingo es UTC-4 todo el año.
    private static readonly TimeSpan BusinessTimeZoneOffset = TimeSpan.FromHours(-4);

    // Cada cita dura exactamente 60 minutos.
    public const int AppointmentDurationMinutes = 60;

    // Bloqueo para evitar citas duplicadas por peticiones concurrentes (doble clic).
    private static readonly object _creationLock = new object();

    // PostgreSQL con Npgsql requiere DateTime con Kind = Utc para columnas timestamp with time zone.
    // Convertimos cualquier fecha entrante a Utc para evitar errores de conversión.
    private static DateTime ToUtc(DateTime dateTime)
    {
        return DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
    }

    // Devuelve los horarios disponibles para una fecha.
    // Considera horario de apertura/cierre y citas existentes.
    public IEnumerable<AvailabilitySlotDto> GetAvailableSlots(DateTime date)
    {
        var localDate = date.Date;
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);

        // No se pueden consultar horarios de fechas que ya pasaron.
        if (localDate < ahoraLocal.Date)
            return Enumerable.Empty<AvailabilitySlotDto>();

        var schedule = _context.WorkSchedules.FirstOrDefault(w => w.DayOfWeek == localDate.DayOfWeek && w.IsWorkingDay);


        // Si el día no tiene horario definido o está cerrado, no hay slots.
        if (schedule is null)
            return Enumerable.Empty<AvailabilitySlotDto>();

        if (schedule.OpenTime == schedule.CloseTime)
            return Enumerable.Empty<AvailabilitySlotDto>();

        var slots = new List<AvailabilitySlotDto>();
        var current = localDate.Date + schedule.OpenTime;
        var endOfDay = localDate.Date + schedule.CloseTime;
        var citas = _context.Appointments.ToList();

        // Generar slots de 60 minutos desde apertura hasta cierre.
        while (current.AddMinutes(AppointmentDurationMinutes) <= endOfDay)
        {
            var slotEnd = current.AddMinutes(AppointmentDurationMinutes);

            // No mostrar horarios pasados ni con menos de una hora de anticipación.
            if (localDate == ahoraLocal.Date && current < ahoraLocal.AddHours(1))
            {
                current = slotEnd;
                continue;
            }

            var isBlocked = citas.Any(a => current < a.End && slotEnd > a.Start);
            slots.Add(new AvailabilitySlotDto
            {
                Start = current,
                End = slotEnd,
                IsAvailable = !isBlocked,
                DurationMinutes = AppointmentDurationMinutes
            });

            current = slotEnd;
        }

        return slots;
    }

    // Devuelve las citas creadas (sin exponer Id ni datos sensibles).
    public IEnumerable<AppointmentDto> GetAppointments() =>
        _context.Appointments.Select(a => new AppointmentDto
        {
            Start = a.Start,
            End = a.End,
            ClientName = a.ClientName
        }).ToList();

    // Devuelve las citas de un email específico (para la pantalla "Mis citas").
    public IEnumerable<AppointmentDto> GetAppointmentsByEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return Enumerable.Empty<AppointmentDto>();

        var ahoraLocal = DateTime.UtcNow.AddHours(-4);

        return _context.Appointments
            .Where(a =>
                a.ClientEmail.ToLower() == email.ToLower() &&
                a.End > ahoraLocal)
            .Select(a => new AppointmentDto
            {
                Start = a.Start,
                End = a.End,
                ClientName = a.ClientName
            })
            .OrderBy(a => a.Start)
            .ToList();
    }

    // Intenta crear una cita empezando en 'start'.
    // Valida: anticipación mínima (1h), máxima (30d), duración (60min), solapamientos.
    public bool CanCreateAppointment(DateTime start, out string? reason)
    {
        reason = null;

        // Convertir a UTC para evitar errores con PostgreSQL timestamp with time zone.
        var startUtc = ToUtc(start);
        var end = startUtc.AddMinutes(AppointmentDurationMinutes); // La cita dura exactamente 60 minutos.

        // Hora actual del negocio (zona America/Santo_Domingo, UTC-4).
        var now = DateTime.UtcNow.AddHours(-4);

        // Regla: mínima 1 hora de anticipación.
        if (startUtc < now.AddHours(1))
        {
            reason = "La cita debe reservarse con al menos 1 hora de anticipación.";
            return false;
        }

        // Regla: máxima 30 días de anticipación.
        if (startUtc > now.AddDays(30))
        {
            reason = "La cita no puede reservarse con más de 30 días de anticipación.";
            return false;
        }

        // Regla: no solaparse con citas existentes ni bloqueos.
        // Dos citas se solapan si el inicio de una es antes del fin de la otra
        // y el fin de una es después del inicio de la otra.
        var chocaConCita = _context.Appointments.Any(a => startUtc < a.End && end > a.Start);

        if (chocaConCita)
        {
            reason = "El horario seleccionado ya no está disponible.";
            return false;
        }

        // Todo validó correctamente.
        return true;
    }

    // Agrega una cita a la base de datos (uso interno de la API).
    public void AddAppointment(CreateAppointmentRequest request)
    {
        // Convertir a UTC para evitar errores con PostgreSQL timestamp with time zone.
        var startUtc = ToUtc(request.Start);
        var appointment = new Appointment
        {
            Start = startUtc,
            End = startUtc.AddMinutes(AppointmentDurationMinutes),
            ClientName = request.ClientName,
            ClientEmail = request.ClientEmail,
            CreatedAt = DateTime.UtcNow.AddHours(-4)
        };

        _context.Add(appointment);
        _context.SaveChanges();
    }

    // Intenta crear una cita de forma atómica: valida disponibilidad e inserta bajo bloqueo
    // para evitar duplicados por peticiones concurrentes (doble clic del usuario).
    public bool TryCreateAppointment(CreateAppointmentRequest request, out string? reason)
    {
        lock (_creationLock)
        {
            var available = CanCreateAppointment(request.Start, out reason);
            if (!available)
                return false;

            AddAppointment(request);
            return true;
        }
    }

    // Elimina una cita por su fecha de inicio (uso interno de la API).
    public bool RemoveAppointment(DateTime appointmentStart)
    {
        // Convertir a UTC para evitar errores con PostgreSQL timestamp with time zone.
        var startUtc = ToUtc(appointmentStart);
        var cita = _context.Appointments.FirstOrDefault(a => a.Start == startUtc);
        if (cita is null) return false;
        _context.Appointments.Remove(cita);
        _context.SaveChanges();
        return true;
    }

    // Regla: cancelación con al menos 2 horas de anticipación.
    public bool CanCancelAppointment(DateTime appointmentStart, out string? reason)
    {
        reason = null;
        // Convertir a UTC para evitar errores con PostgreSQL timestamp with time zone.
        var startUtc = ToUtc(appointmentStart);
        var cita = _context.Appointments.FirstOrDefault(a => a.Start == startUtc);
        DateTime now = DateTime.UtcNow.AddHours(-4);
        
        if (cita == null)
        {
            reason = "Esta cita no exsite";
            return false;
        }

        if (now > cita.Start.AddHours(-2))
        {
            reason = "Se necesita minimo 2 horas de antelacion para cancelar una cita.";
            return false;
        }

        return true;
    }

    // Regla: reprogramación con al menos 24 horas de anticipación para la cita original.
    public bool CanRescheduleAppointment(DateTime appointmentStart, DateTime newStart, out string? reason)
    {
        reason = null;
        // Convertir a UTC para evitar errores con PostgreSQL timestamp with time zone.
        var startUtc = ToUtc(appointmentStart);
        var cita = _context.Appointments.FirstOrDefault(a => a.Start == startUtc);
        
    if (cita == null)
        {
            reason = "Esta cita no exsite";
            return false;
        }

        DateTime now = DateTime.UtcNow.AddHours(-4);
        
        if (now > cita.Start.AddHours(-24))
        {
            reason = "Se necesita minimo 24 horas de antelacion para editar una cita.";
            return false;
        }
        
        string? ignoreReason;
        return CanCreateAppointment(ToUtc(newStart), out ignoreReason);
    }

    public bool TryCancelAppointment(DateTime appointmentStart, string clientEmail, out string? reason)
    {
        lock (_creationLock)
        {
            reason = null;
            var startUtc = ToUtc(appointmentStart);
            var cita = _context.Appointments.FirstOrDefault(a => a.Start == startUtc);

            if (cita is null)
            {
                reason = "Cita no encontrada.";
                return false;
            }

            if (!string.Equals(cita.ClientEmail.Trim(), clientEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                reason = "El correo no corresponde a la cita.";
                return false;
            }

            var now = DateTime.UtcNow.AddHours(-4);
            if (now > cita.Start.AddHours(-2))
            {
                reason = "Se necesita un mínimo de 2 horas de anticipación para cancelar.";
                return false;
            }

            _context.Appointments.Remove(cita);
            _context.SaveChanges();
            return true;
        }
    }

    public bool TryRescheduleAppointment(DateTime appointmentStart, DateTime newStart, string clientEmail, out string? reason)
    {
        lock (_creationLock)
        {
            reason = null;
            var currentStartUtc = ToUtc(appointmentStart);
            var cita = _context.Appointments.FirstOrDefault(a => a.Start == currentStartUtc);

            if (cita is null)
            {
                reason = "Cita no encontrada.";
                return false;
            }

            if (!string.Equals(cita.ClientEmail.Trim(), clientEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                reason = "El correo no corresponde a la cita.";
                return false;
            }

            var now = DateTime.UtcNow.AddHours(-4);
            if (now > cita.Start.AddHours(-24))
            {
                reason = "Se necesita un mínimo de 24 horas de anticipación para reprogramar.";
                return false;
            }

            var newStartLocal = DateTime.SpecifyKind(newStart, DateTimeKind.Unspecified);
            var schedule = _context.WorkSchedules.FirstOrDefault(w =>
                w.DayOfWeek == newStartLocal.DayOfWeek && w.IsWorkingDay);

            if (schedule is null ||
                newStartLocal.TimeOfDay < schedule.OpenTime ||
                newStartLocal.AddMinutes(AppointmentDurationMinutes).TimeOfDay > schedule.CloseTime)
            {
                reason = "El nuevo horario está fuera del horario laboral.";
                return false;
            }

            var newStartUtc = ToUtc(newStartLocal);
            var newEndUtc = newStartUtc.AddMinutes(AppointmentDurationMinutes);
            var overlaps = _context.Appointments.Any(a =>
                a.Id != cita.Id && newStartUtc < a.End && newEndUtc > a.Start);

            if (overlaps)
            {
                reason = "El nuevo horario ya no está disponible.";
                return false;
            }

            if (newStartUtc < now.AddHours(1))
            {
                reason = "La nueva cita debe reservarse con al menos 1 hora de anticipación.";
                return false;
            }

            if (newStartUtc > now.AddDays(30))
            {
                reason = "La nueva cita no puede superar 30 días de anticipación.";
                return false;
            }

            cita.Start = newStartUtc;
            cita.End = newEndUtc;
            cita.ReminderSent = false;
            _context.SaveChanges();
            return true;
        }
    }
}
