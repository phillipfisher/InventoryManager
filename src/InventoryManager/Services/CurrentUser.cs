using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace InventoryManager.Services;

/// <summary>
/// Who is signed in, for the current request or Blazor circuit. Used to stamp
/// CreatedBy / UpdatedBy / DeletedBy on every save.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor http, IServiceProvider services)
{
    private int? overrideId;

    /// <summary>Used right after sign-in/setup, before the auth cookie exists.</summary>
    public void Set(int userId) => overrideId = userId;

    public async Task<int?> GetIdAsync()
    {
        if (overrideId is not null) return overrideId;

        var principal = http.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            // Inside an interactive Blazor circuit there is no live HttpContext.
            var provider = services.GetService<AuthenticationStateProvider>();
            if (provider is not null)
            {
                try { principal = (await provider.GetAuthenticationStateAsync()).User; }
                catch (InvalidOperationException) { /* not in a component scope */ }
            }
        }
        return int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }
}
