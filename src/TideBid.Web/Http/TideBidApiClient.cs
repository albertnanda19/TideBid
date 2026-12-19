namespace TideBid.Web.Http;

internal sealed class TideBidApiClient(HttpClient httpClient)
{
    public HttpClient HttpClient { get; } = httpClient;
}
