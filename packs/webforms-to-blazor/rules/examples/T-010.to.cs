// Cut from target/src/Eshop.Web/EshopApp.cs (task 12.23): once, for every redirect of the app.
        // A redirect to the app itself is written as its path, as the old app's Response.Redirect wrote it (`delete.good`:
        // `Location: /`); a page's NavigateTo writes the whole address, with the host the request named (T-010).
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() => LocationAsPath(context));
            return next(context);
        });
// ...
    // An address on the request's own scheme, host and port, in the answer's Location, becomes its path and query. The
    // host and the port are compared apart: `Uri.Authority` leaves out a scheme's default port, which a request's `Host`
    // may name (`localhost:80`), and a `Host` without a port is on the scheme's default port.
    internal static Task LocationAsPath(HttpContext context)
    {
        var request = context.Request;
        if (Uri.TryCreate(context.Response.Headers.Location.ToString(), UriKind.Absolute, out var address)
            && string.Equals(address.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(address.Host, request.Host.Host, StringComparison.OrdinalIgnoreCase)
            && address.Port == (request.Host.Port ?? new UriBuilder(request.Scheme, "localhost").Uri.Port))
        {
            context.Response.Headers.Location = address.PathAndQuery + address.Fragment;
        }

        return Task.CompletedTask;
    }
