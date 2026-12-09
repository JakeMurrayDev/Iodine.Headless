using AngleSharp.Dom;
using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

// The namespace is the project's root: a namespace named after the family would hide the parts' types.
namespace Iodine.Headless.Blazor.Tests.Components;

// FieldRoot.test.tsx and FieldItem.test.tsx titles that swap, hide or add a field's control (the untested citations of
// field.md and field-and-form-infrastructure.md, 2026-12-02). Base UI's `<Activity mode="hidden">` destroys a control's
// effects and keeps its element; Blazor keeps no element of a removed component, so, as "keeps an explicit control id
// while the subtree is hidden" does, the port takes the control away and brings it back (an unmount and a remount, which
// the titles name) and asserts what the scope keeps meanwhile. The checkbox context answers the button and form modules;
// the other modules (Select's, Switch's) run in bUnit's loose mode, since their popups play no part here.
/// <summary>A field whose control is replaced, hidden, remounted or joined by another field-aware control.</summary>
public sealed class FieldControlSwapTests : IDisposable
{
    private readonly CheckboxTestContext test = new();

    public FieldControlSwapTests() => test.Context.JSInterop.Mode = JSRuntimeMode.Loose;

    private BunitContext Context => test.Context;

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "re-associates the label when a CheckboxGroup is replaced by another control")]
    [Trait("Coverage", "citations-2026-12-02")]
    [Trait("Requirement", "FLD-DOM-06")]
    [Trait("Requirement", "FFI-ARIA-04")]
    [Trait("Requirement", "FFI-ALG-07")]
    public void Re_associates_the_label_when_a_CheckboxGroup_is_replaced_by_another_control()
    {
        RenderFragment Build(bool multi) => Field(null, content =>
        {
            content.AddContent(0, Label("Answer"));
            if (multi)
            {
                content.AddContent(1, SliderTestContext.Part<CheckboxGroup>(g => g
                    .Add(x => x.AllValues, ["a"])
                    .AddChildContent(SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Value, "a")))));
            }
            else
            {
                content.AddContent(2, SliderTestContext.Part<FieldControl>(c => c.AddUnmatched("data-testid", "control")));
            }
        });
        IRenderedComponent<SliderHost> cut = Context.Render<SliderHost>(p => p.AddChildContent(Build(true)));

        // The group is named through `aria-labelledby`, so it suppresses `htmlFor` entirely.
        Assert.False(cut.Find("label").HasAttribute("for"));

        cut.Render(p => p.AddChildContent(Build(false)));

        Assert.Equal(cut.Find("[data-testid=control]").GetAttribute("id"), cut.Find("label").GetAttribute("for"));
    }

    [Fact(DisplayName = "keeps the group label suppressed while its subtree is hidden")]
    [Trait("Coverage", "citations-2026-12-02")]
    [Trait("Requirement", "FLD-DOM-06")]
    [Trait("Requirement", "FLD-FRM-16")]
    [Trait("Requirement", "FFI-ARIA-09")]
    [Trait("Requirement", "FFI-FRM-35")]
    public void Keeps_the_group_label_suppressed_while_its_subtree_is_hidden()
    {
        RenderFragment Build(bool visible) => Field(null, content =>
        {
            content.AddContent(0, Label("Apples"));
            if (visible)
            {
                content.AddContent(1, SliderTestContext.Part<CheckboxGroup>(g => g
                    .Add(x => x.AllValues, ["fuji", "gala"])
                    .Add(x => x.DefaultValue, [])
                    .AddUnmatched("data-testid", "group")
                    .AddChildContent(SliderTestContext.Fragments(
                        SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Parent, true)),
                        SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Value, "fuji")),
                        SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Value, "gala"))))));
            }
        });
        IRenderedComponent<SliderHost> cut = Context.Render<SliderHost>(p => p.AddChildContent(Build(true)));
        IElement label = cut.Find("[data-testid=label]");
        string labelId = label.GetAttribute("id")!;

        Assert.False(label.HasAttribute("for"));
        Assert.Equal(labelId, cut.Find("[data-testid=group]").GetAttribute("aria-labelledby"));

        cut.Render(p => p.AddChildContent(Build(false)));

        Assert.False(cut.Find("[data-testid=label]").HasAttribute("for"));

        cut.Render(p => p.AddChildContent(Build(true)));

        Assert.False(cut.Find("[data-testid=label]").HasAttribute("for"));
        Assert.Equal(labelId, cut.Find("[data-testid=group]").GetAttribute("aria-labelledby"));
    }

    // Base UI also asserts no console error, which a render loop would raise; a loop here would not return from Render.
    [Fact(DisplayName = "preserves label association without looping when a control is unmounted and remounted")]
    [Trait("Coverage", "citations-2026-12-02")]
    [Trait("Requirement", "FLD-FRM-16")]
    [Trait("Requirement", "FFI-FRM-35")]
    public void Preserves_label_association_without_looping_when_a_control_is_unmounted_and_remounted()
    {
        RenderFragment Build(bool showSelect) => Field(null, content =>
        {
            content.AddContent(0, Label("Label"));
            if (showSelect)
            {
                content.AddContent(1, Select(id: "select"));
            }
        });
        IRenderedComponent<SliderHost> cut = Context.Render<SliderHost>(p => p.AddChildContent(Build(true)));
        IElement LabelElement() => cut.Find("[data-testid=label]");
        string triggerId = cut.Find("[data-testid=trigger]").GetAttribute("id")!;

        Assert.Equal(triggerId, LabelElement().GetAttribute("for"));

        cut.Render(p => p.AddChildContent(Build(false)));

        Assert.Equal(triggerId, LabelElement().GetAttribute("for"));

        cut.Render(p => p.AddChildContent(Build(true)));

        Assert.Equal(cut.Find("[data-testid=trigger]").GetAttribute("id"), LabelElement().GetAttribute("for"));
        Assert.Equal(triggerId, LabelElement().GetAttribute("for"));
    }

    [Fact(DisplayName = "preserves a non-native label association when a control is unmounted and remounted")]
    [Trait("Coverage", "citations-2026-12-02")]
    [Trait("Requirement", "FLD-ARIA-01")]
    [Trait("Requirement", "FLD-DOM-07")]
    [Trait("Requirement", "FLD-FRM-16")]
    [Trait("Requirement", "FFI-FRM-35")]
    public void Preserves_a_non_native_label_association_when_a_control_is_unmounted_and_remounted()
    {
        RenderFragment Build(bool showSelect) => Field(null, content =>
        {
            content.AddContent(0, SliderTestContext.Part<FieldLabel>(l => l
                .Add(x => x.NativeLabel, false)
                .Add(x => x.Render, (RenderFragment)(b =>
                {
                    b.OpenElement(0, "div");
                    b.CloseElement();
                }))
                .AddUnmatched("data-testid", "label")
                .AddChildContent("Label")));
            if (showSelect)
            {
                content.AddContent(1, Select(id: null));
            }
        });
        IRenderedComponent<SliderHost> cut = Context.Render<SliderHost>(p => p.AddChildContent(Build(true)));
        string labelId = cut.Find("[data-testid=label]").GetAttribute("id")!;

        Assert.Equal(labelId, cut.Find("[data-testid=trigger]").GetAttribute("aria-labelledby"));

        cut.Render(p => p.AddChildContent(Build(false)));

        Assert.Equal(labelId, cut.Find("[data-testid=label]").GetAttribute("id"));

        cut.Render(p => p.AddChildContent(Build(true)));

        Assert.Equal(labelId, cut.Find("[data-testid=trigger]").GetAttribute("aria-labelledby"));
    }

    [Fact(DisplayName = "associates a Field.Item label with a parent checkbox")]
    [Trait("Coverage", "citations-2026-12-02")]
    [Trait("Requirement", "FLD-STR-04")]
    [Trait("Requirement", "FLD-DOM-06")]
    [Trait("Requirement", "FLD-PTR-02")]
    [Trait("Requirement", "FFI-STR-03")]
    public async Task Associates_a_Field_Item_label_with_a_parent_checkbox()
    {
        IRenderedComponent<SliderHost> cut = Context.Render<SliderHost>(p => p.AddChildContent(Field(null, content =>
            content.AddContent(0, SliderTestContext.Part<CheckboxGroup>(g => g
                .Add(x => x.AllValues, ["a", "b"])
                .AddChildContent(SliderTestContext.Fragments(
                    SliderTestContext.Part<FieldItem>(i => i.AddChildContent(SliderTestContext.Part<FieldLabel>(l => l.AddChildContent(
                        SliderTestContext.Fragments(
                            SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Parent, true).AddUnmatched("data-testid", "parent")),
                            b => b.AddContent(0, "Toggle all")))))),
                    SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Value, "a").AddUnmatched("data-testid", "a")),
                    SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Value, "b").AddUnmatched("data-testid", "b")))))))));
        IElement label = cut.Find("label");
        string? target = label.GetAttribute("for");

        Assert.False(string.IsNullOrEmpty(target));
        // label.control: the labelable element the `for` names.
        IElement control = cut.Find($"#{target}");
        Assert.Equal("input", control.LocalName);
        Assert.Equal("checkbox", control.GetAttribute("type"));

        // A click on the label reaches the parent's input, whose toggle the module reports.
        await test.ToggleAsync(cut, true, twin: TwinOf(cut, "parent"));

        Assert.Equal("true", cut.Find("[data-testid=parent]").GetAttribute("aria-checked"));
        Assert.Equal("true", cut.Find("[data-testid=a]").GetAttribute("aria-checked"));
        Assert.Equal("true", cut.Find("[data-testid=b]").GetAttribute("aria-checked"));
    }

    [Fact(DisplayName = "should debounce validation for field-aware controls")]
    [Trait("Coverage", "citations-2026-12-02")]
    [Trait("Requirement", "FLD-API-06")]
    [Trait("Requirement", "FLD-FRM-04")]
    [Trait("Requirement", "FFI-FRM-02")]
    public async Task Should_debounce_validation_for_field_aware_controls()
    {
        FakeTimeProvider clock = new();
        Context.Services.AddSingleton<TimeProvider>(clock);
        int calls = 0;
        IRenderedComponent<FieldRoot> cut = Context.Render<FieldRoot>(p => p
            .Add(x => x.ValidationDebounceTime, 100)
            .Add(x => x.ValidationMode, ValidationMode.OnChange)
            .Add(x => x.Validate, args =>
            {
                calls++;
                return ValueTask.FromResult<FieldValidationResult?>((bool)args.Value! ? "error" : null);
            })
            .AddChildContent<CheckboxRoot>()
            .AddChildContent<FieldError>());
        IElement Control() => cut.Find("[role=checkbox]");

        await test.ToggleAsync(cut, true);
        await test.SettleFormAsync(cut);

        Assert.Equal(0, calls);
        Assert.False(Control().HasAttribute("aria-invalid"));

        await cut.InvokeAsync(() => clock.Advance(TimeSpan.FromMilliseconds(99)));

        Assert.Equal(0, calls);
        Assert.False(Control().HasAttribute("aria-invalid"));

        await cut.InvokeAsync(() => clock.Advance(TimeSpan.FromMilliseconds(1)));
        await test.SettleFormAsync(cut);

        Assert.Equal(1, calls);
        Assert.Equal("true", Control().GetAttribute("aria-invalid"));
        Assert.Contains(cut.FindAll("div"), element => element.TextContent == "error");
    }

    [Fact(DisplayName = "excludes registration-gated controls from onFormSubmit when their field name is removed")]
    [Trait("Coverage", "citations-2026-12-02")]
    [Trait("Requirement", "FLD-FRM-15")]
    [Trait("Requirement", "FFI-FRM-17")]
    public async Task Excludes_registration_gated_controls_from_onFormSubmit_when_their_field_name_is_removed()
    {
        List<FormSubmitEventArgs> submits = [];
        RenderFragment Build(string? name) => SliderTestContext.Part<Form>(f => f
            .Add(x => x.OnFormSubmit, EventCallback.Factory.Create<FormSubmitEventArgs>(this, submits.Add))
            .AddChildContent(Field(name, content => content.AddContent(0, SliderTestContext.Part<CheckboxGroup>(g => g
                .Add(x => x.DefaultValue, ["apple"])
                .AddChildContent(SliderTestContext.Fragments(
                    SliderTestContext.Part<FieldItem>(i => i.AddChildContent(SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Value, "apple")))),
                    SliderTestContext.Part<FieldItem>(i => i.AddChildContent(SliderTestContext.Part<CheckboxRoot>(c => c.Add(x => x.Value, "banana")))))))))));
        IRenderedComponent<SliderHost> cut = Context.Render<SliderHost>(p => p.AddChildContent(Build("fruits")));

        await test.SubmitAsync(cut, _ => NativeValidity.Default);

        Assert.Single(submits);
        KeyValuePair<string, object?> fruits = Assert.Single(submits[^1].Values);
        Assert.Equal("fruits", fruits.Key);
        Assert.Equal(["apple"], Assert.IsAssignableFrom<IReadOnlyList<string>>(fruits.Value));

        cut.Render(p => p.AddChildContent(Build(null)));
        await test.SubmitAsync(cut, _ => NativeValidity.Default);

        Assert.Equal(2, submits.Count);
        Assert.Empty(submits[^1].Values);
    }

    // A Field.Root holding the given content, with its name.
    private static RenderFragment Field(string? name, RenderFragment content) => builder =>
    {
        builder.OpenComponent<FieldRoot>(0);
        builder.AddComponentParameter(1, nameof(FieldRoot.Name), name);
        builder.AddComponentParameter(2, nameof(FieldRoot.ChildContent), content);
        builder.CloseComponent();
    };

    private static RenderFragment Label(string text) =>
        SliderTestContext.Part<FieldLabel>(l => l.AddUnmatched("data-testid", "label").AddChildContent(text));

    // A Select.Root and its trigger; its popup plays no part in the label association.
    private static RenderFragment Select(string? id) => SliderTestContext.Part<SelectRoot<string>>(s =>
    {
        if (id is not null)
        {
            s.Add(x => x.Id, id);
        }

        s.AddChildContent(SliderTestContext.Part<SelectTrigger<string>>(t => t
            .AddUnmatched("data-testid", "trigger")
            .AddChildContent(SliderTestContext.Part<SelectValue<string>>())));
    });

    // The index of the button module attach for the checkbox with the test id, matched through the part's element (bUnit
    // prints no reference id on an element its part rendered again).
    private int TwinOf(IRenderedComponent<SliderHost> cut, string testId)
    {
        string reference = cut.FindComponents<CheckboxRoot>()
            .Single(box => box.Find("[role=checkbox]").GetAttribute("data-testid") == testId).Instance.Element!.Value.Id;
        int index = test.ButtonModule.Invocations["attach"].ToList()
            .FindLastIndex(i => i.Arguments[0] is ElementReference element && element.Id == reference);
        Assert.True(index >= 0, $"no button module attach for {testId}");
        return index;
    }
}
