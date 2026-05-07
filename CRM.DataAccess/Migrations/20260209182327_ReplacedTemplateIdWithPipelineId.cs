using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ReplacedTemplateIdWithPipelineId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "TemplateId",
                table: "Leads",
                newName: "PipelineId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_PipelineId",
                table: "Leads",
                column: "PipelineId");

            migrationBuilder.AddForeignKey(
                name: "FK_Leads_Pipelines_PipelineId",
                table: "Leads",
                column: "PipelineId",
                principalTable: "Pipelines",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Leads_Pipelines_PipelineId",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_Leads_PipelineId",
                table: "Leads");

            migrationBuilder.RenameColumn(
                name: "PipelineId",
                table: "Leads",
                newName: "TemplateId");
        }
    }
}
