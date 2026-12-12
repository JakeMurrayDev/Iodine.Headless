using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless.Blazor.Rendering;

/// <summary>
/// Thread-local pooled scratch buffers shared across synchronous render passes so individual part instances allocate
/// no per-instance attribute lists or scratch builders.
/// </summary>
internal sealed class RenderWorkspace
{
    private const int MaxPoolDepth = 4;

    [ThreadStatic]
    private static RenderWorkspace? s_head;

    [ThreadStatic]
    private static int s_poolCount;

    [ThreadStatic]
    private static RenderWorkspace? s_lastMergedOwner;

    private RenderWorkspace? next;
    private AttributeList? hostWrapperAttributes;
    private List<KeyValuePair<string, object?>>? componentParameters;
    private RenderTreeBuilder? scratch;

    public AttributeList PartAttributes { get; } = new();

    public AttributeList Merged { get; } = new();

    public AttributeList HostWrapperAttributes => hostWrapperAttributes ??= new();

    public List<KeyValuePair<string, object?>> ComponentParameters => componentParameters ??= [];

    public bool HasComponentParameters => componentParameters is { Count: > 0 };

    public RenderTreeBuilder Scratch => scratch ??= new RenderTreeBuilder();

    public static AttributeList LastMerged => (s_lastMergedOwner ??= new RenderWorkspace()).Merged;

    public static RenderWorkspace Rent()
    {
        RenderWorkspace? workspace = s_head;
        if (workspace is not null)
        {
            s_head = workspace.next;
            workspace.next = null;
            s_poolCount--;
            return workspace;
        }

        return new RenderWorkspace();
    }

    public static void Return(RenderWorkspace workspace)
    {
        s_lastMergedOwner = workspace;
        workspace.PartAttributes.Clear();
        workspace.hostWrapperAttributes?.Clear();
        workspace.componentParameters?.Clear();
        if (s_poolCount < MaxPoolDepth)
        {
            workspace.next = s_head;
            s_head = workspace;
            s_poolCount++;
        }
    }
}
