namespace Iodine.Headless.Blazor.Rendering;

/// <summary>
/// Marks a component parameter whose changes are pushed to a shared store or context during <c>OnParametersSet</c>
/// and do not directly affect the owning part's own rendered DOM or state record.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class DoesNotAffectRenderAttribute : Attribute
{
}
