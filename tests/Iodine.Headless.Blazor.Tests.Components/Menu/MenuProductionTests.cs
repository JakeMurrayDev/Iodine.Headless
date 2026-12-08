using System.Text.Json;
using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Family tests use the project's root namespace (tests/Iodine.Headless.Blazor.Tests.Components/CONTEXT.md).
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2: the production titles of <c>MenuRoot.test.tsx</c> and <c>MenuSubmenuTrigger.test.tsx</c> (MNU-EDGE-02, MNU-EDGE-06,
/// UBT-EDGE-03; 2026-12-02, untested citations): Base UI sets <c>NODE_ENV</c> to production; the port's counterpart is the
/// development warnings switch off, as a production app has it (Button/DevelopmentWarningsSwitch), set around the render.
/// </summary>
[Collection(DevelopmentWarningsOffCollection.Name)]
public sealed class MenuProductionTests : BunitContext
{
    private const string Switch = "Iodine.Headless.Blazor.DevelopmentWarnings";

    private readonly CapturingLogger<MenuRoot<NoPayload>> rootLogger = new();

    private readonly CapturingLogger<MenuSubmenuTrigger> triggerLogger = new();

    public MenuProductionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddIodineHeadlessBlazor();
        Services.AddSingleton<ILogger<MenuRoot<NoPayload>>>(rootLogger);
        Services.AddSingleton<ILogger<MenuSubmenuTrigger>>(triggerLogger);
    }

    [Fact(DisplayName = "does not emit the nested modal warning in production")]
    [Trait("Requirement", "MNU-EDGE-02")]
    [Trait("Coverage", "citations-2026-12-02")]
    public void Does_not_emit_the_nested_modal_warning_in_production()
    {
        AppContext.SetSwitch(Switch, false);
        try
        {
            Render<MenuParentedHost>(p => p.Add(x => x.Modal, false));
        }
        finally
        {
            AppContext.SetSwitch(Switch, true);
        }

        Assert.Empty(rootLogger.Entries);
    }

    // The button module inspects the rendered element only when C# asks it to (MNU-EDGE-06's dated note): in production
    // no attach asks for the disabled-element check or the native-mode check (UBT-EDGE-03), and nothing is logged.
    [Fact(DisplayName = "does not inspect rendered disabled elements in production")]
    [Trait("Requirement", "MNU-EDGE-06")]
    [Trait("Requirement", "UBT-EDGE-03")]
    public void Does_not_inspect_rendered_disabled_elements_in_production()
    {
        BunitJSModuleInterop button = JSInterop.SetupModule("./_content/Iodine.Headless.Blazor/js/button.js");
        button.SetupModule("attach", _ => true);
        AppContext.SetSwitch(Switch, false);
        try
        {
            Render<MenuPartsHost>(p => p.Add(x => x.Case, "submenu-disabled-element"));
        }
        finally
        {
            AppContext.SetSwitch(Switch, true);
        }

        Assert.NotEmpty(button.Invocations["attach"]);
        foreach (JSRuntimeInvocation attach in button.Invocations["attach"])
        {
            ButtonOptions options = JsonSerializer.Deserialize((string)attach.Arguments[1]!, IodineJsonContext.Default.ButtonOptions)!;
            Assert.False(options.DisabledElementCheck);
            Assert.False(options.DevelopmentChecks);
        }

        Assert.Empty(triggerLogger.Entries);
    }
}
