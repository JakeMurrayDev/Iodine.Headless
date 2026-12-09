using Iodine.Headless.Blazor.Site;
using Iodine.Headless.Blazor.Site.Api;
using Iodine.Headless.Blazor.Site.Components;
using Iodine.Headless.Blazor.Site.Content;
using Iodine.Headless.Blazor.Site.Export;

// `--export <folder>` renders every page to static HTML for GitHub Pages instead of serving (ADR 18 decision 5);
// `--base-path /Iodine.Headless.Blazor/` serves the site under the path GitHub Pages gives it.
var exportFolder = ExportOptions.ValueOf(args, "--export");
var basePath = ExportOptions.ValueOf(args, "--base-path") ?? "/";

var builder = WebApplication.CreateBuilder(args);
if (exportFolder is not null)
{
    builder.WebHost.UseUrls("http://127.0.0.1:0");
}

builder.Services.AddIodineHeadlessBlazor();
builder.Services.AddSingleton<ContentStore>();
builder.Services.AddSingleton<ApiReference>();
builder.Services.AddSingleton(new SiteOptions(
    builder.Configuration["Site:Url"] ?? "https://jakemurraydev.github.io/Iodine.Headless.Blazor/",
    builder.Configuration["Site:HubUrl"] is { Length: > 0 } hub ? hub : null));

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

if (basePath != "/")
{
    app.UsePathBase(basePath.TrimEnd('/'));
}

app.UseRouting();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Iodine.Headless.Blazor.Site.Client.DemoRegistry).Assembly);

if (exportFolder is null)
{
    app.Run();
    return 0;
}

await app.StartAsync();
var exitCode = await new StaticExporter(app, exportFolder, basePath).RunAsync();
await app.StopAsync();
return exitCode;
