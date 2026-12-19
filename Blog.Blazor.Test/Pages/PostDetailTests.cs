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

    private const PostDetail.InteractionType Like = PostDetail.InteractionType.Like;
    private const PostDetail.InteractionType Love = PostDetail.InteractionType.Love;

    private static readonly PostDetail.UserProfile Author = new()
    {
        BasicInfo = new PostDetail.BasicInfo { FirstName = "Ada", LastName = "Lovelace", CurrentCity = "London" }
    };

    private readonly List<PostDetail.PostComment> _savedComments = [];
    private readonly List<PostDetail.InteractionCount> _counts = [];
    private readonly List<PostDetail.OwnInteraction> _ownInteractions = [];
    // Reaction requests the page sent, as "POST <type>" or "DELETE <id>".
    private readonly List<string> _reactionRequests = [];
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

    [Fact]
    public void OnlyOwnReactions_AreHighlighted()
    {
        SaveReaction(Love, own: true);
        SaveReaction(Like, own: false);

        var cut = RenderPostWithReactions();

        AssertReactions(cut, "Like 1", "Wow 0", "Love 1 pressed");
    }

    [Fact]
    public void AddedReactions_AreHighlightedAndCountedInFixedOrder()
    {
        SaveReaction(Like, own: false);
        var cut = RenderPostWithReactions();

        // Love first: the API then lists it before types added later.
        Select(cut, Love);
        AssertReactions(cut, "Like 1", "Wow 0", "Love 1 pressed");
        Select(cut, Like);
        AssertReactions(cut, "Like 2 pressed", "Wow 0", "Love 1 pressed");

        Assert.Equal(["POST Love", "POST Like"], _reactionRequests);
        Assert.Empty(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    [Fact]
    public void SelectingHighlightedReaction_RemovesOnlyThatReaction()
    {
        SaveReaction(Like, own: false);
        var like = SaveReaction(Like, own: true);
        SaveReaction(Love, own: true);
        var cut = RenderPostWithReactions();

        Select(cut, Like);

        AssertReactions(cut, "Like 1", "Wow 0", "Love 1 pressed");
        Assert.Equal([$"DELETE {like}"], _reactionRequests);
        Assert.Empty(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    // No status means that no response arrives. 404 on a remove is what the
    // API answers when the reaction was already removed in another tab.
    [Theory]
    [InlineData(false, HttpStatusCode.BadRequest)]
    [InlineData(false, HttpStatusCode.InternalServerError)]
    [InlineData(false, null)]
    [InlineData(true, HttpStatusCode.NotFound)]
    [InlineData(true, HttpStatusCode.Forbidden)]
    [InlineData(true, HttpStatusCode.InternalServerError)]
    [InlineData(true, null)]
    public void FailedReactionRequest_ShowsErrorAndChangesNothing(bool remove, HttpStatusCode? status)
    {
        SaveReaction(Like, own: true);
        var cut = RenderPostWithReactions(() => status is { } code
            ? new HttpResponseMessage(code)
            : throw new HttpRequestException("API is down"));

        Select(cut, remove ? Like : Love);

        cut.WaitForAssertion(() =>
        {
            var snackbar = Assert.Single(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
            Assert.Equal(Severity.Error, snackbar.Severity);
            Assert.Equal(remove
                ? "Couldn't remove the reaction. Please reload the page and try again."
                : "Couldn't add the reaction. Please try again.", snackbar.Message);
        });
        AssertReactions(cut, "Like 1 pressed", "Wow 0", "Love 0");
        Assert.Single(_reactionRequests);
        Assert.Equal(1, _postLoads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SecondClickWhileRunning_SendsNoSecondRequest(bool duringReload)
    {
        SaveReaction(Like, own: true);
        var release = new TaskCompletionSource();
        var held = new TaskCompletionSource();
        var cut = RenderPost(
            request => request.Method == HttpMethod.Get ? null : ReactionResponse(request),
            request =>
            {
                var isReload = request.Method == HttpMethod.Get && _reactionRequests.Count > 0;
                if (duringReload ? !isReload : request.Method == HttpMethod.Get) return Task.CompletedTask;
                held.TrySetResult();
                return release.Task;
            });
        cut.WaitForElement(ReactionButton(Like));

        Select(cut, Like);
        await held.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.All(cut.FindAll(".reaction"), button => Assert.True(button.HasAttribute("disabled")));
        // bUnit still runs the handler of a disabled button, so this also covers the guard in it.
        Select(cut, Like);
        Select(cut, Love);
        release.SetResult();

        AssertReactions(cut, "Like 0", "Wow 0", "Love 0");
        Assert.Single(_reactionRequests);
        Assert.Empty(Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    }

    // Saves and removes reactions as the API does, unless a failure is given.
    private IRenderedComponent<PostDetail> RenderPostWithReactions(Func<HttpResponseMessage>? fail = null)
    {
        var cut = RenderPost(request =>
            request.Method == HttpMethod.Get ? null : ReactionResponse(request, fail));
        cut.WaitForElement(ReactionButton(Like));
        return cut;
    }

    private HttpResponseMessage ReactionResponse(HttpRequestMessage request, Func<HttpResponseMessage>? fail = null)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.Method == HttpMethod.Post)
        {
            Assert.EndsWith("/Interaction", path);
            var type = request.Content!.ReadFromJsonAsync<PostDetail.CreateInteraction>().GetAwaiter().GetResult()!.Type;
            _reactionRequests.Add($"POST {type}");
            if (fail != null) return fail();
            SaveReaction(type, own: true);
            return new HttpResponseMessage(HttpStatusCode.Created);
        }

        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Contains("/Interaction/", path);
        var id = Guid.Parse(path.Split('/')[^1]);
        _reactionRequests.Add($"DELETE {id}");
        if (fail != null) return fail();
        var own = _ownInteractions.Single(i => i.Id == id);
        _ownInteractions.Remove(own);
        var count = _counts.Single(c => c.Type == own.Type);
        // Like the API, leave out types that have no reactions.
        if (--count.Count == 0) _counts.Remove(count);
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private Guid SaveReaction(PostDetail.InteractionType type, bool own)
    {
        var id = Guid.NewGuid();
        var count = _counts.SingleOrDefault(c => c.Type == type);
        if (count == null) _counts.Add(count = new PostDetail.InteractionCount { Type = type });
        count.Count++;
        if (own) _ownInteractions.Add(new PostDetail.OwnInteraction { Id = id, Type = type });
        return id;
    }

    private static string ReactionButton(PostDetail.InteractionType type) => $"button[aria-label^='{type}:']";

    private static void Select(IRenderedComponent<PostDetail> cut, PostDetail.InteractionType type) =>
        cut.Find(ReactionButton(type)).Click();

    // Each button as "<type> <count>", plus "pressed" when highlighted, in page order, once all are enabled.
    private static void AssertReactions(IRenderedComponent<PostDetail> cut, params string[] expected) =>
        cut.WaitForAssertion(() =>
        {
            var buttons = cut.FindAll(".reaction");
            Assert.All(buttons, button => Assert.False(button.HasAttribute("disabled")));
            Assert.Equal(expected, buttons.Select(button =>
                button.GetAttribute("aria-label")!.Split(':')[0] + " " + button.TextContent.Trim()[^1]
                + (button.GetAttribute("aria-pressed") == "true" ? " pressed" : "")));
        });

    private IRenderedComponent<PostDetail> SubmitComment(Func<HttpResponseMessage> respondToComment)
    {
        var cut = RenderPost(request =>
            request.Method == HttpMethod.Post ? respondToComment() : null);
        cut.WaitForElement(TextField).Change("My comment");
        cut.Find("form").Submit();
        return cut;
    }

    // Answers the post read itself when the delegate returns null.
    private IRenderedComponent<PostDetail> RenderPost(
        Func<HttpRequestMessage, HttpResponseMessage?> respond, Func<HttpRequestMessage, Task>? hold = null)
    {
        var postId = Guid.NewGuid();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        // No NotificationsBaseUrl, so the page skips the live notification connection.
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton<IHttpClientFactory>(new StubHttpClientFactory(request =>
            respond(request) ?? PostResponse(postId), hold));

        return RenderComponent<PostDetail>(parameters => parameters.Add(p => p.Id, postId));
    }

    private HttpResponseMessage PostResponse(Guid postId)
    {
        _postLoads++;
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new PostDetail.GetPostByIdDtoRes
            {
                Id = postId, Text = "A post", UserProfile = Author, Comments = _savedComments,
                InteractionsCount = _counts, OwnInteractions = _ownInteractions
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
