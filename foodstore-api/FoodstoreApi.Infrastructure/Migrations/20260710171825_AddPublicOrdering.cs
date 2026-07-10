using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FoodstoreApi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicOrdering : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "public_ordering_token_hash",
                table: "sources",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "public_ordering_token_rotated_at",
                table: "sources",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "channel",
                table: "orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "fulfillment_type",
                table: "orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "guest_name",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "guest_phone",
                table: "orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_selection",
                table: "orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "public_access_token_hash",
                table: "orders",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "public_idempotency_key",
                table: "orders",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "unpaid_expires_at",
                table: "orders",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "public_ordering_counter_payment_enabled",
                table: "branches",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "public_ordering_digital_payment_enabled",
                table: "branches",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "public_ordering_enabled",
                table: "branches",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "public_ordering_expiry_minutes",
                table: "branches",
                type: "integer",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<string>(
                name: "public_ordering_kiosk_token_hash",
                table: "branches",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_orders_branch_id_public_idempotency_key",
                table: "orders",
                columns: new[] { "branch_id", "public_idempotency_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_orders_branch_id_public_idempotency_key",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "public_ordering_token_hash",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "public_ordering_token_rotated_at",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "channel",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "fulfillment_type",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "guest_name",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "guest_phone",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payment_selection",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "public_access_token_hash",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "public_idempotency_key",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "unpaid_expires_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "public_ordering_counter_payment_enabled",
                table: "branches");

            migrationBuilder.DropColumn(
                name: "public_ordering_digital_payment_enabled",
                table: "branches");

            migrationBuilder.DropColumn(
                name: "public_ordering_enabled",
                table: "branches");

            migrationBuilder.DropColumn(
                name: "public_ordering_expiry_minutes",
                table: "branches");

            migrationBuilder.DropColumn(
                name: "public_ordering_kiosk_token_hash",
                table: "branches");
        }
    }
}
