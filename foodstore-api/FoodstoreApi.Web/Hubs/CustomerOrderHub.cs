using System.Security.Cryptography;
using System.Text;
using FoodstoreApi.Usecase.Interfaces;
using FoodstoreApi.Usecase.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FoodstoreApi.Web.Hubs;

[AllowAnonymous]
public sealed class CustomerOrderHub(IOrderRepository orders) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var request = Context.GetHttpContext()?.Request;
        var orderCode = request?.Query["orderCode"].ToString();
        var token = request?.Query["accessToken"].ToString();
        var order = string.IsNullOrWhiteSpace(orderCode) ? null : await orders.GetPublicByCodeAsync(orderCode, Context.ConnectionAborted);
        var suppliedHash = OrderService.HashToken(token ?? string.Empty);
        if (order is null || string.IsNullOrWhiteSpace(order.PublicAccessTokenHash) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(order.PublicAccessTokenHash), Encoding.UTF8.GetBytes(suppliedHash)))
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, CustomerOrderGroups.Order(order.Id), Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}

public static class CustomerOrderGroups
{
    public static string Order(Guid orderId) => $"customer-order:{orderId:N}";
}
