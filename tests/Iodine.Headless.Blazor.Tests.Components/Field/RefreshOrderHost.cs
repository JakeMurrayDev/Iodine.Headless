using System.Text.Json;
using Iodine.Headless.Blazor.Interop;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The host of the refresh-order titles (audit finding F11, 2026-12-01): a field behaviour driven at its own surface, as its
/// part drives it, on a <see cref="LastInFirstOutDispatcher"/>, with <see cref="FieldTestContext"/>'s mock of the <c>form</c>
/// module. A title makes requests that wait on the hidden input's next report, answers them with one <c>sync</c> report, as
/// the module does after the last <c>update</c>, and runs the continuations the report queued.
/// </summary>
internal sealed class RefreshOrderHost : IDisposable
{
    private readonly FieldTestContext host = new();
    private readonly List<object?> validated = [];

    /// <summary>Gets the dispatcher the title runs on.</summary>
    public LastInFirstOutDispatcher Dispatcher { get; } = new();

    /// <summary>Gets the runtime the behaviour imports the <c>form</c> module through.</summary>
    public IJSRuntime JSRuntime => host.Context.JSInterop.JSRuntime;

    /// <summary>Gets the values the field's validator received, in order.</summary>
    public IReadOnlyList<object?> Validated => validated;

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    /// <summary>Runs an action on the dispatcher's thread at once, as the renderer's dispatcher runs a part's callback.</summary>
    /// <param name="action">The action.</param>
    /// <returns>A completed task.</returns>
    public static Task Inline(Action action)
    {
        action();
        return Task.CompletedTask;
    }

    /// <summary>Creates a field in a validation mode whose validator records its value and answers <paramref name="verdict"/>.</summary>
    /// <param name="mode">The validation mode.</param>
    /// <param name="verdict">The validator's answer for a value.</param>
    /// <returns>The field.</returns>
    public FieldRootContext Field(ValidationMode mode, Func<object?, FieldValidationResult?> verdict)
    {
        FieldRootContext field = new("base-ui-1", new DefaultFormScope(), TimeProvider.System, Inline, _ => Task.CompletedTask);
        field.SetParameters("field", false, false, null, null, args =>
        {
            validated.Add(args.Value);
            return ValueTask.FromResult(verdict(args.Value));
        }, mode, 0);
        return field;
    }

    /// <summary>Forgets the values validated so far.</summary>
    public void ClearValidated() => validated.Clear();

    /// <summary>
    /// The module's <c>sync</c> report after the newest <c>update</c>, to the twin attached last, which answers every
    /// request made so far; then the continuations it queued run.
    /// </summary>
    public void Sync()
    {
        int revision = 0;
        foreach (string json in host.AttachOptions().Concat(host.UpdateOptions()))
        {
            revision = Math.Max(revision, FieldTestContext.Parse(json).Control?.Revision ?? 0);
        }

        FormTwin twin = ((DotNetObjectReference<FormTwin>)host.FormModule.Invocations["attach"][^1].Arguments[2]!).Value;
        FormControlReport report = new() { Type = "sync", Validity = NativeValidity.Default, Revision = revision };
        twin.OnControlReport(JsonSerializer.Serialize(report, IodineJsonContext.Default.FormControlReport));
        Dispatcher.RunPending();
    }

    /// <summary>The module's <c>blur</c> report of the root, to the twin attached last; then the continuations it queued run.</summary>
    public void Blur()
    {
        FormTwin twin = ((DotNetObjectReference<FormTwin>)host.FormModule.Invocations["attach"][^1].Arguments[2]!).Value;
        FormControlReport report = new()
        {
            Type = "blur",
            Validity = NativeValidity.Default,
            Event = new EventSnapshot { Kind = EventKind.FocusEvent, Type = "blur", Target = new EventTargetInfo { TagName = "BUTTON" } },
        };
        twin.OnControlReport(JsonSerializer.Serialize(report, IodineJsonContext.Default.FormControlReport));
        Dispatcher.RunPending();
    }
}
