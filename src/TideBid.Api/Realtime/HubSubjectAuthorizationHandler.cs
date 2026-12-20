using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;

namespace TideBid.Api.Realtime;

internal sealed class HubSubjectAuthorizationHandler(ILogger<HubSubjectAuthorizationHandler> logger) : AuthorizationHandler<HubSubjectRequirement>
{
    private static readonly Action<ILogger, Exception?> _logRejected =
        LoggerMessage.Define(LogLevel.Warning, new EventId(1001, "HubSubjectMissing"), "Rejected hub authorization because the authenticated principal has no usable subject claim.");

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, HubSubjectRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        if (HubUserIdentity.TryGetSubject(context.User, out _))
        {
            context.Succeed(requirement);
        } else
        {
            _logRejected(logger, null);
        }

        return Task.CompletedTask;
    }
}
