using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Umbraco.AI.Agent.Conversations.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class UmbracoAIConversations_Collaboration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AddedByUserKey",
                table: "umbracoAIConversationsProjectResource",
                type: "uniqueidentifier",
                nullable: true);

            // Keep the data: rename, then lift the 4000-character limit. The JSON inside is read in
            // both its old (plain id array) and new (id with addedBy) forms.
            migrationBuilder.RenameColumn(
                name: "ContextIds",
                table: "umbracoAIConversationsProject",
                newName: "Contexts");

            migrationBuilder.AlterColumn<string>(
                name: "Contexts",
                table: "umbracoAIConversationsProject",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SenderUserKey",
                table: "umbracoAIConversationsMessage",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AddedByUserKey",
                table: "umbracoAIConversationsConversationResource",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActiveRunHeartbeatAt",
                table: "umbracoAIConversationsConversation",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ActiveRunUserKey",
                table: "umbracoAIConversationsConversation",
                type: "uniqueidentifier",
                nullable: true);

            // Keep the data: rename, then lift the 4000-character limit. The JSON inside is read in
            // both its old (plain id array) and new (id with addedBy) forms.
            migrationBuilder.RenameColumn(
                name: "ContextIds",
                table: "umbracoAIConversationsConversation",
                newName: "Contexts");

            migrationBuilder.AlterColumn<string>(
                name: "Contexts",
                table: "umbracoAIConversationsConversation",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "umbracoAIConversationsProjectShare",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SharedWithUserKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SharedByUserKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScopeMode = table.Column<int>(type: "int", nullable: false),
                    DateShared = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DateRevoked = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_umbracoAIConversationsProjectShare", x => x.Id);
                    table.ForeignKey(
                        name: "FK_umbracoAIConversationsProjectShare_umbracoAIConversationsProject_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "umbracoAIConversationsProject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_umbracoAIConversationsProjectShare_ProjectId_SharedWithUserKey",
                table: "umbracoAIConversationsProjectShare",
                columns: new[] { "ProjectId", "SharedWithUserKey" },
                unique: true,
                filter: "DateRevoked IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_umbracoAIConversationsProjectShare_SharedWithUserKey",
                table: "umbracoAIConversationsProjectShare",
                column: "SharedWithUserKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "umbracoAIConversationsProjectShare");

            migrationBuilder.DropColumn(
                name: "AddedByUserKey",
                table: "umbracoAIConversationsProjectResource");


            migrationBuilder.DropColumn(
                name: "SenderUserKey",
                table: "umbracoAIConversationsMessage");

            migrationBuilder.DropColumn(
                name: "AddedByUserKey",
                table: "umbracoAIConversationsConversationResource");

            migrationBuilder.DropColumn(
                name: "ActiveRunHeartbeatAt",
                table: "umbracoAIConversationsConversation");

            migrationBuilder.DropColumn(
                name: "ActiveRunUserKey",
                table: "umbracoAIConversationsConversation");


            migrationBuilder.AlterColumn<string>(
                name: "Contexts",
                table: "umbracoAIConversationsProject",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.RenameColumn(
                name: "Contexts",
                table: "umbracoAIConversationsProject",
                newName: "ContextIds");

            migrationBuilder.AlterColumn<string>(
                name: "Contexts",
                table: "umbracoAIConversationsConversation",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.RenameColumn(
                name: "Contexts",
                table: "umbracoAIConversationsConversation",
                newName: "ContextIds");
        }
    }
}
