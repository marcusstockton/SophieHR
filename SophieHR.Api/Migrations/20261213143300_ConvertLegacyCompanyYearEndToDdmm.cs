using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SophieHR.Api.Data;

#nullable disable

namespace SophieHR.Api.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261213143300_ConvertLegacyCompanyYearEndToDdmm")]
    public partial class ConvertLegacyCompanyYearEndToDdmm : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "CompanyConfigs"
                SET "YearEnd" = 3112
                WHERE "YearEnd" = 1231
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "CompanyConfigs"
                SET "YearEnd" = 1231
                WHERE "YearEnd" = 3112
                """);
        }
    }
}
