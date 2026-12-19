using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PostgreSqlModule.Migrations.EventSourcing
{
    /// <inheritdoc />
    public partial class AddMemoryConversationCommentaries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MemoryConversationCommentaries",
                columns: table => new
                {
                    MemoryAggregateId = table.Column<Guid>(type: "uuid", nullable: false),
                    PromptId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<string>(type: "text", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemoryConversationCommentaries", x => new { x.MemoryAggregateId, x.PromptId, x.ItemId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemoryConversationCommentaries_MemoryAggregateId_Timestamp",
                table: "MemoryConversationCommentaries",
                columns: new[] { "MemoryAggregateId", "Timestamp" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemoryConversationCommentaries");
        }
    }
}
