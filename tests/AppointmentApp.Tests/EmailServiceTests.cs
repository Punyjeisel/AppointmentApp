using AppointmentApp.Core.Dto;
using AppointmentApp.Core.Interfaces;
using Xunit;

namespace AppointmentApp.Tests;

public class EmailServiceTests
{
    // SendConfirmationAsync debe guardar el destinatario y los datos de la cita.
    [Fact]
    public async Task SendConfirmationAsync_GuardaDestinatarioYCita()
    {
        var fake = new FakeEmailService();
        var cita = new AppointmentDto
        {
            Start = new DateTime(2026, 11, 23, 10, 0, 0),
            End = new DateTime(2026, 11, 23, 11, 0, 0),
            ClientName = "Juan Pérez"
        };

        await fake.SendConfirmationAsync("juan@example.com", cita);

        Assert.Equal("juan@example.com", fake.UltimoDestinatarioConfirmacion);
        Assert.Equal(cita, fake.UltimaConfirmacion);
        Assert.Equal("Juan Pérez", fake.UltimaConfirmacion?.ClientName);
    }

    // SendReminderAsync debe guardar el destinatario y los datos de la cita.
    [Fact]
    public async Task SendReminderAsync_GuardaDestinatarioYCita()
    {
        var fake = new FakeEmailService();
        var cita = new AppointmentDto
        {
            Start = new DateTime(2026, 11, 23, 14, 0, 0),
            End = new DateTime(2026, 11, 23, 15, 0, 0),
            ClientName = "María García"
        };

        await fake.SendReminderAsync("maria@example.com", cita);

        Assert.Equal("maria@example.com", fake.UltimoDestinatarioRecordatorio);
        Assert.Equal(cita, fake.UltimoRecordatorio);
        Assert.Equal("María García", fake.UltimoRecordatorio?.ClientName);
    }

    // El contrato IEmailService permite implementaciones sin efectos secundarios reales (útil para pruebas).
    [Fact]
    public async Task FakeEmailService_NoLanzaExcepciones()
    {
        var fake = new FakeEmailService();
        var cita = new AppointmentDto
        {
            Start = new DateTime(2026, 11, 23, 9, 0, 0),
            End = new DateTime(2026, 11, 23, 10, 0, 0),
            ClientName = "Test"
        };

        var taskConfirm = fake.SendConfirmationAsync("test@test.com", cita);
        var taskReminder = fake.SendReminderAsync("test@test.com", cita);
        Assert.True(taskConfirm.IsCompletedSuccessfully);
        Assert.True(taskReminder.IsCompletedSuccessfully);
        await taskConfirm;
        await taskReminder;
    }

    [Fact]
    public async Task SendCancellationAsync_GuardaDestinatarioRazonYCita()
    {
        var fake = new FakeEmailService();
        var cita = new AppointmentDto
        {
            Start = new DateTime(2026, 12, 7, 10, 0, 0),
            End = new DateTime(2026, 12, 7, 11, 0, 0),
            ClientName = "Juan Pérez"
        };

        await fake.SendCancellationAsync("juan@example.com", cita, "Cambio de planes");

        Assert.Equal("juan@example.com", fake.UltimoDestinatarioCancelacion);
        Assert.Equal(cita, fake.UltimaCancelacion);
        Assert.Equal("Cambio de planes", fake.UltimaRazonCancelacion);
    }

    [Fact]
    public async Task SendRescheduleAsync_GuardaAmbosHorarios()
    {
        var fake = new FakeEmailService();
        var anterior = new AppointmentDto
        {
            Start = new DateTime(2026, 12, 7, 10, 0, 0),
            End = new DateTime(2026, 12, 7, 11, 0, 0)
        };
        var nueva = new AppointmentDto
        {
            Start = new DateTime(2026, 12, 9, 14, 0, 0),
            End = new DateTime(2026, 12, 9, 15, 0, 0)
        };

        await fake.SendRescheduleAsync("juan@example.com", anterior, nueva);

        Assert.Equal("juan@example.com", fake.UltimoDestinatarioReprogramacion);
        Assert.Equal(anterior, fake.UltimaReprogramacionAnterior);
        Assert.Equal(nueva, fake.UltimaReprogramacionNueva);
    }
}
