using Iodine.Headless.Blazor.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace Iodine.Headless.Blazor.Tests.Rendering;

/// <summary>
/// What <c>AddIodineHeadlessBlazor()</c> registers (ADR 05 Amendments 2026-11-18 item 3, chosen by the user 2026-11-18: the
/// toast manager is the library's first registered stateful service, scoped, never a singleton). The count pins the
/// extension's documentation; it read "five" while six were registered (<c>PlatformFlags</c>, added 2026-11-04, was not
/// counted) and nothing checked it.
/// </summary>
public sealed class ServiceRegistrationTests
{
    // M6 track 7 (issue 278; granted by the orchestrator 2026-11-19): the one-time code field's warnings log joins them.
    // 2026-12-01 (the audit's AUT F10 and NUM F3; ADR 01's row of that date): the browser's culture joins them.
    [Fact(DisplayName = "port: AddIodineHeadlessBlazor registers nine scoped services, the toast manager, the one-time code field's log and the browser's culture among them")]
    [Trait("Requirement", "TST-API-03")]
    [Trait("Requirement", "OTP-EDGE-02")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void AddIodineHeadlessBlazor_registers_nine_scoped_services()
    {
        ServiceCollection services = new();

        services.AddIodineHeadlessBlazor();

        Assert.Equal(9, services.Count);
        Assert.All(services, descriptor => Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime));
        Assert.Equal(
            [
                typeof(PartIdGenerator),
                typeof(PlatformFlags),
                typeof(ButtonDevelopmentLog),
                typeof(CollapsibleDevelopmentLog),
                typeof(ToggleDevelopmentLog),
                typeof(DefaultFormScope),
                typeof(ToastManager),
                typeof(OtpFieldDevelopmentLog),
                typeof(BrowserCulture),
            ],
            services.Select(descriptor => descriptor.ServiceType));
    }

    [Fact(DisplayName = "port: AddIodineHeadlessBlazor registers one toast manager per scope")]
    [Trait("Requirement", "TST-API-03")]
    public void AddIodineHeadlessBlazor_registers_one_toast_manager_per_scope()
    {
        ServiceCollection services = new();
        services.AddIodineHeadlessBlazor();
        using ServiceProvider provider = services.BuildServiceProvider();

        using IServiceScope scopeA = provider.CreateScope();
        using IServiceScope scopeB = provider.CreateScope();
        ToastManager a = scopeA.ServiceProvider.GetRequiredService<ToastManager>();

        Assert.Same(a, scopeA.ServiceProvider.GetRequiredService<ToastManager>());
        Assert.NotSame(a, scopeB.ServiceProvider.GetRequiredService<ToastManager>());
    }
}
