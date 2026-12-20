using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using TideBid.Api.Realtime;

namespace TideBid.IntegrationTests.Api;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Api")]
public sealed class HubSubjectAuthorizationTests
{
    [Fact]
    public void TryGetSubject_WhenSubjectExists_ReturnsSubject()
    {
        var principal = CreatePrincipal(new Claim(HubUserIdentity.SubjectClaimType, "user-1"));

        bool result = HubUserIdentity.TryGetSubject(principal, out string subject);

        result.ShouldBeTrue();
        subject.ShouldBe("user-1");
    }

    [Fact]
    public void TryGetSubject_WhenSubjectMissing_ReturnsFalse()
    {
        var principal = CreatePrincipal(new Claim("test-name", "user-1"));

        bool result = HubUserIdentity.TryGetSubject(principal, out string subject);

        result.ShouldBeFalse();
        subject.ShouldBeEmpty();
    }

    [Fact]
    public void TryGetSubject_WhenSubjectWhitespace_ReturnsFalse()
    {
        var principal = CreatePrincipal(new Claim(HubUserIdentity.SubjectClaimType, "   "));

        bool result = HubUserIdentity.TryGetSubject(principal, out string subject);

        result.ShouldBeFalse();
        subject.ShouldBeEmpty();
    }

    [Fact]
    public void TryGetSubject_WhenPrincipalIsNull_ReturnsFalse()
    {
        bool result = HubUserIdentity.TryGetSubject(null, out string subject);

        result.ShouldBeFalse();
        subject.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenSubjectExists_Succeeds()
    {
        var principal = CreatePrincipal(new Claim(HubUserIdentity.SubjectClaimType, "user-1"));
        var requirement = new HubSubjectRequirement();
        var context = new AuthorizationHandlerContext([requirement], principal, null);
        var handler = new HubSubjectAuthorizationHandler(NullLogger<HubSubjectAuthorizationHandler>.Instance);

        await handler.HandleAsync(context);

        context.HasSucceeded.ShouldBeTrue();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenSubjectMissing_DoesNotSucceed()
    {
        var principal = CreatePrincipal(new Claim("test-name", "user-1"));
        var requirement = new HubSubjectRequirement();
        var context = new AuthorizationHandlerContext([requirement], principal, null);
        var handler = new HubSubjectAuthorizationHandler(NullLogger<HubSubjectAuthorizationHandler>.Instance);

        await handler.HandleAsync(context);

        context.HasSucceeded.ShouldBeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenSubjectWhitespace_DoesNotSucceed()
    {
        var principal = CreatePrincipal(new Claim(HubUserIdentity.SubjectClaimType, "   "));
        var requirement = new HubSubjectRequirement();
        var context = new AuthorizationHandlerContext([requirement], principal, null);
        var handler = new HubSubjectAuthorizationHandler(NullLogger<HubSubjectAuthorizationHandler>.Instance);

        await handler.HandleAsync(context);

        context.HasSucceeded.ShouldBeFalse();
    }

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "HubTest"));
}
