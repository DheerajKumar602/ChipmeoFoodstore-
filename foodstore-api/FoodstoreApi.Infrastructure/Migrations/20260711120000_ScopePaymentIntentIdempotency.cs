using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FoodstoreApi.Infrastructure.Migrations;

public partial class ScopePaymentIntentIdempotency : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_payment_intents_idempotency_key",
            table: "payment_intents");

        migrationBuilder.CreateIndex(
            name: "IX_payment_intents_order_id_idempotency_key",
            table: "payment_intents",
            columns: new[] { "order_id", "idempotency_key" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_payment_intents_order_id_idempotency_key",
            table: "payment_intents");

        migrationBuilder.CreateIndex(
            name: "IX_payment_intents_idempotency_key",
            table: "payment_intents",
            column: "idempotency_key",
            unique: true);
    }
}
