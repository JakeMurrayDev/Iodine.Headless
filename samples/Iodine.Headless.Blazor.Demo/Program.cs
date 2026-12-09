using Iodine.Headless.Blazor.Demo.Components;

var builder = WebApplication.CreateBuilder(args);

// The services a consumer's Program.cs registers for the library's parts.
builder.Services.AddIodineHeadlessBlazor();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Iodine.Headless.Blazor.Demo.Client._Imports).Assembly);

app.Run();
