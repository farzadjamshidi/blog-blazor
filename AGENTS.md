<!-- bmad:context -->
<!-- Verified 2026-12-18 against f5120e2. Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## blog-blazor

Blazor WebAssembly (.NET 8) frontend for the blog, using MudBlazor. It talks only to `blog-gateway`, for the API, login and live notifications. Part of the `blog-bmad` workspace, whose `AGENTS.md` holds the rules shared with the other repos.

## Policy

- Never push to `master`; use a branch and a PR with code review.
- Never store or handle tokens here, including in local storage. The gateway's HttpOnly cookie is the only credential.
- Show or hide actions using server flags such as `CanDelete`; do not rebuild permission rules here. The API enforces them.

## Where things are

- Login, register and logout URLs: `Blog.Blazor/Services/BffLinks.cs`
- HTTP client and expired-session handling: `Blog.Blazor/Extensions/HttpClientExtensions.cs` and `Blog.Blazor/Layout/MainLayout.razor`
- Live notifications: `ConnectNotificationHubAsync` in `Blog.Blazor/Pages/PostDetail.razor`

## Running and verifying

- Start the backend from the `blog` repo first. Then use `dotnet run` in `Blog.Blazor/` and open `http://localhost:5030`. Do not use the `https` address on port 7279; the gateway refuses logins from it.
- `dotnet test Blog.Blazor.Test` covers only one component. Check UI changes in the browser, logged in and logged out.

## Conventions that differ from defaults

- Call the API only through `HttpClientFactory.CreateClient("AuthorizedClient")`. An injected `HttpClient` has no base address and does not send the session cookie.
- Check `response.IsSuccessStatusCode` after POST, PATCH and DELETE, and show failures with `Snackbar`. These calls do not throw on 4xx or 5xx.
- API response types are copied by hand as classes nested in the pages, and components and tests use `PostDetail`'s. Keep the order of `InteractionType` the same as in the `blog` repo, because the API sends it as a number.
- `PostComment` is both a component and a class in `PostDetail`. Outside that page, write `PostDetail.PostComment` for the class.

## Known pitfalls

- `AuthorizedClient` retries failed requests, including POSTs, so a comment or post can be created twice if a response is lost.

<!-- /bmad:context -->
