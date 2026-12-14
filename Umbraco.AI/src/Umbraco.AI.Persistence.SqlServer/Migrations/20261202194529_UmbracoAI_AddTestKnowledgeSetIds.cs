using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Umbraco.AI.Persistence.SqlServer.Migrations;

/// <inheritdoc />
public partial class UmbracoAI_AddTestKnowledgeSetIds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "KnowledgeSetIds",
            table: "umbracoAITestRun",
            type: "nvarchar(4000)",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "KnowledgeSetIds",
            table: "umbracoAITest",
            type: "nvarchar(4000)",
            maxLength: 4000,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "KnowledgeSetIds",
            table: "umbracoAITestRun");

        migrationBuilder.DropColumn(
            name: "KnowledgeSetIds",
            table: "umbracoAITest");
    }
}
