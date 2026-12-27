using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PostgreSqlModule.Migrations.EventSourcing;

/// <summary>No sequence could fail before this column existed, so false is right for every stored row.</summary>
[DbContext(typeof(PostgreSqlEventSourcingDbContext))]
[Migration("20261227230000_AddTaskSequenceFailure")]
public sealed class AddTaskSequenceFailure : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<bool>("IsFailed", "TaskSequences", type: "boolean", nullable: false, defaultValue: false);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("IsFailed", "TaskSequences");
}
