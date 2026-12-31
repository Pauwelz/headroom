using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Headroom.Migrations;

/// <inheritdoc />
public partial class UnmapUnusedColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The model no longer maps four columns, but they stay: 0.9.0 still maps them, so a rollback must work.
        // A later release drops them (#190). The default lets an insert leave out ErasedCount.
        migrationBuilder.AlterColumn<int>(
            name: "ErasedCount",
            table: "InstanceSettings",
            type: "integer",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "integer");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "ErasedCount",
            table: "InstanceSettings",
            type: "integer",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer",
            oldDefaultValue: 0);
    }
}
