using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PostgreSqlModule.Migrations.EventSourcing
{
    /// <inheritdoc />
    public partial class SeedDefaultToolsPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE "GeneralPolicyTexts"
                    ALTER COLUMN "DefaultToolsPolicy" TYPE text USING COALESCE("DefaultToolsPolicy", '');
                ALTER TABLE "GeneralPolicyTexts" ALTER COLUMN "DefaultToolsPolicy" SET NOT NULL;

                DO $seed$
                DECLARE
                    policy_id constant uuid := '00000000-0000-0000-0000-000000000002';
                    executor_id constant uuid := '01a1bb03-e1ae-7e1a-a7c5-4346f6896ff9';
                    event_name constant text := 'DefaultToolsPolicyUpdatedV1';
                    machine constant text := 'general-policies-state-machine';
                    event_time constant timestamptz := CURRENT_TIMESTAMP;
                    next_order bigint;
                    payload constant text := json_build_object('Template', $template$# Knowledge Base tools

                Locate the Knowledge Base repository and use the scripts in its `scripts/` directory. Reuse the repository location once found.

                Run scripts directly with Python. Use `--help` when needed and reuse help already available in context.

                {{skill_scripts}}
                {{feature_scripts}}
                {{policy_scripts}}
                {{memory_scripts}}
                {{project_scripts}}
                {{task_scripts}}
                {{schedule_scripts}}
                {{host_scripts}}
                {{knowledge_scripts}}$template$)::text;
                BEGIN
                    IF EXISTS (SELECT 1 FROM "SerializedEventPayload"
                               WHERE "AggregateId" = policy_id AND "EventName" = event_name) THEN
                        RETURN;
                    END IF;

                    SELECT COALESCE(MAX("OrderNumber"), 0) + 1 INTO next_order
                    FROM "SerializedEventPayload" WHERE "AggregateId" = policy_id;

                    INSERT INTO "SerializedEventPayload"
                        ("AggregateId", "OrderNumber", "Timestamp", "EventExecutor", "EventName", "StateMachineId", "SerializedJsonData")
                    VALUES (policy_id, next_order, event_time, executor_id, event_name, machine, payload);

                    INSERT INTO "SerializedPayloadMessage"
                        ("AggregateId", "SerializedEventExecutionInfo", "SerializedEventData", "ExecutionAttempts", "Status")
                    VALUES (policy_id, json_build_object(
                        'Timestamp', event_time,
                        'AggregateId', json_build_object('Value', policy_id),
                        'EventExecutor', json_build_object('Value', executor_id),
                        'OnBehalfOf', NULL, 'OrderNumber', next_order, 'EventName', event_name,
                        'StateMachineId', machine, 'NewState', NULL
                    )::text, payload, 0, 0);
                END
                $seed$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "DefaultToolsPolicy",
                table: "GeneralPolicyTexts",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");
        }
    }
}
