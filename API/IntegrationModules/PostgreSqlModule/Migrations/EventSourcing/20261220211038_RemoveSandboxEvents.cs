using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PostgreSqlModule.Migrations.EventSourcing
{
    /// <inheritdoc />
    public partial class RemoveSandboxEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Host action runs and sandbox messages now travel only on Artemis queues, and the sandbox task and
            // runtime state machines were replaced by agent tasks. Their event classes are gone, so their stored
            // events and any outbox messages for those aggregates are deleted. Down cannot bring them back.
            migrationBuilder.Sql(
            """
            DELETE FROM "SerializedPayloadMessage"
            WHERE "AggregateId" IN (
                SELECT "AggregateId" FROM "SerializedEventPayload" WHERE "StateMachineId" IN (
                'sandbox-request-state-machine', 'sandbox-message-state-machine',
                'sandbox-task-state-machine', 'sandbox-runtime-state-machine'));

            DELETE FROM "UniqueConstraints"
            WHERE "AggregateId" IN (
                SELECT "AggregateId" FROM "SerializedEventPayload" WHERE "StateMachineId" IN (
                'sandbox-request-state-machine', 'sandbox-message-state-machine',
                'sandbox-task-state-machine', 'sandbox-runtime-state-machine'));

            DELETE FROM "SerializedEventPayload"
            WHERE "StateMachineId" IN (
                'sandbox-request-state-machine', 'sandbox-message-state-machine',
                'sandbox-task-state-machine', 'sandbox-runtime-state-machine');
            """);

            migrationBuilder.DropTable(
                name: "HostActionRequests");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HostActionRequests",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActionName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectedOrderNumber = table.Column<long>(type: "bigint", nullable: false),
                    RepositoryPath = table.Column<string>(type: "text", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RunnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    Script = table.Column<string>(type: "text", nullable: false),
                    Shell = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TimeoutSeconds = table.Column<double>(type: "double precision", nullable: false),
                    Weight = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HostActionRequests", x => x.RequestId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HostActionRequests_Status_RepositoryPath_RequestedAt",
                table: "HostActionRequests",
                columns: new[] { "Status", "RepositoryPath", "RequestedAt" });
        }
    }
}
