using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SophieHR.Api.Data;

#nullable disable

namespace SophieHR.Api.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261206122555_UniqueDepartmentNamePerCompany")]
    public partial class UniqueDepartmentNamePerCompany : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                WITH ranked_departments AS (
                    SELECT ""Id"",
                           ""CompanyId"",
                           ""Name"",
                           ROW_NUMBER() OVER (
                               PARTITION BY ""CompanyId"", ""Name""
                               ORDER BY ""CreatedDate"", ""Id""
                           ) AS duplicate_number
                    FROM ""Departments""
                ),
                duplicate_mappings AS (
                    SELECT duplicate.""Id"" AS duplicate_id,
                           keeper.""Id"" AS keeper_id
                    FROM ranked_departments duplicate
                    JOIN ranked_departments keeper
                      ON keeper.""CompanyId"" = duplicate.""CompanyId""
                     AND keeper.""Name"" = duplicate.""Name""
                     AND keeper.duplicate_number = 1
                    WHERE duplicate.duplicate_number > 1
                )
                UPDATE ""AspNetUsers"" user_row
                SET ""DepartmentId"" = mapping.keeper_id
                FROM duplicate_mappings mapping
                WHERE user_row.""DepartmentId"" = mapping.duplicate_id;

                DELETE FROM ""Departments"" d
                USING (
                    SELECT ""Id"",
                           ROW_NUMBER() OVER (
                               PARTITION BY ""CompanyId"", ""Name""
                               ORDER BY ""CreatedDate"", ""Id""
                           ) AS duplicate_number
                    FROM ""Departments""
                ) duplicates
                WHERE d.""Id"" = duplicates.""Id""
                  AND duplicates.duplicate_number > 1;
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_CompanyId_Name",
                table: "Departments",
                columns: new[] { "CompanyId", "Name" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Departments_CompanyId_Name",
                table: "Departments");
        }
    }
}
