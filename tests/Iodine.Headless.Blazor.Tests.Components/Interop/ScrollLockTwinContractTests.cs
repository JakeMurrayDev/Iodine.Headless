using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components.Interop;

/// <summary>
/// Twin contract tests of the <c>scroll-lock</c> module (ADR 06 §1, L2; ADR 04 Amendments 2026-10-27, the scroll-lock
/// bullet): its one option as bUnit's JS interop mock records it, and the behavior the popup families compose, which
/// attaches to the reference element once the lock is enabled and sends <c>Enabled</c> only when it changes. The module
/// reports nothing and asks no decision point.
/// </summary>
public sealed class ScrollLockTwinContractTests
{
    private const string ModulePath = "./_content/Iodine.Headless.Blazor/js/scroll-lock.js";

    [Fact]
    [Trait("Requirement", "UTL-DOM-12")]
    public async Task Attach_imports_the_scroll_lock_module_and_sends_enabled_on_attach_and_update()
    {
        using BunitContext context = new();
        BunitJSModuleInterop module = context.JSInterop.SetupModule(ModulePath);
        BunitJSModuleInterop handle = SetupHandle(module);
        await using ScrollLockTwin twin = new(context.JSInterop.JSRuntime);

        TwinHandle<ScrollLockOptions> attached = await twin.AttachAsync(new ElementReference("popup-1"), new ScrollLockOptions { Enabled = true });
        await attached.UpdateAsync(new ScrollLockOptions { Enabled = false });
        await attached.DisposeAsync();

        JSRuntimeInvocation attach = Assert.Single(module.Invocations["attach"]);
        Assert.Equal("""{"enabled":true}""", attach.Arguments[1]);
        Assert.IsType<DotNetObjectReference<ScrollLockTwin>>(attach.Arguments[2]);
        Assert.Equal("""{"enabled":false}""", Assert.Single(handle.Invocations["update"]).Arguments[0]);
        Assert.Single(handle.Invocations["dispose"]);
        Assert.Equal("run", twin.Decide("any", """{"kind":"Event","type":"base-ui"}"""));
    }

    [Fact]
    [Trait("Requirement", "UTL-DOM-12")]
    public async Task The_scroll_lock_behavior_attaches_once_enabled_sends_Enabled_only_on_change_and_disposes_the_handle()
    {
        using BunitContext context = new();
        BunitJSModuleInterop module = context.JSInterop.SetupModule(ModulePath);
        BunitJSModuleInterop handle = SetupHandle(module);
        await using PopupScrollLockBehavior behavior = new(context.JSInterop.JSRuntime);
        ElementReference popup = new("popup-2");

        await behavior.ApplyAsync(popup, enabled: false);
        Assert.Empty(module.Invocations["attach"]);

        await behavior.ApplyAsync(popup, enabled: true);
        await behavior.ApplyAsync(popup, enabled: true);
        await behavior.ApplyAsync(popup, enabled: false);
        await behavior.ApplyAsync(null, enabled: false);

        JSRuntimeInvocation attach = Assert.Single(module.Invocations["attach"]);
        Assert.Equal(popup, attach.Arguments[0]);
        Assert.Equal("""{"enabled":true}""", attach.Arguments[1]);
        Assert.Equal(["""{"enabled":false}"""], handle.Invocations["update"].Select(invocation => invocation.Arguments[0] as string));

        await behavior.DisposeAsync();
        Assert.Single(handle.Invocations["dispose"]);
    }

    // DLG-DOM-27 (audit 2026-12-01, dialog F5): Base UI releases the lock in the close's commit (useScrollLock.ts:310-317). On
    // Server a close can land while the lock's attach is in flight: the disable it sends then is remembered and sent once the
    // attach answers (issue 213's pattern), rather than dropped, which left the page locked after the close.
    // A test double's methods, which BL0016 reads as JS interop calls to guard.
#pragma warning disable BL0016
    [Fact]
    [Trait("Requirement", "DLG-DOM-27")]
    public async Task Port_a_disable_applied_while_the_attach_is_in_flight_is_sent_once_it_answers()
    {
        using BunitContext context = new();
        BunitJSModuleInterop module = context.JSInterop.SetupModule(ModulePath);
        BunitJSModuleInterop handle = SetupHandle(module);
        HeldAttachRuntime runtime = new(context.JSInterop.JSRuntime, "scroll-lock.js");
        await using PopupScrollLockBehavior behavior = new(runtime);
        ElementReference popup = new("popup-3");

        Task enabling = behavior.ApplyAsync(popup, enabled: true);
        await runtime.WaitForHeldAttachAsync(options => options.Contains("\"enabled\":true", StringComparison.Ordinal));
        await behavior.ApplyAsync(popup, enabled: false);
        runtime.Release();
        await enabling;

        Assert.Single(module.Invocations["attach"]);
        Assert.Equal(["""{"enabled":false}"""], handle.Invocations["update"].Select(invocation => invocation.Arguments[0] as string));
    }
#pragma warning restore BL0016

    private static BunitJSModuleInterop SetupHandle(BunitJSModuleInterop module)
    {
        BunitJSModuleInterop handle = module.SetupModule("attach", _ => true);
        handle.SetupVoid("update", _ => true).SetVoidResult();
        handle.SetupVoid("dispose", _ => true).SetVoidResult();
        return handle;
    }
}
