using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Ticket.Api.Security;

namespace Ticket.Api.Configuration;

public static class AuthorizationExtensions
{
    public static IServiceCollection AddTicketAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            AddPermissionPolicy(options, TicketPermissions.Read);
            AddPermissionPolicy(options, TicketPermissions.Update);
            AddPermissionPolicy(options, TicketPermissions.Comment);
            AddPermissionPolicy(options, TicketPermissions.Attach);
            AddPermissionPolicy(options, TicketPermissions.Tag);
            AddPermissionPolicy(options, TicketPermissions.Pause);
            AddPermissionPolicy(options, TicketPermissions.Resume);
            AddPermissionPolicy(options, TicketPermissions.Close);
            AddPermissionPolicy(options, TicketPermissions.ViewInternalNote);
            AddPermissionPolicy(options, TicketPermissions.WorkflowControl);
            AddPermissionPolicy(options, TicketPermissions.SlaView);
        });

        return services;
    }

    private static void AddPermissionPolicy(AuthorizationOptions options, string permission)
    {
        options.AddPolicy(permission, policy =>
        {
            policy.AuthenticationSchemes.Add("Bearer");
            policy.RequireAuthenticatedUser();
            policy.RequireClaim(TicketClaimTypes.Permission, permission);
        });
    }
}
