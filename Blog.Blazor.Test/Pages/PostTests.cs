using System.Net;
using System.Net.Http.Json;
using Bunit;
using Bunit.TestDoubles;
using Blog.Blazor.Pages;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Xunit;

namespace Blog.Blazor.Test.Pages;

public class PostTests : TestContext
{
    private const string TextField = "input:not([type=submit])";

    [Fact]
    public void CreatedPost_OpensItsDetailsPage()
    {
        var id = Guid.NewGuid();
        var cut = SubmitPost(_ => new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = JsonContent.Create(new { id, text = "My post" })
        });

        var navigation = Services.GetRequiredService<FakeNavigationManager>();
        cut.WaitForAssertion(() => Assert.Equal($"{navigation.BaseUri}post/{id}", navigation.Uri));
        Assert.Empty(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void RejectedPost_ShowsErrorAndKeepsText(HttpStatusCode status)
    {
        var cut = SubmitPost(_ => new HttpResponseMessage(status));

        AssertErrorShownAndTextKept(cut);
    }

    [Fact]
    public void NoResponseToPost_ShowsErrorAndKeepsText()
    {
        var cut = SubmitPost(_ => throw new HttpRequestException("API is down"));

        AssertErrorShownAndTextKept(cut);
    }

    private IRenderedComponent<Post> SubmitPost(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton<IHttpClientFactory>(new StubHttpClientFactory(respond));

        var cut = RenderComponent<Post>();
        cut.Find(TextField).Change("My post");
        cut.Find("form").Submit();
        return cut;
    }

    private void AssertErrorShownAndTextKept(IRenderedComponent<Post> cut)
    {
        cut.WaitForAssertion(() =>
        {
            var snackbar = Assert.Single(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
            Assert.Equal(Severity.Error, snackbar.Severity);
        });
        Assert.Empty(Services.GetRequiredService<FakeNavigationManager>().History);
        Assert.Equal("My post", cut.Find(TextField).GetAttribute("value"));
    }
}
