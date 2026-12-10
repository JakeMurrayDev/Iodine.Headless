using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// A validator component as a consumer's assembly writes one (ADR 19 verification item 1): it receives the host through a
/// cascading parameter of the public interface and registers its validator while it is rendered.
/// </summary>
public sealed class FormValidatorProbe : ComponentBase, IDisposable
{
    private IDisposable? registration;

    /// <summary>Gets or sets the host the enclosing form cascades.</summary>
    [CascadingParameter]
    public IFormValidationHost? Host { get; set; }

    /// <summary>Gets or sets the validator to register.</summary>
    [Parameter]
    public IFormValidator? Validator { get; set; }

    /// <summary>Gets the host the probe received in its first render.</summary>
    public IFormValidationHost? ReceivedHost { get; private set; }

    /// <inheritdoc />
    public void Dispose() => registration?.Dispose();

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        ReceivedHost = Host;
        if (Host is not null && Validator is not null)
        {
            registration = Host.AddValidator(Validator);
        }
    }
}

/// <summary>A validator whose answers the test writes, and whose passes it can hold and release.</summary>
public sealed class ScriptedValidator : IFormValidator
{
    private readonly List<(TaskCompletionSource<FormValidationResult> Source, FormValidationRequest Request)> held = [];

    /// <summary>Gets every request the form sent, in order.</summary>
    public List<FormValidationRequest> Requests { get; } = [];

    /// <summary>Gets the token of every request, in order.</summary>
    public List<CancellationToken> Tokens { get; } = [];

    /// <summary>Gets or sets the answer to a request.</summary>
    public Func<FormValidationRequest, FormValidationResult> Respond { get; set; } = _ => new FormValidationResult();

    /// <summary>Gets or sets a value indicating whether a request waits until the test releases it.</summary>
    public bool Hold { get; set; }

    /// <summary>Gets the number of passes waiting.</summary>
    public int Waiting => held.Count(entry => !entry.Source.Task.IsCompleted);

    /// <inheritdoc />
    public ValueTask<FormValidationResult> ValidateAsync(FormValidationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        Tokens.Add(cancellationToken);
        if (!Hold)
        {
            return new ValueTask<FormValidationResult>(Respond(request));
        }

        TaskCompletionSource<FormValidationResult> source = new();
        cancellationToken.Register(() => source.TrySetCanceled(cancellationToken));
        held.Add((source, request));
        return new ValueTask<FormValidationResult>(source.Task);
    }

    /// <summary>Answers the earliest waiting pass; call it on the renderer's dispatcher.</summary>
    public void Release()
    {
        (TaskCompletionSource<FormValidationResult> source, FormValidationRequest request) = held.First(entry => !entry.Source.Task.IsCompleted);
        source.SetResult(Respond(request));
    }

    /// <summary>Fails the earliest waiting pass; call it on the renderer's dispatcher.</summary>
    public void Fail(Exception exception) => held.First(entry => !entry.Source.Task.IsCompleted).Source.SetException(exception);
}
