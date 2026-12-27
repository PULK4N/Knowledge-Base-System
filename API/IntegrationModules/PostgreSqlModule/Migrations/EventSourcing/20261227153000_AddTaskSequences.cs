using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PostgreSqlModule.Migrations.EventSourcing;

[DbContext(typeof(PostgreSqlEventSourcingDbContext))]
[Migration("20261227153000_AddTaskSequences")]
public sealed class AddTaskSequences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TaskSequences",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                CurrentStepNumber = table.Column<int>(type: "integer", nullable: false),
                StepCount = table.Column<int>(type: "integer", nullable: false),
                IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ProjectedOrderNumber = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_TaskSequences", entry => entry.Id));

        migrationBuilder.CreateIndex("IX_TaskSequences_IsCompleted_UpdatedAt", "TaskSequences",
            new[] { "IsCompleted", "UpdatedAt" });
        migrationBuilder.CreateIndex("IX_TaskSequences_ProjectId_IsCompleted_UpdatedAt", "TaskSequences",
            new[] { "ProjectId", "IsCompleted", "UpdatedAt" });
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("TaskSequences");
}
