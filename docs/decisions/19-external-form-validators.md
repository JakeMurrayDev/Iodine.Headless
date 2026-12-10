# ADR 19 — External form validators

| | |
|---|---|
| Status | accepted (2026-12-10) |
| Project | Iodine.Headless.Blazor |
| Decides | how a validator component from another assembly takes part in a `Form`: the public hook and its registration, how its messages find fields, when the form calls it, how a submission waits for it, where messages that no field shows go, how warnings and pending validation are exposed, and how it relates to `EditContext` participation |
| Affects | no requirement ID changes: this record is the contract of the port addition, as ADR 05 Amendments 2026-10-22 is for `EditContext` participation, and dated notes point here from FFI-STR-05, FFI-FRM-04, FFI-FRM-14, FFI-FRM-25, FRM-DOM-02, FRM-FOC-01, FRM-EVT-01, FRM-FRM-02, FLD-API-30, FLD-API-35 and FLD-DOM-04; amends ADR 05 (Amendments 2026-10-22, "`Form` stays Base UI's form"); ADR 04 (the `form` module's submit requests carry a sequence); ADR 08 (the new public types and part); ADR 14 (six verification items); ADR 16 (one allocation budget) |

## Context

Iodine.Validation (sibling repository, unreleased) is a source-generated, NativeAOT-safe validation library. Its validators are `IAsyncValidator<T>` and validate a whole model; each `ValidationError` has a path (`Lines[2].Sku`, the root being the empty string), a rule code, a message formatted on demand and a severity (`Error`, `Warning`, `Info`) (its ADRs 0009 and 0020). It plans one `<Validator/>` component for both form stacks:

```razor
<EditForm Model="order"><Validator /></EditForm>
<Form><Validator Model="order" /></Form>
```

Inside `EditForm` it uses Blazor's `EditContext` and needs nothing from this library; its `docs/DEFERRED.md` already plans a generated path → `FieldIdentifier` resolver for that host. Inside `Form` it cannot work today:

1. **The form scope is internal.** `Form` cascades its scope fixed as the internal `IFormScope` (`Field/IFormScope.cs`; `Form.BuildRenderTree`), so a component in another assembly cannot receive it.
2. **Nothing public reaches submission or the validation modes.** `Errors`, `OnSubmit` and `OnFormSubmit` are parameters the page sets; a child component cannot run at submission, on a change or at a blur.
3. **Fields are found by name, and the external-error slot is internal.** `FieldRootContext.SetExternalErrors(source, messages)` holds the messages of a cascaded `EditContext` per source, folds them into `Invalid` (so the registry entry blocks submission, as FFI-FRM-27 folds the `invalid` prop) and `FieldError` shows them after the form's errors (`Field/FieldError.cs`, the `outside` slot). It is internal, and `Errors` is keyed by name. A correction to the problem as first stated: inside a `Form` a bound control gets *no* default name, because `EditContextParticipation.FieldName` is non-null only while an `EditContext` is cascaded; the default `FieldIdentifier.FieldName` (`Sku`), and the collision of `Lines[0].Sku` with `Lines[1].Sku`, occur only inside `EditForm`.
4. **Submission never waits for asynchronous validation** (FFI-FRM-14, FRM-FRM-02): Base UI inspects only the synchronously published registry state, so a pending "email already taken" check lets the form submit. That is Base UI's behaviour and the port keeps it for `FieldRoot.Validate`.
5. **Messages no field can show have no home**: object-level rules, rules on members no control is bound to.

Constraints: this library never references Iodine.Validation, and any library can implement the hook; both libraries are unreleased, so breaking changes are allowed; both interactive render modes (ADR 01); trim and AOT clean (ADR 16 rule 1); no boxing (ADR 05 §4). The submission already runs in two phases on a runtime that is not in-process (`Form.HandleSubmitAsync`; ADR 04 Amendments 2026-12-01): the request validates and answers `proceed`, and the commit runs the callbacks only while `FieldRegistry.Version` and `FormScope.ErrorsVersion` are unchanged.

## Decision

1. **A public host and a public validator interface.** The validator implements an interface and registers it with a host the form cascades; the form decides when to call it (pull), so it can await, cancel and tell what is pending. A sketch, names subject to ADR 08:

   ```csharp
   namespace Iodine.Headless.Blazor;

   public interface IFormValidationHost
   {
       // Disposing the registration cancels the validator's pending passes and removes its messages.
       IDisposable AddValidator(IFormValidator validator);
   }

   public interface IFormValidator
   {
       ValueTask<FormValidationResult> ValidateAsync(FormValidationRequest request, CancellationToken cancellationToken);
   }

   public enum FormValidationTrigger { Submit, Validate, Change, Blur }

   public sealed class FormValidationRequest
   {
       public FormValidationTrigger Trigger { get; }
       public FieldIdentifier? Field { get; }   // the field the pass is for; null for the whole form or a field with no identifier
       public string? FieldName { get; }        // that field's effective name, if any
       public FormValues Values { get; }        // built on first read
   }

   public enum MessageSeverity { Error, Warning }

   public sealed class FormValidationResult
   {
       public bool IsComplete { get; init; } = true;   // the validator's whole verdict, not only the pass's scope (decision 4)
       public void Add(in FieldIdentifier field, string message, MessageSeverity severity = MessageSeverity.Error);
       public void Add(string fieldName, string message, MessageSeverity severity = MessageSeverity.Error);
       public void AddFormMessage(string message, MessageSeverity severity = MessageSeverity.Error);
   }
   ```

   The internal `IFormScope` extends `IFormValidationHost`, so the existing fixed `CascadingValue<IFormScope>` supplies a `[CascadingParameter] IFormValidationHost?` (Blazor matches a cascading parameter whose type is assignable from the supplied value's type; verification item 1). No second cascade is rendered and `IFormScope` stays internal. `DefaultFormScope` does not implement the host (decision 9). Validators are called, and their messages listed, in registration order.

2. **Messages find fields by `FieldIdentifier`, or by name; never by a path.**
   - A control given its expression parameter (`ValueExpression`, `CheckedExpression`, `ValuesExpression`) builds its `FieldIdentifier` whether or not an `EditContext` is cascaded; the identifier stops depending on the context in `EditContextParticipation`, while the name default and `NotifyFieldChanged` still need one. The registry entry carries it (`FieldRegistryEntry.Identifier`).
   - A name key matches the entries whose effective name equals it, as `Errors` does (FFI-API-04). It serves validators that work on `FormValues` rather than a model.
   - A key that matches several entries (two controls bound to one member, two fields of one name) applies to each.
   - Names, their defaults and `Errors` are unchanged. A list whose values are submitted by name sets `Name` per row, as today.
   - Iodine.Validation maps its paths to identifiers with the generated resolver it already plans for `EditContext`, so one resolver serves both hosts, and its `CamelCase` and `Json` path naming map back to members at compile time.
   - The limits are `EditForm`'s: an identifier's owner must be a reference type, so rows that are structs cannot be matched; a row component reused without `@key` keeps its first identifier, because the identifier is built once (ADR 16 rule 7, audit F12). The handbook tells consumers to key rows.

3. **When the form calls its validators.** At the same points where a field runs its own validator, so a field's effective `ValidationMode` means the same for both:
   - `Change`, when the field's change validation runs: gated by FFI-FRM-01, after the field's debounce (FFI-FRM-02, FFI-API-03);
   - `Blur`, at the blur commit in `OnBlur` mode (FFI-FRM-03);
   - `Submit`, on every submission (decision 5);
   - `Validate`, from `Form.ValidateAsync()` (the whole form), `Form.ValidateAsync(name)` and `FieldRoot.ValidateAsync()` (that field).

   A newer pass for a field cancels the older pass for the same field; a whole-form pass cancels every pending pass. A control outside any `FieldRoot` has the default field scope (FFI-STR-01), so no `Change` or `Blur` pass runs for it, and its messages are unmatched (decision 6).

4. **What a result replaces (the scope rule).** A pass has a scope: one field for `Change`, `Blur` and a field's `Validate`; the whole form for `Submit` and the form's `Validate`.
   - A pass *raises* messages only inside its scope: typing in one field never shows "Required" on fields the user has not reached.
   - A complete result (`IsComplete`, the default) *retires* that validator's messages anywhere they are no longer reported: fixing `Start` clears "End must be after Start" shown on `End`. An incomplete result replaces messages only inside its scope.
   - Form-level messages are raised only by whole-form passes and retired by any complete pass.
   - Each registration is its own source in a field's external-error slot, so one validator's result never touches another's messages or the `EditContext`'s.
   - A validator's messages stay until its next pass reports otherwise, as the field's own validator's do; they are not cleared by a change of value, as `Errors` is (FFI-FRM-26).
   - What `FieldError` shows first is unchanged: the form's `Errors`, then the external-error slot (its sources in the order they reported), then the field's own messages.

5. **A submission waits for its validators.** The submission's steps (FFI-ALG-05; FRM-EVT-01) become, as a port addition:
   1. count the submission (FRM-STA-03);
   2. read the controls and, on Server, run the refresh barrier (audit F4), so the model holds every committed value;
   3. start each field's `Validate` as today: its synchronous part publishes, and a pending field validator is still not awaited (FFI-FRM-14 unchanged);
   4. cancel every pending validator pass, start every validator with `Submit`, render `data-validating` (decision 8) and await them all;
   5. apply their results (decision 4);
   6. block when any registry entry is invalid or any error-severity message is form-level or unmatched; otherwise run the callbacks as today.

   `FieldRoot.Validate` keeps Base UI's contract (asynchronous work never blocks); an `IFormValidator` is the port's contract (awaited). Further rules:
   - **Server's two phases.** The `proceed` stamp is taken after step 5. A change during the await bumps `FieldRegistry.Version`, so the commit asks again, as it does today; applying validator messages changes neither `Version` nor `ErrorsVersion`, or the request would never settle.
   - **A second submission while one waits supersedes it.** The earlier pass is cancelled and its request answered `handled`, with no callback run; the later one runs every step. The `form` module tags each submit request with a sequence and ignores an answer that is not the latest. Today `form.ts` sends a request per submit event without ordering, and `act` posts through the latest `lastRead`, so a late `submit` answer would post another request's read; long awaits make that likely.
   - **Cancellation** (superseded, the validator unregistered, the form disposed) discards the pass; the messages already shown stay (FFI-FRM-13's rule).
   - **A validator that throws**, other than the cancellation the form asked for, reaches the form's error boundary through `DispatchExceptionAsync` (ADR 16 rule 8). A `Submit` pass that threw blocks the submission: it fails closed. Its earlier messages stay.
   - **No timeout of the form's own.** The validator bounds its work through its token; the form's five-second refresh bound applies to refreshes only.

6. **A part for messages no field shows: `FormErrorSummary`** (chosen by the user 2026-12-10, open decision A). The new part renders the form-level messages and the messages whose key matches no registered entry, as `FieldError` renders a field's (text for one, a list for several). It renders only while it has error-severity messages, carries an id, and throws outside a `Form` as the field parts do outside a field (FFI-STR-02). Such messages block submission whether or not the part is rendered, so a rule on an unbound member is never lost. When only these messages block a submission, the part takes focus (chosen by the user 2026-12-10, open decision B): it renders `tabindex="-1"`, and the blocked answer lists its id, which `focusFirstInvalid` in `form.ts` resolves as it resolves a control's; when the part is not rendered, nothing is focused. When a field is also invalid, the first invalid control is focused as today (FFI-FOC-01/02).

7. **Warnings are carried, never blocking.** A warning never affects validity: no `data-invalid`, no `aria-invalid`, no blocked submission, and `FieldError` does not show it. `FieldValidityState` gains `Warnings`; consumers render them inside `FieldDescription`, whose id is already in the control's `aria-describedby`. `FormErrorSummary`'s state exposes form-level warnings beside its errors; the part renders errors only. Iodine.Validation maps `Info` to `Warning` or drops it; this library has two severities.

8. **`data-validating`** (written by C#; a port addition, Base UI renders none):
   - on the `Form` element while a `Submit` or whole-form `Validate` pass is pending;
   - on every part of a field that carries `data-invalid`, while a pass scoped to that field, or the field's own asynchronous validator (FFI-FRM-11), is pending.

   A pending validator pass leaves the field's shown messages as they are; the field's own neutral publish (FFI-FRM-11) is unchanged.

9. **Only inside a `Form`.** The default form scope is one registry per circuit, shared by every field outside a form (FFI-STR-05), never submits, and is in `OnSubmit` mode with a submission count of zero, so no pass would ever run. A validator outside a `Form` finds no host; Iodine.Validation's component throws when it finds neither host.

10. **`EditContext` participation is unchanged.** Both are sources in the same external-error slot, so nothing shows twice unless a consumer supplies both. A validator attaches to one host, the `Form` host first; nested forms are invalid HTML, so the two meet only where a consumer cascades an `EditContext` around a `Form` by hand, which is theirs to configure.

11. **The amendment of ADR 05.** `Form` still takes no model and cascades no `EditContext`, and its validation is still Field's pipeline: the same field states, modes, registry and blocking rule. Validators supply verdicts into that pipeline through the external-error slot and `FormErrorSummary`; they never add a second set of states, modes or a second submission. The option ADR 05 declined on 2026-10-22, "two validation models in one form", stays declined.

## Open decisions

**A. The name of the form-level part. Settled 2026-12-10: `FormErrorSummary` (chosen by the user).** The options first were `FormError` (ADR 08's `FamilyPart` form, parallel to `FieldError`, one letter away from the existing `FormErrors` type; the recommendation), `FormMessages` and `FormErrorSummary`. The user chose `FormMessages` on 2026-12-10, then, the same day, `FormErrors`, since the part renders errors only (decision 7). `FormErrors` is already the public type of `Form.Errors` (`Form/FormErrors.cs`; ADR 08 Amendments 2026-10-23), used by the handbook, the site's demos, the samples and the tests, so the part could take that name only if the map type were renamed (to `FormFieldErrors`, say). The user kept the map type and chose `FormErrorSummary` the same day: it says the part renders errors only, and nothing existing is renamed.

**B. Focus when only form-level or unmatched messages block a submission. Settled 2026-12-10: (a), focus the part (chosen by the user; decision 6).** The options were: (a) focus the part: it renders `tabindex="-1"` and the blocked answer lists its id, which `focusFirstInvalid` in `form.ts` already resolves by id; nothing is focused when the part is not rendered. (b) Focus nothing; the consumer gives the part `role="alert"`. (c) leave focus on the submitter. (a) was the recommendation: a blocked submission that moves focus nowhere looks like a dead button to a screen-reader user.

## Consequences

* New public API: `IFormValidationHost`, `IFormValidator`, `FormValidationRequest`, `FormValidationTrigger`, `FormValidationResult`, `MessageSeverity`, the `FormErrorSummary` part; `FieldValidityState` gains a positional `Warnings` (a breaking change, allowed before the first release).
* The requirement documents keep describing Base UI (conventions §3.4) and gain no ID: this record is the contract, as ADR 05 Amendments 2026-10-22 is for `EditContext` participation, and its verification items hold the tests (ADR 14 §3). Dated notes (conventions §3.5) on the bullets listed under Affects point here; every statement stands, so the `implemented` status of `form.md` and `field.md` is unaffected.
* `form.ts`'s request sequence (ADR 04) also closes the ordering gap without any validator registered.
* `CONTEXT.md` gains: form validator, validator pass, pass scope, form-level message. The handbook's forms page gains a section; the translation guide lists the hook as having no Base UI counterpart.
* Iodine.Validation's `<Validator>` implements `IFormValidator`, sets `IsComplete`, and shares its resolver with its `EditContext` host.
* Cost: one result per pass, and one whole-model validation per change of a field in `OnChange` mode. Iodine.Validation allocates only on failure; the pass is pinned by an allocation budget (ADR 16 rule 7).

## Verification items

Tagged `[Trait("Verifies", "ADR19-n")]` and `@verifies ADR-19/n` (ADR 14 §3); scheduled in ADR 14 §2 (Amendments 2026-12-10) for the change that builds this record.

1. A component in another assembly with `[CascadingParameter] IFormValidationHost?` receives the form's scope through the existing cascade, and receives nothing outside a `Form`. [L2]
2. Rows bound in a `@foreach` (`line.Sku`) each match their own messages; a struct row is refused as `EditForm` refuses it. [L2]
3. A submission waits for a pending validator and is blocked by its error, on both render modes; on Server a change during the await makes the commit ask again. [L4]
4. A second submission during the await runs the callbacks once, with the second submission's values; the module ignores the stale answer. [L3, L4]
5. The trim and AOT analyzers report no IL2xxx or IL3xxx diagnostic for the hook (the probe of PR 88).
6. A `Change` pass with one registered validator stays within its allocation budget. [L2]

## Considered options

* **Make `IFormScope` public.** Exposes the registry, `ClearErrors` and the listeners, none of which a validator needs.
* **An event model like `EditContext`** (the form cascades events and a message store that validators push into). Its validation request is synchronous, which is why asynchronous rules cannot block an `EditForm` submission; the form could not await, cancel or tell what is pending.
* **A `Validators` or `Model` parameter on `Form`.** The page, not a child component, would own validation; the model half is what ADR 05 declined.
* **Identity by full path,** with default names switched to the member path. A `@foreach` binding has no index and no root, this library does not know the validator's model root, and `name`, `FormData` and `Form.Values` would change. **Both path and identifier**: the path half has the same faults.
* **Let field validators block submission** (change FFI-FRM-14). Diverges from Base UI's tested behaviour ("submits when a valid async validator is pending").
* **Warnings dropped by the validator, or rendered by it.** Dropping loses them; a validator rendering them itself loses `aria-describedby`, which this library composes.
* **Hosts outside a `Form` through the default scope.** No submission and no trigger; one registry shared by every formless field of the circuit.
* **Ignore a second submission while one waits.** Simpler, but on Server the model may have changed in between, and the first answer would submit stale values.
* **A form-side timeout.** Picks a number for every validator; the validator's token is the better owner.

## Amendments

**2026-12-10, accepted (chosen by the user the same day).** Proposed and accepted the same day, its two open decisions settled by the user before acceptance (`FormErrorSummary`; the part takes focus). The draft planned new requirement IDs in `form.md`, `field.md` and FFI; on acceptance the record follows the precedent of ADR 05 Amendments 2026-10-22 instead (Consequences, second bullet).

**2026-12-10, built (the change that builds this record; the deviations below settled by the implementing agent under the user's "apply" the same day; the user may overturn them).** The hook, the passes, the summary, the warnings and `data-validating` are built as decisions 1–8 say, with four deviations:

- *Decision 1, `DefaultFormScope`.* `IFormScope` extends `IFormValidationHost`, so the default scope implements the host; its `AddValidator` throws "Iodine: External form validators run only inside a `Form`." The default scope is never cascaded, so a `[CascadingParameter] IFormValidationHost?` outside a `Form` still receives `null` (verification item 1); "does not implement the host" reads "implements it only to refuse".
- *Decision 1, the request.* `FormValidationRequest` gains `IsFieldScoped`. A pass for a field with neither an identifier nor a name has `Field` and `FieldName` both `null`, as a whole-form request has, so a validator could not tell the two apart.
- *Decision 5, WebAssembly.* A `Submit` pass that did not complete synchronously takes the two phases on WebAssembly too (it answers `proceed`), since the user can change a control while it waits. A commit that arrives while a request awaits its pass answers `handled` and leaves the request alone.
- *Decision 7, the record.* `FieldValidityState`'s `Warnings` sits after `Errors`: `(Validity, Error, Errors, Warnings, Value, InitialValue, TransitionStatus)` (ADR 08 Amendments 2026-12-10).

`data-validating` is written by `PartBase`, from a `Validating` member the form and every part that carries `data-invalid` override (Field, Input, the checkable controls and their groups, Number Field, OTP Field, Select, Combobox, Autocomplete and Slider parts). `FieldStateSnapshot` gains `Validating`, so the parts that re-render on a snapshot change render it without more plumbing; the roots that compare state fields one by one track it themselves. The verification items close with this change:

1. L2 `FormValidatorTests` "port: a validator component in another assembly receives the form's host, and none outside a form" (`FormValidatorProbe` lives in the test assembly).
2. L2 `FormValidatorTests` "port: rows bound in a loop each match their own messages" and "port: a row that is a struct is refused, as EditForm refuses it".
3. L4 `form.spec.ts`, "Form external validators", three `@verifies ADR-19/3` titles on both render modes (the `form-validators` fixture holds each `Submit` pass until the spec releases it).
4. L3 `form.test.ts`, two `@verifies ADR-19/4` titles (the module ignores a superseded answer, and commits only for the latest request); L4 `form.spec.ts` "@verifies ADR-19/4 port: a second submission during the await runs the callbacks once, with its own values", both modes.
5. The library builds with `IsTrimmable` and `IsAotCompatible` and warnings as errors; a clean Release build reports no IL2xxx or IL3xxx diagnostic. The hook adds no reflection: `FieldIdentifier.Create`, which PR 88's probe cleared, is the only expression read, and it is unchanged.
6. L2 `FormValidatorAllocationBudgetTests`: a keystroke whose field runs a `Change` pass with one registered validator, 1,424 B (ADR 16 Amendments 2026-12-10).

L2 also covers the behaviour of decisions 3–8 (`FormValidatorTests`, tagged `[Trait("Coverage", "adr-19-decision-n")]`). The GitHub issues of the six items (ADR 14 §2) are [issue 521](https://github.com/JakeMurrayDev/Iodine.Headless.Blazor/issues/521) to [issue 526](https://github.com/JakeMurrayDev/Iodine.Headless.Blazor/issues/526), in item order, filed the same day at the user's request; they close when the change merges to `main`.
