using AppointmentApp.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace AppointmentApp.Core.Persistence;

// Contexto de base de datos para citas.
// Conecta el código con PostgreSQL a través de Entity Framework Core.
public sealed class AppointmentDbContext : DbContext
{
    public AppointmentDbContext( DbContextOptions<AppointmentDbContext> options) : base(options) 
    {
    }

    public DbSet<Appointment> Appointments { get; set; }
    public DbSet<WorkSchedule> WorkSchedules { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.ClientName).IsRequired().HasMaxLength(200);
            entity.Property(a => a.ClientEmail).IsRequired().HasMaxLength(200);
        });

        modelBuilder.Entity<WorkSchedule>(entity =>
        {
            entity.HasKey(w => w.Id);
            entity.Property(w => w.DayOfWeek).IsRequired();
        });

        // ================= DATOS INICIALES: HORARIOS LABORALES =================
        // Se insertan automáticamente al crear la base de datos con dotnet ef database update.
        modelBuilder.Entity<WorkSchedule>().HasData(
            new WorkSchedule { Id = 1, DayOfWeek = DayOfWeek.Sunday,    OpenTime = new TimeSpan(0, 0, 0), CloseTime = new TimeSpan(0, 0, 0), IsWorkingDay = false },
            new WorkSchedule { Id = 2, DayOfWeek = DayOfWeek.Monday,    OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { Id = 3, DayOfWeek = DayOfWeek.Tuesday,   OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { Id = 4, DayOfWeek = DayOfWeek.Wednesday, OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { Id = 5, DayOfWeek = DayOfWeek.Thursday,  OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { Id = 6, DayOfWeek = DayOfWeek.Friday,    OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(17, 0, 0), IsWorkingDay = true },
            new WorkSchedule { Id = 7, DayOfWeek = DayOfWeek.Saturday,  OpenTime = new TimeSpan(9, 0, 0), CloseTime = new TimeSpan(13, 0, 0), IsWorkingDay = true }
        );
    }
}
