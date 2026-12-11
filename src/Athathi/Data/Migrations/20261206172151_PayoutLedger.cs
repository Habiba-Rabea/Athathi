using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athathi.Data.Migrations
{
    /// <inheritdoc />
    public partial class PayoutLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CommissionAmount",
                table: "VendorPayouts",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "VendorPayouts",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<decimal>(
                name: "NetAmount",
                table: "VendorPayouts",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "OrderId",
                table: "VendorPayouts",
                type: "uniqueidentifier",
                nullable: true);

            // Backfill the stored amounts of payouts created before this migration.
            migrationBuilder.Sql("""
                UPDATE [VendorPayouts]
                SET [CreatedAt] = SYSUTCDATETIME(),
                    [CommissionAmount] = ROUND([GrossAmount] * [CommissionRate] / 100.0, 2),
                    [NetAmount] = [GrossAmount] - ROUND([GrossAmount] * [CommissionRate] / 100.0, 2)
                WHERE [GrossAmount] > 0 AND [CommissionAmount] = 0 AND [NetAmount] = 0;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_VendorPayouts_OrderId",
                table: "VendorPayouts",
                column: "OrderId",
                unique: true,
                filter: "[OrderId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_VendorPayouts_Orders_OrderId",
                table: "VendorPayouts",
                column: "OrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_VendorPayouts_Orders_OrderId",
                table: "VendorPayouts");

            migrationBuilder.DropIndex(
                name: "IX_VendorPayouts_OrderId",
                table: "VendorPayouts");

            migrationBuilder.DropColumn(
                name: "CommissionAmount",
                table: "VendorPayouts");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "VendorPayouts");

            migrationBuilder.DropColumn(
                name: "NetAmount",
                table: "VendorPayouts");

            migrationBuilder.DropColumn(
                name: "OrderId",
                table: "VendorPayouts");
        }
    }
}
