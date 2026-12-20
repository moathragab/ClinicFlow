using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicFlow.Server.Common.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDoctorBioAr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BioAr",
                table: "Doctors",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE "Doctors" SET "BioAr" = 'استشارية أمراض القلب والقسطرة التداخلية، متخصصة في الوقاية القلبية وتشخيص تخطيط القلب.' WHERE "FullName" LIKE '%Layla%';
                UPDATE "Doctors" SET "BioAr" = 'استشارية طب المخ والأعصاب، متخصصة في علاج الصداع النصفي واضطرابات النوم والأشعة العصبية.' WHERE "FullName" LIKE '%Nadia%';
                UPDATE "Doctors" SET "BioAr" = 'أخصائي الأمراض الجلدية، متخصص في علاج الحالات الجلدية السريرية والحساسية.' WHERE "FullName" LIKE '%Kareem%';
                UPDATE "Doctors" SET "BioAr" = 'أخصائية طب الأطفال، متخصصة في رعاية الرضع والتطعيمات وأمراض الجهاز التنفسي.' WHERE "FullName" LIKE '%Salma%';
                UPDATE "Doctors" SET "BioAr" = "Bio" WHERE "BioAr" = '';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BioAr",
                table: "Doctors");
        }
    }
}
