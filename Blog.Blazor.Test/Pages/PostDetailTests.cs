using System.Net;
using System.Net.Http.Json;
using Bunit;
using Blog.Blazor.Pages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Xunit;

namespace Blog.Blazor.Test.Pages;

public class PostDetailTests : TestContext
{
    private const string TextField = "input:not([type=submit])";

    private static readonly PostDetail.UserProfile Author = new()
    {
        BasicInfo = new PostDetail.BasicInfo { FirstName = "Ada", LastName = "Lovelace", CurrentCity = "London" }
    };

    private readonly List<PostDetail.PostComment> _savedComments = [];
    private int _postLoads;

    [Fact]
    public void CreatedComment_IsShownAndFieldIsEmptied()
    {
        var cut = SubmitComment(() =>
        {
            _savedComments.Add(new PostDetail.PostComment
            {
                Id = Guid.NewGuid(), Text = "My comment", UserProfile = Author
            });
            return new HttpResponseMessage(HttpStatusCode.Created);
        });

        cut.WaitForAssertion(() => Assert.Contains("My comment",
            cut.FindComponent<Blog.Blazor.Components.PostComment>().Markup));
        Assert.True(string.IsNullOrEmpty(cut.Find(TextField).GetAttribute("value")));
        Assert.Empty(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void RejectedComment_ShowsErrorAndKeepsText(HttpStatusCode status)
    {
        var cut = SubmitComment(() => new HttpResponseMessage(status));

        AssertErrorShownAndTextKept(cut);
    }

    [Fact]
    public void NoResponseToComment_ShowsErrorAndKeepsText()
    {
        var cut = SubmitComment(() => throw new HttpRequestException("API is down"));

        AssertErrorShownAndTextKept(cut);
    }

    private IRenderedComponent<PostDetail> SubmitComment(Func<HttpResponseMessage> respondToComment)
    {
        var postId = Guid.NewGuid();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        // No NotificationsBaseUrl, so the page skips the live notification connection.
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton<IHttpClientFactory>(new StubHttpClientFactory(request =>
            request.Method == HttpMethod.Post ? respondToComment() : PostResponse(postId)));

        var cut = RenderComponent<PostDetail>(parameters => parameters.Add(p => p.Id, postId));
        cut.WaitForElement(TextField).Change("My comment");
        cut.Find("form").Submit();
        return cut;
    }

    private HttpResponseMessage PostResponse(Guid postId)
    {
        _postLoads++;
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new PostDetail.GetPostByIdDtoRes
            {
                Id = postId, Text = "A post", UserProfile = Author, Comments = _savedComments, InteractionsCount = []
            })
        };
    }

    private void AssertErrorShownAndTextKept(IRenderedComponent<PostDetail> cut)
    {
        cut.WaitForAssertion(() =>
        {
            var snackbar = Assert.Single(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
            Assert.Equal(Severity.Error, snackbar.Severity);
        });
        Assert.Equal("My comment", cut.Find(TextField).GetAttribute("value"));
        Assert.Equal(1, _postLoads);
    }
}
