namespace FoodstoreApi.Core.Constants;

public static class PublicOrderChannel
{
    public const string Kiosk = "kiosk";
    public const string TableQr = "table_qr";
    public static readonly HashSet<string> All = [Kiosk, TableQr];
}

public static class PublicOrderFulfillment
{
    public const string TableService = "table_service";
    public const string CounterEatIn = "counter_eat_in";
    public const string Takeaway = "takeaway";
    public static readonly HashSet<string> All = [TableService, CounterEatIn, Takeaway];
}

public static class PublicOrderPaymentSelection
{
    public const string Digital = "digital";
    public const string PayAtCounter = "pay_at_counter";
    public static readonly HashSet<string> All = [Digital, PayAtCounter];
}
