using System.Text.Json;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Odinson.WebBenchmarks;

// The JSON test of HTTP Arena (https://github.com/http-arena/HttpArena): each request takes the first items of a list,
// multiplies a price and gets the result as JSON. /stj writes it as HTTP Arena's ASP.NET Core server does, /odinson with
// Odinson, and /text answers without any JSON.
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ArenaContext.Default));
builder.WebHost.ConfigureKestrel(options => options.ListenLocalhost(5080, listen => listen.Protocols = HttpProtocols.Http1));
WebApplication app = builder.Build();
List<Item> items = JsonSerializer.Deserialize(File.ReadAllText(args[0]), ArenaContext.Default.ListItem)!;

app.MapGet("/stj/{count:int}", IResult (int count, int m) => TypedResults.Ok(Answer.Create(items, count, m)));
app.MapGet("/odinson/{count:int}", IResult (int count, int m) => new Body<Answer>(Answer.Create(items, count, m)));
app.MapGet("/text", () => "ok");
app.Run();
