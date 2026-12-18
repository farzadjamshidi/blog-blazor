namespace Blog.Blazor.Services;

// Singleton bridge: HTTP handlers run in their own DI scope, so they raise this instead of touching UI services.
public class SessionEvents
{
    public event Action? Unauthorized;
    public void RaiseUnauthorized() => Unauthorized?.Invoke();
}
