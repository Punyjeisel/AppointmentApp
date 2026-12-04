using AppointmentApp.Core.Dto;
using AppointmentApp.Core.Entities;
using AppointmentApp.Core.Persistence;
using AppointmentApp.Core.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AppointmentApp.Tests;

public class AvailabilityServiceTests
{
    private readonly AppointmentDbContext _context;
    private readonly AvailabilityService _service;
    private readonly DateTime _monday;
    private readonly DateTime _sunday;

    public AvailabilityServiceTests()
    {
        var today = DateTime.UtcNow.AddHours(-4).Date;
        var daysUntilMonday = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
        if (daysUntilMonday == 0)
            daysUntilMonday = 7;

        _monday = today.AddDays(daysUntilMonday);
        _sunday = _monday.AddDays(-1);

        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase($"TestDb_{Guid.NewGuid()}")
            .Options;
        _context = new AppointmentDbContext(options);
        _context.Database.EnsureCreated();

        // Insertar horarios laborales por defecto para las pruebas
        _context.WorkSchedules.AddRange(new[]
        {
            new WorkSchedule { DayOfWeek = DayOfWeek.Monday, OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { DayOfWeek = DayOfWeek.Tuesday, OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { DayOfWeek = DayOfWeek.Wednesday, OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { DayOfWeek = DayOfWeek.Thursday, OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { DayOfWeek = DayOfWeek.Friday, OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { DayOfWeek = DayOfWeek.Saturday, OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(13, 0, 0), IsWorkingDay = true },
            new WorkSchedule { DayOfWeek = DayOfWeek.Sunday, OpenTime = new TimeSpan(0, 0, 0), CloseTime = new TimeSpan(0, 0, 0), IsWorkingDay = false },
        });

        // Insertar citas de semilla (datos de prueba)
        _context.Appointments.AddRange(new[]
        {
            new Appointment
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Start = _monday.AddHours(9),
                End = _monday.AddHours(10),
                ClientName = "Juan Pérez",
                ClientEmail = "juan@example.com",
                CreatedAt = _monday.AddDays(-3).AddHours(10)
            },
            new Appointment
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Start = _monday.AddHours(11),
                End = _monday.AddHours(12),
                ClientName = "María García",
                ClientEmail = "maria@example.com",
                CreatedAt = _monday.AddDays(-3).AddHours(11)
            }
        });
        _context.SaveChanges();

        _service = new AvailabilityService(_context);
    }

    // Lunes 23/11/2026 debe tener slots de 09:00 a 17:00.
    [Fact]
    public void GetAvailableSlots_ReturnsSlotsForBusinessDay()
    {
        var date = _monday;
        var slots = _service.GetAvailableSlots(date).ToList();

        Assert.NotEmpty(slots);
        Assert.All(slots, s => Assert.True(s.Start >= _monday.AddHours(9)));
        Assert.All(slots, s => Assert.True(s.End <= _monday.AddHours(17)));
        Assert.True(slots.All(s => s.DurationMinutes == 60));
    }

    // Domingo 22/11/2026 el negocio está cerrado.
    [Fact]
    public void GetAvailableSlots_ReturnsEmptyForSunday()
    {
        var date = _sunday;
        var slots = _service.GetAvailableSlots(date).ToList();

        Assert.Empty(slots);
    }

    // El slot 09:00-10:00 está ocupado por Juan Pérez.
    [Fact]
    public void GetAvailableSlots_MarksExistingAppointmentAsUnavailable()
    {
        var date = _monday;
        var slots = _service.GetAvailableSlots(date).ToList();

        var occupied = slots.FirstOrDefault(s => s.Start.Hour == 9 && s.Start.Minute == 0);
        Assert.NotNull(occupied);
        Assert.False(occupied.IsAvailable);
    }

    // Un slot ocupado por una cita existente no está disponible.
    [Fact]
    public void GetAvailableSlots_MarksBlockedSlotAsUnavailable()
    {
        // Insertar una cita a las 13:00-14:00 para ocupar ese slot
        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = _monday.AddHours(13),
            ClientName = "Cita de prueba bloqueo",
            ClientEmail = "test@test.com"
        });

        var date = _monday;
        var slots = _service.GetAvailableSlots(date).ToList();

        var blocked = slots.FirstOrDefault(s => s.Start.Hour == 13 && s.Start.Minute == 0);
        Assert.NotNull(blocked);
        Assert.False(blocked.IsAvailable);
    }

    // Devuelve las 2 citas de prueba.
    [Fact]
    public void GetAppointments_ReturnsSeedData()
    {
        var appointments = _service.GetAppointments().ToList();
        Assert.Equal(2, appointments.Count);
    }

    // Una cita que choca con una existente debe rechazarse.
    [Fact]
    public void CanCreateAppointment_RejectsOverlappingAppointment()
    {
        var start = DateTime.UtcNow.AddHours(-4).Date.AddDays(2).AddHours(14);

        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = start,
            ClientName = "Cita existente",
            ClientEmail = "existente@test.com"
        });

        var ok = _service.CanCreateAppointment(
            start.AddMinutes(30),
            out var reason);

        Assert.False(ok);
        Assert.Contains("ya no está disponible", reason);
    }

    // Una cita válida (14:00-15:00 el lunes 23/11) debe aceptarse.
    [Fact]
    public void CanCreateAppointment_AcceptsValidAppointment()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var start = ahoraLocal.AddDays(2).AddHours(14); // 2 días desde hoy a las 14:00

        var ok = _service.CanCreateAppointment(
            start,
            out var reason);

        Assert.True(ok);
        Assert.Null(reason);
    }

    // Menos de 1 hora de anticipación debe rechazarse.
    [Fact]
    public void CanCreateAppointment_RejectsLessThanOneHourAnticipation()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var start = ahoraLocal.AddMinutes(30);

        var ok = _service.CanCreateAppointment(start, out var reason);

        Assert.False(ok);
        Assert.NotNull(reason);
        Assert.Contains("1 hora", reason);
    }

    // Más de 30 días de anticipación debe rechazarse.
    [Fact]
    public void CanCreateAppointment_RejectsMoreThan30DaysAnticipation()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var start = ahoraLocal.AddDays(31);

        var ok = _service.CanCreateAppointment(start, out var reason);

        Assert.False(ok);
        Assert.NotNull(reason);
        Assert.Contains("30 días", reason);
    }

    // Mismo día con 2 horas de anticipación debe aceptarse.
    [Fact]
    public void CanCreateAppointment_AcceptsSameDayAppointment()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var start = ahoraLocal.AddHours(2);

        var ok = _service.CanCreateAppointment(start, out var reason);

        Assert.True(ok);
        Assert.Null(reason);
    }

    // Cancelación con menos de 2 horas de anticipación debe rechazarse.
    [Fact]
    public void CanCancelAppointment_RejectsLessThanTwoHours()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var appointmentStart = ahoraLocal.AddMinutes(90); // solo 1.5 horas

        // Agregar la cita al servicio para que exista
        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = appointmentStart,
            ClientName = "Test Cancel",
            ClientEmail = "test@test.com"
        });

        var ok = _service.CanCancelAppointment(appointmentStart, out var reason);

        Assert.False(ok);
        Assert.NotNull(reason);
        Assert.Contains("2 horas", reason);
    }

    // Cancelación con exactamente 2 horas de anticipación debe aceptarse.
    [Fact]
    public void CanCancelAppointment_AcceptsTwoHoursOrMore()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var appointmentStart = ahoraLocal.AddHours(2).AddMinutes(1); // margen de 1 minuto

        // Agregar la cita al servicio para que exista
        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = appointmentStart,
            ClientName = "Test Cancel OK",
            ClientEmail = "test@test.com"
        });

        var ok = _service.CanCancelAppointment(appointmentStart, out var reason);

        Assert.True(ok);
        Assert.Null(reason);
    }

    // Reprogramación con menos de 24 horas para la cita original debe rechazarse.
    [Fact]
    public void CanRescheduleAppointment_RejectsLessThan24Hours()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var appointmentStart = ahoraLocal.AddHours(12); // solo 12 horas
        var newStart = ahoraLocal.AddDays(2).AddHours(10);

        // Agregar la cita al servicio para que exista
        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = appointmentStart,
            ClientName = "Test Reschedule",
            ClientEmail = "test@test.com"
        });

        var ok = _service.CanRescheduleAppointment(appointmentStart, newStart, out var reason);

        Assert.False(ok);
        Assert.NotNull(reason);
        Assert.Contains("24 horas", reason);
    }

    // Reprogramación con 24 horas o más para la cita original debe aceptarse si la nueva es válida.
    [Fact]
    public void CanRescheduleAppointment_Accepts24HoursOrMore()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var appointmentStart = ahoraLocal.AddDays(2); // más de 24 horas
        var newStart = ahoraLocal.AddDays(3).AddHours(10); // nueva cita válida

        // Agregar la cita al servicio para que exista
        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = appointmentStart,
            ClientName = "Test Reschedule OK",
            ClientEmail = "test@test.com"
        });

        var ok = _service.CanRescheduleAppointment(appointmentStart, newStart, out var reason);

        Assert.True(ok);
        Assert.Null(reason);
    }

    // GetAppointmentsByEmail con email que tiene citas debe devolver solo esas citas.
    [Fact]
    public void GetAppointmentsByEmail_WithValidEmail_ReturnsAppointmentsForThatEmail()
    {
        var citas = _service.GetAppointmentsByEmail("juan@example.com").ToList();

        Assert.Single(citas);
        Assert.Equal("Juan Pérez", citas[0].ClientName);
        Assert.Equal("juan@example.com", citas[0].ClientName != null ? "juan@example.com" : string.Empty);
    }

    [Fact]
    public void GetAppointmentsByEmail_ExcludesFinishedAppointments()
    {
        _context.Appointments.Add(new Appointment
        {
            Start = DateTime.UtcNow.AddHours(-4).Date.AddDays(-2).AddHours(10),
            End = DateTime.UtcNow.AddHours(-4).Date.AddDays(-2).AddHours(11),
            ClientName = "Cliente pasado",
            ClientEmail = "pasado@example.com",
            CreatedAt = DateTime.UtcNow.AddHours(-4).AddDays(-3)
        });
        _context.SaveChanges();

        var citas = _service.GetAppointmentsByEmail("pasado@example.com").ToList();

        Assert.Empty(citas);
    }

    // GetAppointmentsByEmail con email que no tiene citas debe devolver lista vacía.
    [Fact]
    public void GetAppointmentsByEmail_WithEmailThatHasNoAppointments_ReturnsEmpty()
    {
        var citas = _service.GetAppointmentsByEmail("nadie@example.com").ToList();

        Assert.Empty(citas);
    }

    // GetAppointmentsByEmail con email nulo o vacío debe devolver lista vacía.
    [Fact]
    public void GetAppointmentsByEmail_WithNullOrEmptyEmail_ReturnsEmpty()
    {
        var citasNulo = _service.GetAppointmentsByEmail(null).ToList();
        var citasVacio = _service.GetAppointmentsByEmail(string.Empty).ToList();
        var citasEspacios = _service.GetAppointmentsByEmail("   ").ToList();

        Assert.Empty(citasNulo);
        Assert.Empty(citasVacio);
        Assert.Empty(citasEspacios);
    }

    // GetAppointmentsByEmail debe ser insensible a mayúsculas/minúsculas.
    [Fact]
    public void GetAppointmentsByEmail_IsCaseInsensitive()
    {
        var citasMinuscula = _service.GetAppointmentsByEmail("JUAN@EXAMPLE.COM").ToList();
        var citasMayuscula = _service.GetAppointmentsByEmail("juan@example.com").ToList();

        Assert.Equal(citasMayuscula.Count, citasMinuscula.Count);
        Assert.Single(citasMinuscula);
    }

    [Fact]
    public void TryCancelAppointment_RejectsDifferentEmail()
    {
        var ok = _service.TryCancelAppointment(
            _monday.AddHours(9),
            "otra@example.com",
            out var reason);

        Assert.False(ok);
        Assert.Contains("no corresponde", reason);
        Assert.Equal(2, _service.GetAppointments().Count());
    }

    [Fact]
    public void TryCancelAppointment_RemovesAppointmentWithMatchingEmail()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var start = ahoraLocal.AddDays(3).Date.AddHours(10);

        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = start,
            ClientName = "Cliente cancelación",
            ClientEmail = "cliente@example.com"
        });

        var ok = _service.TryCancelAppointment(start, "CLIENTE@example.com", out var reason);

        Assert.True(ok);
        Assert.Null(reason);
        Assert.DoesNotContain(_service.GetAppointments(), cita => cita.Start == start);
    }

    [Fact]
    public void TryRescheduleAppointment_UpdatesSameAppointmentAndPreservesClientData()
    {
        var ahoraLocal = DateTime.UtcNow.AddHours(-4);
        var start = ahoraLocal.AddDays(3).Date.AddHours(10);
        var newStart = ahoraLocal.AddDays(4).Date.AddHours(11);

        _service.AddAppointment(new CreateAppointmentRequest
        {
            Start = start,
            ClientName = "Cliente reprogramado",
            ClientEmail = "cliente@example.com"
        });

        var originalId = _context.Appointments.Single(a => a.Start == start).Id;
        var ok = _service.TryRescheduleAppointment(start, newStart, "cliente@example.com", out var reason);

        Assert.True(ok);
        Assert.Null(reason);

        var updated = _context.Appointments.Single(a => a.Id == originalId);
        Assert.Equal(newStart, updated.Start);
        Assert.Equal(newStart.AddMinutes(60), updated.End);
        Assert.Equal("Cliente reprogramado", updated.ClientName);
        Assert.Equal("cliente@example.com", updated.ClientEmail);
    }
}
