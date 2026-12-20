using Microsoft.AspNetCore.Authorization;

namespace TideBid.Api.Realtime;

internal sealed class HubSubjectRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "HubSubject";
}
