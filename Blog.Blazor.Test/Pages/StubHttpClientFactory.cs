using Xunit;

namespace Blog.Blazor.Test.Pages;

// Answers every request through the given delegate, which can return a
// response or throw to simulate that no response arrived. The optional hold
// keeps a request running until its task completes.
public class StubHttpClientFactory(
    Func<HttpRequestMessage, HttpResponseMessage> respond,
    Func<HttpRequestMessage, Task>? hold = null) : IHttpClientFactory
{
    public HttpClient CreateClient(string name)
    {
        // Same rule as the app: only this client has a base address and the session cookie.
        Assert.Equal("AuthorizedClient", name);

        return new HttpClient(new StubHandler(respond, hold)) { BaseAddress = new Uri("http://api.test/") };
    }

    private class StubHandler(
        Func<HttpRequestMessage, HttpResponseMessage> respond,
        Func<HttpRequestMessage, Task>? hold) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // Complete asynchronously, as a real request does.
            await Task.Yield();
            if (hold != null) await hold(request);
            return respond(request);
        }
    }
}
