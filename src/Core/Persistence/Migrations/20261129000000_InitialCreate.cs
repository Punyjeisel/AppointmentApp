using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AppointmentApp.Core.src.Core.Persistence.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Appointments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                End = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ClientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ClientEmail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ReminderSent = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Appointments", x => x.Id));

        migrationBuilder.CreateTable(
            name: "WorkSchedules",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                OpenTime = table.Column<TimeSpan>(type: "interval", nullable: false),
                CloseTime = table.Column<TimeSpan>(type: "interval", nullable: false),
                IsWorkingDay = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_WorkSchedules", x => x.Id));

        migrationBuilder.InsertData(
            table: "WorkSchedules",
            columns: new[] { "Id", "DayOfWeek", "OpenTime", "CloseTime", "IsWorkingDay" },
            values: new object[,]
            {
                { 1, 0, TimeSpan.Zero, TimeSpan.Zero, false },
                { 2, 1, new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0), true },
                { 3, 2, new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0), true },
                { 4, 3, new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0), true },
                { 5, 4, new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0), true },
                { 6, 5, new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0), true },
                { 7, 6, new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0), true }
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Appointments");
        migrationBuilder.DropTable(name: "WorkSchedules");
    }
}
