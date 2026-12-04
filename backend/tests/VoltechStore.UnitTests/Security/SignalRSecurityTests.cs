using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VoltechStore.Api.Hubs;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;

namespace VoltechStore.UnitTests.Security;

public sealed class SignalRSecurityTests(SecurityApi api) : IClassFixture<SecurityApi>
{
    private static readonly Uri HubUrl = new("wss://localhost/orderHub");
    private const char Separator = '\u001e';

    [Fact]
    public async Task AnonymousAndInvalidTokensCannotNegotiate()
    {
        using var client = api.CreateClient();
        using var anonymous = await client.PostAsync("https://localhost/orderHub/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "invalid-test-token");
        using var invalid = await client.PostAsync("https://localhost/orderHub/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
    }

    [Fact]
    public async Task EventsReachOnlyAdminsOrTheIntendedUser()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct = timeout.Token;
        using var admin = await ConnectAsync(1, UserRole.Admin, ct);
        using var shipper = await ConnectAsync(2, UserRole.Shipper, ct);
        using var customer = await ConnectAsync(3, UserRole.Customer, ct);
        using var otherShipper = await ConnectAsync(4, UserRole.Shipper, ct);
        using var otherCustomer = await ConnectAsync(5, UserRole.Customer, ct);
        var notifications = api.Services.GetRequiredService<OrderNotifications>();
        var order = new OrderDto(42, "ORD-TEST", "Confirmed", "Paid", "VNPay", 100_000m, DateTime.UtcNow, null, []);
        var shipment = new ShipmentDto(42, order.OrderCode, "Delivered", "Paid", 2, DateTime.UtcNow, 1);

        await notifications.NewOrderAsync(order);
        await notifications.AssignedAsync(shipment, 2);
        await notifications.DeliveredAsync(shipment, 3);

        // A final marker on each connection bounds the assertions without timing-based negative checks.
        const int markerId = 999;
        for (var userId = 1; userId <= 5; userId++)
            await notifications.DeliveredAsync(shipment with { Id = markerId }, userId);

        Assert.Equal([nameof(IOrderHubClient.ReceiveNewOrder)], await ReadUntilMarkerAsync(admin, markerId, ct));
        Assert.Equal([nameof(IOrderHubClient.OrderAssigned)], await ReadUntilMarkerAsync(shipper, markerId, ct));
        Assert.Equal([nameof(IOrderHubClient.OrderDelivered)], await ReadUntilMarkerAsync(customer, markerId, ct));
        Assert.Empty(await ReadUntilMarkerAsync(otherShipper, markerId, ct));
        Assert.Empty(await ReadUntilMarkerAsync(otherCustomer, markerId, ct));
    }

    private async Task<WebSocket> ConnectAsync(int id, UserRole role, CancellationToken ct)
    {
        var generator = api.Services.GetRequiredService<IJwtTokenGenerator>();
        var (token, _) = generator.GenerateAccessToken(new User { Id = id, Role = role });
        var socket = await api.Server.CreateWebSocketClient().ConnectAsync(
            new UriBuilder(HubUrl) { Query = $"access_token={Uri.EscapeDataString(token)}" }.Uri, ct);
        try
        {
            await SendAsync(socket, """{"protocol":"json","version":1}""", ct);
            var handshake = Assert.Single(await ReadAsync(socket, ct));
            Assert.False(handshake.TryGetProperty("error", out _));

            // The server can dispatch an invocation only after OnConnectedAsync has completed.
            await SendAsync(socket, """{"type":1,"invocationId":"ready","target":"SecurityTestReady","arguments":[]}""", ct);
            while (true)
            {
                var frames = await ReadAsync(socket, ct);
                if (frames.Any(frame => frame.TryGetProperty("invocationId", out var idValue) && idValue.GetString() == "ready"))
                    return socket;
            }
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static async Task<string[]> ReadUntilMarkerAsync(WebSocket socket, int markerId, CancellationToken ct)
    {
        var events = new List<string>();
        while (true)
        {
            foreach (var frame in await ReadAsync(socket, ct))
            {
                if (frame.GetProperty("type").GetInt32() != 1) continue;
                var target = frame.GetProperty("target").GetString()!;
                var orderId = frame.GetProperty("arguments")[0].GetProperty("orderId").GetInt32();
                if (orderId == markerId && target == nameof(IOrderHubClient.OrderDelivered)) return events.ToArray();
                Assert.Equal(42, orderId);
                events.Add(target);
            }
        }
    }

    private static Task SendAsync(WebSocket socket, string json, CancellationToken ct)
        => socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json + Separator)), WebSocketMessageType.Text, true, ct);

    private static async Task<JsonElement[]> ReadAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var message = new MemoryStream();
        WebSocketReceiveResult received;
        do
        {
            received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
            Assert.Equal(WebSocketMessageType.Text, received.MessageType);
            message.Write(buffer, 0, received.Count);
        } while (!received.EndOfMessage);

        return Encoding.UTF8.GetString(message.ToArray()).Split(Separator, StringSplitOptions.RemoveEmptyEntries)
            .Select(frame => JsonSerializer.Deserialize<JsonElement>(frame)).ToArray();
    }
}
