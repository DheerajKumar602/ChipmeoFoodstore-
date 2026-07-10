using FoodstoreApi.Usecase.DTOs.Addon;
using FoodstoreApi.Usecase.DTOs.Combo;
using FoodstoreApi.Usecase.DTOs.MenuItem;
using FoodstoreApi.Usecase.DTOs.Order;
using FoodstoreApi.Usecase.DTOs.Payment;

namespace FoodstoreApi.Usecase.DTOs.PublicOrdering;

public sealed record PublicOrderingContextDto(
    string OrganizationName, string BranchName, string? Address, string Currency,
    string Channel, string? SourceName, bool DigitalPaymentEnabled, bool CounterPaymentEnabled,
    int ExpiryMinutes, IReadOnlyList<string> FulfillmentTypes,
    IReadOnlyList<MenuItemDto> MenuItems, IReadOnlyList<ComboDto> Combos, IReadOnlyList<AddonDto> Addons);

public sealed class CreatePublicOrderDto
{
    public string FulfillmentType { get; set; } = string.Empty;
    public string PaymentSelection { get; set; } = string.Empty;
    public string GuestName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? DiscountCode { get; set; }
    public List<CreateOrderItemDto> Items { get; set; } = [];
}

public sealed record PublicOrderCreatedDto(
    Guid Id, string OrderCode, string Status, decimal SubtotalAmount, decimal DiscountAmount,
    decimal VatAmount, decimal TotalAmount, string Currency, string AccessToken, DateTime ExpiresAt,
    string FulfillmentType, string PaymentSelection);

public sealed record PublicOrderStatusDto(
    Guid Id, string OrderCode, string Status, string CustomerStatus, string FulfillmentType,
    string PaymentSelection, string? SourceName, string GuestName, string GuestPhone, decimal SubtotalAmount,
    decimal DiscountAmount, decimal VatAmount, decimal TotalAmount, string Currency,
    DateTime CreatedAt, DateTime? PaidAt, DateTime? ExpiresAt, IReadOnlyList<OrderItemDto> Items);

public sealed record PublicOrderingSettingsDto(
    Guid BranchId, bool Enabled, bool DigitalPaymentEnabled, bool CounterPaymentEnabled,
    int ExpiryMinutes, bool KioskConfigured);

public sealed record UpdatePublicOrderingSettingsDto(
    bool Enabled, bool DigitalPaymentEnabled, bool CounterPaymentEnabled, int ExpiryMinutes);

public sealed record PublicOrderingTokenDto(string Token, string RelativeUrl);

public sealed record PublicPaymentIntentDto(PaymentIntentDto Intent, string OrderCode);
