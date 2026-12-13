using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SophieHR.Api.Hubs
{
    [Authorize]
    public sealed class LeaveRequestsHub : Hub
    {
    }
}
