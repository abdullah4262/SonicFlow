using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Features;
using SonicFlow.Web;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 500_000_000);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 500_000_000);

string root = builder.Environment.ContentRootPath;
builder.Services.AddSingleton(new Db(Path.Combine(root, "Data", "sonicflow.db")));
builder.Services.AddSingleton(sp => new SonicEngine(sp.GetRequiredService<Db>(), Path.Combine(root, "Media")));

// Cookie login. API calls get 401/403 instead of a redirect to a login page.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "sonicflow.auth";
    o.Cookie.HttpOnly = true;
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseDefaultFiles();   // serves wwwroot/index.html at "/"
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

static IResult Fail(string message) => Results.BadRequest(new { error = message });
static int Uid(ClaimsPrincipal u) => int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);

static async Task SignIn(HttpContext ctx, int id, string name)
{
    var identity = new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, id.ToString()),
        new Claim(ClaimTypes.Name, name)
    }, CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = true });
}

// ---- accounts (public) ----
var auth = app.MapGroup("/api/auth");

auth.MapPost("/register", async (AuthBody body, SonicEngine e, HttpContext ctx) =>
{
    try
    {
        int id = e.Register(body.Username, body.Password);
        string name = e.UserName(id)!;
        await SignIn(ctx, id, name);
        return Results.Ok(new { id, username = name });
    }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});

auth.MapPost("/login", async (AuthBody body, SonicEngine e, HttpContext ctx) =>
{
    int? id = e.Login(body.Username, body.Password);
    if (id == null) return Fail("Wrong username or password.");
    string name = e.UserName(id.Value)!;
    await SignIn(ctx, id.Value, name);
    return Results.Ok(new { id = id.Value, username = name });
});

auth.MapPost("/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.NoContent();
});

auth.MapGet("/me", (ClaimsPrincipal u, SonicEngine e) =>
{
    if (u.Identity?.IsAuthenticated != true) return Results.Unauthorized();
    int id = Uid(u);
    string? name = e.UserName(id);
    return name == null ? Results.Unauthorized() : Results.Ok(new { id, username = name });
});

// ---- everything below needs a signed-in user ----
var api = app.MapGroup("/api").RequireAuthorization();

// ---- library ----
api.MapGet("/songs", (ClaimsPrincipal u, SonicEngine e, string? q, string? sort) => Results.Ok(e.S(Uid(u)).Songs(q, sort)));

api.MapPost("/songs/import", async (ClaimsPrincipal u, HttpRequest req, SonicEngine e) =>
{
    if (!req.HasFormContentType) return Fail("No file was received.");
    var form = await req.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file == null || file.Length == 0) return Fail("The file is empty.");
    try { return Results.Ok(await e.ImportAsync(Uid(u), file)); }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});

api.MapGet("/songs/{id:int}/stream", (int id, SonicEngine e) =>
{
    string? path = e.PathOf(id);
    if (path == null || !File.Exists(path)) return Results.NotFound(new { error = "The audio file is missing." });
    string type = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".mp3" => "audio/mpeg", ".wav" => "audio/wav", ".ogg" => "audio/ogg",
        ".m4a" => "audio/mp4", ".flac" => "audio/flac", ".aac" => "audio/aac", _ => "application/octet-stream"
    };
    return Results.File(path, type, enableRangeProcessing: true);   // range support = seeking works
});

api.MapGet("/songs/{id:int}/cover", (int id, SonicEngine e, HttpResponse res) =>
{
    string? p = e.CoverPath(id);
    if (p == null) return Results.NotFound();
    res.Headers.CacheControl = "private, max-age=3600";
    string type = Path.GetExtension(p).ToLowerInvariant() switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
    return Results.File(p, type);
});

api.MapPost("/songs/{id:int}/cover", async (int id, ClaimsPrincipal u, HttpRequest req, SonicEngine e) =>
{
    if (!req.HasFormContentType) return Fail("No image was received.");
    var file = (await req.ReadFormAsync()).Files.FirstOrDefault();
    if (file == null || file.Length == 0) return Fail("The image is empty.");
    try { await e.SetCoverAsync(Uid(u), id, file); return Results.NoContent(); }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});

api.MapPost("/songs/{id:int}/favourite", (int id, ClaimsPrincipal u, SonicEngine e) =>
{
    var fav = e.S(Uid(u)).ToggleFavourite(id);
    return fav == null ? Results.NotFound() : Results.Ok(new { isFavourite = fav.Value });
});

api.MapDelete("/songs/{id:int}", (int id, ClaimsPrincipal u, SonicEngine e) =>
{
    try { return e.Delete(Uid(u), id) ? Results.NoContent() : Results.NotFound(); }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});

// ---- playlists (private to the signed-in user) ----
api.MapGet("/playlists", (ClaimsPrincipal u, SonicEngine e) => Results.Ok(e.S(Uid(u)).Playlists()));
api.MapPost("/playlists", (ClaimsPrincipal u, NameBody body, SonicEngine e) =>
{
    try { return Results.Ok(e.S(Uid(u)).CreatePlaylist(body.Name)); }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});
api.MapDelete("/playlists/{id:int}", (int id, ClaimsPrincipal u, SonicEngine e) => { e.S(Uid(u)).DeletePlaylist(id); return Results.NoContent(); });
api.MapGet("/playlists/{id:int}", (int id, ClaimsPrincipal u, SonicEngine e) => e.S(Uid(u)).Playlist(id) is { } p ? Results.Ok(p) : Results.NotFound());
api.MapPost("/playlists/{id:int}/songs/{songId:int}", (int id, int songId, ClaimsPrincipal u, SonicEngine e) =>
{
    try { e.S(Uid(u)).AddToPlaylist(id, songId); return Results.NoContent(); }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});
api.MapDelete("/playlists/{id:int}/songs/{songId:int}", (int id, int songId, ClaimsPrincipal u, SonicEngine e) =>
{
    try { e.S(Uid(u)).RemoveFromPlaylist(id, songId); return Results.NoContent(); }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});

// ---- player ----
api.MapPost("/player/start", (StartBody body, ClaimsPrincipal u, SonicEngine e) =>
{
    try
    {
        var s = e.S(Uid(u));
        return Results.Ok(new { song = s.Dto(s.Start(body.SongId, body.PlaylistId)) });
    }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});
api.MapPost("/player/next", (ClaimsPrincipal u, SonicEngine e) => { var s = e.S(Uid(u)); return Results.Ok(new { song = s.Next() is { } x ? s.Dto(x) : null }); });
api.MapPost("/player/previous", (ClaimsPrincipal u, SonicEngine e) => { var s = e.S(Uid(u)); return Results.Ok(new { song = s.Previous() is { } x ? s.Dto(x) : null }); });
api.MapPost("/player/repeat", (RepeatBody body, ClaimsPrincipal u, SonicEngine e) => Results.Ok(new { repeat = e.S(Uid(u)).SetRepeat(body.On) }));

api.MapGet("/queue", (ClaimsPrincipal u, SonicEngine e) => Results.Ok(e.S(Uid(u)).QueueItems()));
api.MapPost("/queue/{songId:int}", (int songId, ClaimsPrincipal u, SonicEngine e) =>
{
    try { e.S(Uid(u)).Enqueue(songId); return Results.NoContent(); }
    catch (InvalidOperationException ex) { return Fail(ex.Message); }
});
api.MapDelete("/queue", (ClaimsPrincipal u, SonicEngine e) => { e.S(Uid(u)).ClearQueue(); return Results.NoContent(); });

api.MapGet("/history", (ClaimsPrincipal u, SonicEngine e) => Results.Ok(e.S(Uid(u)).HistoryItems()));
api.MapGet("/charts", (ClaimsPrincipal u, SonicEngine e) => Results.Ok(e.S(Uid(u)).Top10()));

// ---- DSA visualizer (shows the signed-in user's own structures) ----
api.MapGet("/dsa/sort", (ClaimsPrincipal u, SonicEngine e, string? algo, string? field) => Results.Ok(e.S(Uid(u)).DsaSort(algo ?? "merge", field ?? "title")));
api.MapGet("/dsa/{name}", (string name, ClaimsPrincipal u, SonicEngine e) => e.S(Uid(u)).Dsa(name) is { } d ? Results.Ok(d) : Results.NotFound());

app.Run();

record AuthBody(string Username, string Password);
record NameBody(string Name);
record StartBody(int SongId, int? PlaylistId);
record RepeatBody(bool On);
