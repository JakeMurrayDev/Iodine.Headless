using Microsoft.AspNetCore.Components.Forms;

namespace Iodine.Headless.Blazor;

// ADR 19 decisions 1-5 and 8: a Form's external validators. The form pulls each validator's verdict at the points a field
// runs its own validator (decision 3), so it can await, cancel and tell what is pending.
//
// - A pass has a scope: one field (Change, Blur, a field's Validate) or the whole form (Submit, the form's Validate). A newer
//   pass for a field cancels the older pass for the same field; a whole-form pass cancels every pending pass.
// - The scope rule (decision 4): a pass raises messages only inside its scope; a complete result retires the validator's
//   messages anywhere they are no longer reported; an incomplete one replaces messages only inside its scope. Form-level
//   messages are raised only by whole-form passes.
// - Each registration is its own source in a field's external-error slot (FieldRootContext.SetValidatorMessages), so one
//   validator's result never touches another's messages or a cascaded EditContext's. Messages find fields by
//   FieldIdentifier or by name (decision 2), and a key that matches several registry entries applies to each.
// - Messages no entry shows (form-level, or a key that matches no entry) are the summary's (decision 6), and as errors they
//   block a submission.
// - A validator's exception, other than the cancellation the form asked for, goes to the form's error boundary (ADR 16
//   rule 8), and the pass reports that it faulted, which blocks a submission (decision 5).
// Applying messages changes neither FieldRegistry.Version nor FormScope.ErrorsVersion (decision 5, Server's two phases).
/// <summary>The external validators of one form: their registrations, their passes and the messages they reported.</summary>
internal sealed class FormValidators
{
    private static readonly string[] s_none = [];
    private static readonly Task<FormPassOutcome> s_applied = Task.FromResult(FormPassOutcome.Applied);
    private static readonly Task<FormPassOutcome> s_faulted = Task.FromResult(FormPassOutcome.Faulted);

    private readonly FieldRegistry registry;
    private readonly ChangeListeners listeners = new();
    private readonly List<Registration> registrations = [];
    private readonly Dictionary<FieldRootContext, Pass> fieldPasses = [];
    private HashSet<FieldRootContext> showing = [];
    private Pass? formPass;
    private IReadOnlyList<string> summaryErrors = s_none;
    private IReadOnlyList<string> summaryWarnings = s_none;
    private bool distributing;

    /// <summary>Initializes a new instance of the <see cref="FormValidators"/> class.</summary>
    /// <param name="registry">The form's registry, whose entries the messages find.</param>
    public FormValidators(FieldRegistry registry)
    {
        this.registry = registry;
        registry.KeysChanged = OnKeysChanged;
    }

    /// <summary>Gets or sets the route of a validator's exception to the form's error boundary.</summary>
    /// <value>The form's exception dispatch, or <see langword="null"/> before the form set it.</value>
    public Func<Exception, Task>? DispatchException { get; set; }

    /// <summary>Gets a value indicating whether a validator is registered.</summary>
    /// <value><see langword="true"/> while at least one registration is live.</value>
    public bool HasValidators => registrations.Count > 0;

    // ADR 19 decision 8: data-validating on the form element.
    /// <summary>Gets a value indicating whether a whole-form pass is pending.</summary>
    /// <value><see langword="true"/> while a Submit or a form's Validate pass waits for a validator.</value>
    public bool FormValidating => formPass is not null;

    /// <summary>Gets the error messages no registered field shows.</summary>
    /// <value>The form-level errors and the errors whose key matches no entry, in registration order.</value>
    public IReadOnlyList<string> SummaryErrors => summaryErrors;

    /// <summary>Gets the warnings no registered field shows.</summary>
    /// <value>The form-level warnings and the warnings whose key matches no entry, in registration order.</value>
    public IReadOnlyList<string> SummaryWarnings => summaryWarnings;

    // ADR 19 decision 6: a blocked submission focuses the summary when only its messages block.
    /// <summary>Gets or sets the id of the rendered <see cref="FormErrorSummary"/>.</summary>
    /// <value>The id while the part renders its element; otherwise, <see langword="null"/>.</value>
    public string? SummaryId { get; set; }

    /// <summary>Cancels every pending pass and stops following the registry, as the form goes away.</summary>
    public void Dispose()
    {
        CancelAll();
        registry.KeysChanged = null;
        listeners.Clear();
    }

    /// <summary>Adds a listener that runs after the summary's messages or <see cref="FormValidating"/> changed.</summary>
    /// <param name="listener">The listener.</param>
    public void AddListener(Action listener) => listeners.Add(listener);

    /// <summary>Removes a listener added with <see cref="AddListener"/>.</summary>
    /// <param name="listener">The listener.</param>
    public void RemoveListener(Action listener) => listeners.Remove(listener);

    /// <summary>Registers a validator.</summary>
    /// <param name="validator">The validator.</param>
    /// <returns>The registration, which removes the validator when disposed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validator"/> is <see langword="null"/>.</exception>
    public IDisposable Add(IFormValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        Registration registration = new(this, validator);
        registrations.Add(registration);
        return registration;
    }

    /// <summary>Runs a pass scoped to one field.</summary>
    /// <param name="field">The field.</param>
    /// <param name="trigger">Why the pass runs.</param>
    /// <returns>A task that completes when the results were applied, or the pass was cancelled; it never faults.</returns>
    public Task RunFieldPass(FieldRootContext field, FormValidationTrigger trigger)
    {
        if (fieldPasses.TryGetValue(field, out Pass? older))
        {
            Cancel(older);
        }

        if (registrations.Count == 0)
        {
            return Task.CompletedTask;
        }

        Pass pass = Start(field, new FormValidationRequest(trigger, fieldScoped: true, field.Identifier, field.Name, registry));
        if (pass.Finished)
        {
            return Task.CompletedTask;
        }

        fieldPasses[field] = pass;
        field.SetPassPending(true);
        return pass.Completion;
    }

    /// <summary>Runs a pass over the whole form, after cancelling every pending pass.</summary>
    /// <param name="trigger">Why the pass runs: <see cref="FormValidationTrigger.Submit"/> or <see cref="FormValidationTrigger.Validate"/>.</param>
    /// <returns>A task that completes with the pass's outcome when every validator answered, or the pass was cancelled; it never faults.</returns>
    public Task<FormPassOutcome> RunFormPassAsync(FormValidationTrigger trigger)
    {
        CancelAll();
        if (registrations.Count == 0)
        {
            return s_applied;
        }

        Pass pass = Start(null, new FormValidationRequest(trigger, fieldScoped: false, null, null, registry));
        if (pass.Finished)
        {
            return pass.Faulted ? s_faulted : s_applied;
        }

        formPass = pass;
        listeners.Notify();
        return pass.Completion;
    }

    /// <summary>Cancels every pending pass.</summary>
    public void CancelAll()
    {
        if (formPass is { } pending)
        {
            Cancel(pending);
        }

        if (fieldPasses.Count > 0)
        {
            foreach (Pass pass in fieldPasses.Values.ToArray())
            {
                Cancel(pass);
            }
        }
    }

    /// <summary>Cancels a field's pending pass and forgets the field, which is going away.</summary>
    /// <param name="field">The field.</param>
    public void ForgetField(FieldRootContext field)
    {
        if (fieldPasses.TryGetValue(field, out Pass? pass))
        {
            Cancel(pass);
        }

        showing.Remove(field);
    }

    private static bool InScope(in FormValidationMessage message, FieldRootContext? field)
    {
        if (field is null)
        {
            return true;
        }

        return message.Kind switch
        {
            FormValidationMessageKind.Identifier => field.Identifier is { } identifier && identifier.Equals(message.Identifier),
            FormValidationMessageKind.Name => field.Name is { Length: > 0 } name && string.Equals(name, message.Name, StringComparison.Ordinal),
            _ => false,
        };
    }

    private static bool Matches(in FormValidationMessage message, FieldRegistryEntry entry) => message.Kind switch
    {
        FormValidationMessageKind.Identifier => entry.Identifier is { } identifier && identifier.Equals(message.Identifier),
        FormValidationMessageKind.Name => entry.Name is { Length: > 0 } name && string.Equals(name, message.Name, StringComparison.Ordinal),
        _ => false,
    };

    private static bool SameMessages(List<FormValidationMessage> left, List<FormValidationMessage> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!left[i].Equals(right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SameList(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    // Calls every validator in registration order; a validator that answers synchronously is applied at once.
    private Pass Start(FieldRootContext? field, FormValidationRequest request)
    {
        int count = registrations.Count;
        Pass pass = new(field, count);
        for (int i = 0; i < count && i < registrations.Count; i++)
        {
            Registration registration = registrations[i];
            Slot slot = new(registration);
            pass.Slots[i] = slot;
            ValueTask<FormValidationResult> pending;
            try
            {
                pending = registration.Validator.ValidateAsync(request, slot.Source.Token);
            }
            catch (Exception exception)
            {
                Settle(pass, slot, null, exception);
                continue;
            }

            if (pending.IsCompleted)
            {
                FormValidationResult? result = null;
                Exception? failure = null;
                try
                {
                    result = pending.Result;
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                Settle(pass, slot, result, failure);
                continue;
            }

            pass.Remaining++;
            _ = AwaitSlotAsync(pass, slot, pending);
        }

        if (pass.Remaining == 0)
        {
            pass.Finished = true;
        }

        return pass;
    }

    private async Task AwaitSlotAsync(Pass pass, Slot slot, ValueTask<FormValidationResult> pending)
    {
        FormValidationResult? result = null;
        Exception? failure = null;
        try
        {
            result = await pending.ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        if (slot.Abandoned)
        {
            // The pass was cancelled, or the registration removed, and already accounted for.
            slot.Source.Dispose();
            return;
        }

        Settle(pass, slot, result, failure);
        if (--pass.Remaining == 0)
        {
            Finish(pass);
        }
    }

    // A validator's answer: applied, or a failure that faults the pass; the cancellation the form asked for is neither.
    private void Settle(Pass pass, Slot slot, FormValidationResult? result, Exception? failure)
    {
        slot.Done = true;
        bool asked = slot.Source.IsCancellationRequested;
        slot.Source.Dispose();
        if (failure is not null)
        {
            if (failure is OperationCanceledException && asked)
            {
                return;
            }

            pass.Faulted = true;
            Dispatch(failure);
            return;
        }

        if (result is not null && !pass.Cancelled && !slot.Registration.Disposed)
        {
            Apply(slot.Registration, result, pass.Field);
        }
    }

    private void Cancel(Pass pass)
    {
        if (pass.Finished)
        {
            return;
        }

        pass.Cancelled = true;
        foreach (Slot? slot in pass.Slots)
        {
            Abandon(slot);
        }

        Finish(pass);
    }

    private void Abandon(Slot? slot)
    {
        if (slot is null || slot.Done || slot.Abandoned)
        {
            return;
        }

        slot.Abandoned = true;
        try
        {
            slot.Source.Cancel();
        }
        catch (Exception exception)
        {
            // A callback the validator registered on its token threw.
            Dispatch(exception);
        }
    }

    private void Finish(Pass pass)
    {
        pass.Finished = true;
        if (pass.Field is { } field)
        {
            if (fieldPasses.TryGetValue(field, out Pass? current) && ReferenceEquals(current, pass))
            {
                fieldPasses.Remove(field);
                field.SetPassPending(false);
            }
        }
        else if (ReferenceEquals(formPass, pass))
        {
            formPass = null;
            listeners.Notify();
        }

        pass.Complete(pass.Cancelled ? FormPassOutcome.Cancelled : pass.Faulted ? FormPassOutcome.Faulted : FormPassOutcome.Applied);
    }

    private void Dispatch(Exception exception)
    {
        if (DispatchException is { } dispatch)
        {
            _ = dispatch(exception);
        }
    }

    // ADR 19 decision 4, the scope rule.
    private void Apply(Registration registration, FormValidationResult result, FieldRootContext? field)
    {
        IReadOnlyList<FormValidationMessage> reported = result.Messages;
        List<FormValidationMessage> old = registration.Messages;
        if (reported.Count == 0 && old.Count == 0)
        {
            return;
        }

        List<FormValidationMessage> next = new(reported.Count + old.Count);
        for (int i = 0; i < reported.Count; i++)
        {
            FormValidationMessage message = reported[i];
            if ((InScope(message, field) || (result.IsComplete && old.Contains(message))) && !next.Contains(message))
            {
                next.Add(message);
            }
        }

        if (!result.IsComplete)
        {
            for (int i = 0; i < old.Count; i++)
            {
                FormValidationMessage message = old[i];
                if (!InScope(message, field) && !next.Contains(message))
                {
                    next.Add(message);
                }
            }
        }

        if (SameMessages(next, old))
        {
            return;
        }

        registration.Messages = next;
        Distribute();
    }

    private void Remove(Registration registration)
    {
        registrations.Remove(registration);
        if (formPass is { } pending)
        {
            AbandonSlotOf(pending, registration);
        }

        if (fieldPasses.Count > 0)
        {
            foreach (Pass pass in fieldPasses.Values.ToArray())
            {
                AbandonSlotOf(pass, registration);
            }
        }

        foreach (FieldRootContext field in showing)
        {
            field.SetValidatorMessages(registration, null, null);
        }

        if (registration.Messages.Count > 0)
        {
            registration.Messages = [];
            Distribute();
        }
    }

    private void AbandonSlotOf(Pass pass, Registration registration)
    {
        foreach (Slot? slot in pass.Slots)
        {
            if (slot is not null && ReferenceEquals(slot.Registration, registration) && !slot.Done && !slot.Abandoned && pass.Remaining > 0)
            {
                Abandon(slot);
                if (--pass.Remaining == 0 && !pass.Finished)
                {
                    Finish(pass);
                }

                return;
            }
        }
    }

    private void OnKeysChanged()
    {
        if (distributing)
        {
            return;
        }

        if (showing.Count > 0 || summaryErrors.Count > 0 || summaryWarnings.Count > 0 || AnyMessages())
        {
            Distribute();
        }
    }

    private bool AnyMessages()
    {
        foreach (Registration registration in registrations)
        {
            if (registration.Messages.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    // Gives every registered field its messages from each registration, clears the fields that no longer match any, and
    // recomputes the summary's messages.
    private void Distribute()
    {
        if (distributing)
        {
            return;
        }

        distributing = true;
        try
        {
            HashSet<FieldRootContext> reached = [];
            IReadOnlyList<string> ids = registry.Ids;
            for (int e = 0; e < ids.Count; e++)
            {
                if (!registry.TryGet(ids[e], out FieldRegistryEntry entry) || entry.Control is not FieldRootContext field)
                {
                    continue;
                }

                foreach (Registration registration in registrations)
                {
                    List<string>? errors = null;
                    List<string>? warnings = null;
                    foreach (FormValidationMessage message in registration.Messages)
                    {
                        if (Matches(message, entry))
                        {
                            if (message.Severity == MessageSeverity.Error)
                            {
                                (errors ??= []).Add(message.Text);
                            }
                            else
                            {
                                (warnings ??= []).Add(message.Text);
                            }
                        }
                    }

                    if (errors is not null || warnings is not null)
                    {
                        field.SetValidatorMessages(registration, errors, warnings);
                        reached.Add(field);
                    }
                    else if (showing.Contains(field))
                    {
                        field.SetValidatorMessages(registration, null, null);
                    }
                }
            }

            foreach (FieldRootContext field in showing)
            {
                if (!reached.Contains(field))
                {
                    foreach (Registration registration in registrations)
                    {
                        field.SetValidatorMessages(registration, null, null);
                    }
                }
            }

            showing = reached;
            UpdateSummary();
        }
        finally
        {
            distributing = false;
        }
    }

    private void UpdateSummary()
    {
        List<string>? errors = null;
        List<string>? warnings = null;
        foreach (Registration registration in registrations)
        {
            foreach (FormValidationMessage message in registration.Messages)
            {
                if (message.Kind != FormValidationMessageKind.Form && MatchesAnyEntry(message))
                {
                    continue;
                }

                if (message.Severity == MessageSeverity.Error)
                {
                    (errors ??= []).Add(message.Text);
                }
                else
                {
                    (warnings ??= []).Add(message.Text);
                }
            }
        }

        IReadOnlyList<string> nextErrors = errors is null ? s_none : errors;
        IReadOnlyList<string> nextWarnings = warnings is null ? s_none : warnings;
        if (SameList(nextErrors, summaryErrors) && SameList(nextWarnings, summaryWarnings))
        {
            return;
        }

        summaryErrors = nextErrors;
        summaryWarnings = nextWarnings;
        listeners.Notify();
    }

    private bool MatchesAnyEntry(in FormValidationMessage message)
    {
        IReadOnlyList<string> ids = registry.Ids;
        for (int e = 0; e < ids.Count; e++)
        {
            if (registry.TryGet(ids[e], out FieldRegistryEntry entry) && Matches(message, entry))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>One validator's registration, which is also its source in a field's external-error slot.</summary>
    private sealed class Registration(FormValidators owner, IFormValidator validator) : IDisposable
    {
        public IFormValidator Validator { get; } = validator;

        public List<FormValidationMessage> Messages { get; set; } = [];

        public bool Disposed { get; private set; }

        /// <inheritdoc />
        public void Dispose()
        {
            if (Disposed)
            {
                return;
            }

            Disposed = true;
            owner.Remove(this);
        }
    }

    /// <summary>One validator's part of a pass: its cancellation source.</summary>
    private sealed class Slot(Registration registration)
    {
        public Registration Registration { get; } = registration;

        public CancellationTokenSource Source { get; } = new();

        // Settled: answered and accounted for, its source disposed.
        public bool Done { get; set; }

        // Cancelled by the form (the pass, or the registration's removal) and already accounted for.
        public bool Abandoned { get; set; }
    }

    /// <summary>One pass: its scope, its validators' slots and its completion.</summary>
    private sealed class Pass(FieldRootContext? field, int count)
    {
        private TaskCompletionSource<FormPassOutcome>? completion;

        public FieldRootContext? Field { get; } = field;

        public Slot?[] Slots { get; } = new Slot?[count];

        public int Remaining { get; set; }

        public bool Cancelled { get; set; }

        public bool Faulted { get; set; }

        public bool Finished { get; set; }

        public Task<FormPassOutcome> Completion => (completion ??= new TaskCompletionSource<FormPassOutcome>(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

        public void Complete(FormPassOutcome outcome) => completion?.TrySetResult(outcome);
    }
}

/// <summary>Specifies how a pass of a form's external validators ended.</summary>
internal enum FormPassOutcome
{
    /// <summary>Every validator answered and its result was applied.</summary>
    Applied,

    /// <summary>The pass was cancelled before every validator answered; nothing more is applied.</summary>
    Cancelled,

    /// <summary>A validator threw; its exception went to the form's error boundary.</summary>
    Faulted,
}
