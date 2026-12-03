using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Hubs;

[Authorize(Roles = nameof(UserRole.Admin) + "," + nameof(UserRole.Customer) + "," + nameof(UserRole.Shipper))]
public sealed class OrderHub : Hub<IOrderHubClient>
{
    public const string Route = "/orderHub";
    public const string AdminGroup = "Admins";

    public override async Task OnConnectedAsync()
    {
        if (!int.TryParse(Context.UserIdentifier, out var userId) || userId <= 0)
        {
            Context.Abort();
            return;
        }

        if (Context.User?.IsInRole(nameof(UserRole.Admin)) == true)
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup, Context.ConnectionAborted);

        await base.OnConnectedAsync();
    }
}
