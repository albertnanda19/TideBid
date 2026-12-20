using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;
using Shouldly;
using TideBid.Api.Idempotency;

namespace TideBid.IntegrationTests.Idempotency;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Idempotency")]
[Trait("Requirement", "NFR-06")]
public sealed class IdempotencyPipelineTests
{
    private const string DefaultBody = "{\"quantityKg\":10}";

    private const string DefaultKey = "request-key-1";

    [Fact]
    public async Task Post_WithoutKey_Returns400KeyMissing()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, key: null).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemCode(await ReadProblemAsync(response).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyMissingCode);
        host.State.ExecutionCount.ShouldBe(0);
        host.Store.RecordCount.ShouldBe(0);
    }

    [Fact]
    public async Task Post_WithEmptyKey_Returns400KeyMissing()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, key: string.Empty).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemCode(await ReadProblemAsync(response).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyMissingCode);
        host.Store.RecordCount.ShouldBe(0);
    }

    [Fact]
    public async Task Post_WithTooLongKey_Returns400KeyInvalid()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, key: new string('a', 129)).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemCode(await ReadProblemAsync(response).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyInvalidCode);
        host.Store.RecordCount.ShouldBe(0);
    }

    [Fact]
    public async Task Post_WithSpaceInKey_Returns400KeyInvalid()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, key: "bad key").ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemCode(await ReadProblemAsync(response).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyInvalidCode);
        host.Store.RecordCount.ShouldBe(0);
    }

    [Fact]
    public async Task Post_FirstRequest_ExecutesOnceAndReturns201WithLocationAndETag()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location!.ToString().ShouldBe("/test/items/item-1");
        response.Headers.ETag!.ToString().ShouldBe("\"item-1\"");
        response.Headers.Contains(IdempotencyConstants.ReplayedHeaderName).ShouldBeFalse();
        host.State.ExecutionCount.ShouldBe(1);
        host.Store.RecordCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_IdenticalRetry_ReplaysStoredResponseWithoutExecutingHandler()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);
        string firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        second.StatusCode.ShouldBe(first.StatusCode);
        (await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).ShouldBe(firstBody);
        second.Headers.Location.ShouldBe(first.Headers.Location);
        second.Headers.ETag.ShouldBe(first.Headers.ETag);
        second.Headers.GetValues(IdempotencyConstants.ReplayedHeaderName).Single().ShouldBe(IdempotencyConstants.ReplayedHeaderValue);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_SameKeyDifferentBody_Returns422KeyReuseMismatch()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey, "{\"quantityKg\":11}").ConfigureAwait(true);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        ProblemCode(await ReadProblemAsync(second).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyReuseMismatchCode);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_SameKeyDifferentPath_Returns422KeyReuseMismatch()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        using var first = await SendAsync(host.Client, "/test/items/alpha", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        using var second = await SendAsync(host.Client, "/test/items/beta", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        ProblemCode(await ReadProblemAsync(second).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyReuseMismatchCode);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_SameKeyDifferentQuery_Returns422KeyReuseMismatch()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        using var first = await SendAsync(host.Client, "/test/items?filter=a", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        using var second = await SendAsync(host.Client, "/test/items?filter=b", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        ProblemCode(await ReadProblemAsync(second).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyReuseMismatchCode);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_SameKeyDifferentContentType_Returns422KeyReuseMismatch()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey, DefaultBody, "text/plain").ConfigureAwait(true);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        ProblemCode(await ReadProblemAsync(second).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.KeyReuseMismatchCode);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_WhileFirstRequestInProgress_Returns409WithRetryAfter()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        host.State.Mode = IdempotencyTestMode.Gated;
        var firstTask = SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey);
        await host.State.Started.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ProblemCode(await ReadProblemAsync(second).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.RequestInProgressCode);
        second.Headers.RetryAfter.ShouldNotBeNull();
        host.State.OpenReleaseGate();
        using var first = await firstTask.ConfigureAwait(true);
        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_ParallelIdenticalRequests_ExecuteHandlerOnce()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        var sends = new Task<HttpResponseMessage>[10];
        for (int i = 0; i < sends.Length; i++)
        {
            sends[i] = SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey);
        }

        var responses = await Task.WhenAll(sends).ConfigureAwait(true);

        try
        {
            host.State.ExecutionCount.ShouldBe(1);
            responses.All(response => response.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict).ShouldBeTrue();
            responses.Count(response => response.StatusCode == HttpStatusCode.Created).ShouldBeGreaterThanOrEqualTo(1);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        using var retry = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);
        retry.StatusCode.ShouldBe(HttpStatusCode.Created);
        retry.Headers.GetValues(IdempotencyConstants.ReplayedHeaderName).Single().ShouldBe(IdempotencyConstants.ReplayedHeaderValue);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_ServerErrorResponse_IsNotStoredAndRetryExecutes()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        host.State.Mode = IdempotencyTestMode.ServerError;
        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);
        host.State.Mode = IdempotencyTestMode.Normal;

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        first.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.Headers.Contains(IdempotencyConstants.ReplayedHeaderName).ShouldBeFalse();
        host.State.ExecutionCount.ShouldBe(2);
    }

    [Fact]
    public async Task Post_HandlerException_IsNotStoredAndRetryExecutes()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        host.State.Mode = IdempotencyTestMode.Throwing;
        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);
        host.State.Mode = IdempotencyTestMode.Normal;

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        first.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        ProblemCode(await ReadProblemAsync(first).ConfigureAwait(true)).ShouldBe("Server.UnhandledException");
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        host.State.ExecutionCount.ShouldBe(2);
    }

    [Fact]
    public async Task Post_ValidationProblemResponse_IsStoredAndReplayed()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        host.State.Mode = IdempotencyTestMode.ValidationProblem;
        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);
        string firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        first.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ProblemCode(JsonDocument.Parse(firstBody).RootElement).ShouldBe("Test.Validation");
        (await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).ShouldBe(firstBody);
        second.Headers.GetValues(IdempotencyConstants.ReplayedHeaderName).Single().ShouldBe(IdempotencyConstants.ReplayedHeaderValue);
        host.State.ExecutionCount.ShouldBe(1);
    }

    [Fact]
    public async Task Post_DifferentUsersWithSameKey_DoNotShareStoredResponse()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        using var firstA = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);
        string firstABody = await firstA.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        using var firstB = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerB, DefaultKey).ConfigureAwait(true);
        string firstBBody = await firstB.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        firstBBody.ShouldNotBe(firstABody);
        firstB.Headers.Contains(IdempotencyConstants.ReplayedHeaderName).ShouldBeFalse();
        host.State.ExecutionCount.ShouldBe(2);

        using var retryB = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerB, DefaultKey).ConfigureAwait(true);
        using var retryA = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        (await retryB.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).ShouldBe(firstBBody);
        (await retryA.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).ShouldBe(firstABody);
        host.State.ExecutionCount.ShouldBe(2);
    }

    [Fact]
    public async Task Post_WithoutAuthentication_Returns401AndDoesNotTouchStore()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", userMode: null, DefaultKey).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        host.State.ExecutionCount.ShouldBe(0);
        host.Store.RecordCount.ShouldBe(0);
    }

    [Fact]
    public async Task Post_WithWrongRole_Returns403AndDoesNotTouchStore()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.FisherA, DefaultKey).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        host.State.ExecutionCount.ShouldBe(0);
        host.Store.RecordCount.ShouldBe(0);
    }

    [Fact]
    public async Task Post_WithoutSubjectClaim_Returns403SubjectRequiredAndDoesNotTouchStore()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerWithoutSubject, DefaultKey).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ProblemCode(await ReadProblemAsync(response).ConfigureAwait(true)).ShouldBe(IdempotencyConstants.SubjectRequiredCode);
        host.State.ExecutionCount.ShouldBe(0);
        host.Store.RecordCount.ShouldBe(0);
    }

    [Fact]
    public async Task Post_AfterRetentionExpiry_ExecutesAgain()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);
        host.TimeProvider.Advance(TimeSpan.FromHours(25));

        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, DefaultKey).ConfigureAwait(true);

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.Headers.Contains(IdempotencyConstants.ReplayedHeaderName).ShouldBeFalse();
        host.State.ExecutionCount.ShouldBe(2);
    }

    [Fact]
    public async Task Start_WithInvalidRetention_FailsStartup()
    {
        var overrides = new Dictionary<string, string?> { ["Idempotency:Retention"] = "00:00:00" };

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var host = new IdempotencyTestHost(overrides);
            await host.StartAsync().ConfigureAwait(true);
        }).ConfigureAwait(true);

        exception.ToString().ShouldContain("Idempotency:Retention");
    }

    [Fact]
    public async Task Start_WithNonPostEndpoint_FailsStartup()
    {
        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var host = new IdempotencyTestHost(mapGetWithIdempotency: true);
            await host.StartAsync().ConfigureAwait(true);
        }).ConfigureAwait(true);

        exception.ToString().ShouldContain("not a POST");
    }

    [Fact]
    public async Task GetOpenApi_PostEndpoint_ContainsRequiredIdempotencyKeyHeaderParameter()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);

        using var response = await host.Client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken).ConfigureAwait(true);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        using var document = JsonDocument.Parse(body);
        var parameters = document.RootElement.GetProperty("paths").GetProperty("/test/items").GetProperty("post").GetProperty("parameters");

        var parameter = parameters.EnumerateArray().Single(element => element.GetProperty("name").GetString() == IdempotencyConstants.HeaderName);
        parameter.GetProperty("in").GetString().ShouldBe("header");
        parameter.GetProperty("required").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Post_DoesNotLogRequestBodyOrKey()
    {
        using var host = await StartHostAsync().ConfigureAwait(true);
        const string secretBody = "{\"quantityKg\":10,\"note\":\"secret-body-marker\"}";
        const string secretKey = "secret-key-marker";

        using var first = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, secretKey, secretBody).ConfigureAwait(true);
        using var second = await SendAsync(host.Client, "/test/items", IdempotencyTestAuthenticationHandler.BuyerA, secretKey, secretBody).ConfigureAwait(true);

        string logs = string.Join("\n", host.LogProvider.Snapshot);
        logs.ShouldNotContain("secret-body-marker");
        logs.ShouldNotContain(secretKey);
        logs.ShouldNotContain(secretBody);
    }

    private static async Task<IdempotencyTestHost> StartHostAsync()
    {
        var host = new IdempotencyTestHost();
        await host.StartAsync().ConfigureAwait(false);
        return host;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string? userMode, string? key, string body = DefaultBody, string contentType = "application/json")
    {
        using var content = new StringContent(body, Encoding.UTF8, contentType);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = content };
        if (userMode is not null)
        {
            request.Headers.TryAddWithoutValidation(IdempotencyTestAuthenticationHandler.HeaderName, userMode);
        }

        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation(IdempotencyConstants.HeaderName, key);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private static string? ProblemCode(JsonElement root) => root.TryGetProperty("code", out var code) ? code.GetString() : null;
}
