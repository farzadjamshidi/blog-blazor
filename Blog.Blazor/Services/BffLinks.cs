using Microsoft.AspNetCore.Components;

namespace Blog.Blazor.Services;

// Gateway URLs for login/register/logout: full-page navigations to Keycloak, not fetch calls (learning-notes 53, K6).
public class BffLinks(IConfiguration configuration, NavigationManager navigation)
{
    private string Gateway => configuration["ApiBaseUrl"]!;

    // Back to the current page after login/register.
    public string Login(string? returnUrl = null) => $"{Gateway}bff/login?returnUrl={Escape(returnUrl ?? navigation.Uri)}";
    public string Register(string? returnUrl = null) => $"{Gateway}bff/register?returnUrl={Escape(returnUrl ?? navigation.Uri)}";
    public string Logout => $"{Gateway}bff/logout?returnUrl={Escape(navigation.BaseUri)}";

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
