namespace Odinson.WebBenchmarks;

// A response that Odinson writes, as in samples/WebApiBodies.
public sealed record Body<T>(T Value) : IResult
    where T : IJson<T>
{
    public async Task ExecuteAsync(HttpContext context)
    {
        context.Response.ContentType = "application/json";
        await Value.WriteJsonAsync(context.Response.BodyWriter, context.RequestAborted);
    }
}
