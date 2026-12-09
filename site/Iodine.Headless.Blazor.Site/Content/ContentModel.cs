namespace Iodine.Headless.Blazor.Site.Content;

/// <summary>A section of the side navigation.</summary>
/// <param name="Title">The section's heading.</param>
/// <param name="Items">The pages of the section, in order.</param>
public sealed record NavSection(string Title, IReadOnlyList<NavItem> Items);

/// <summary>One page in the side navigation.</summary>
/// <param name="Title">The link text.</param>
/// <param name="Slug">The page's route, without a leading slash.</param>
public sealed record NavItem(string Title, string Slug);

/// <summary>A heading of a page, listed in its table of contents.</summary>
/// <param name="Level">2 or 3.</param>
/// <param name="Id">The heading's element id.</param>
/// <param name="Text">The heading's plain text.</param>
public sealed record PageHeading(int Level, string Id, string Text);

/// <summary>A piece of a page's body: rendered HTML, a live demo or an API table.</summary>
public abstract record PageSegment;

/// <summary>Rendered Markdown.</summary>
/// <param name="Html">The HTML.</param>
public sealed record HtmlSegment(string Html) : PageSegment;

/// <summary>A live demo with its source, from a <c>&lt;demo name="family/name"&gt;&lt;/demo&gt;</c> line.</summary>
/// <param name="Name">The demo's key without its flavour, for example <c>switch/hero</c>.</param>
public sealed record DemoSegment(string Name) : PageSegment;

/// <summary>The API reference of one part, from a <c>&lt;api part="SwitchRoot"&gt;&lt;/api&gt;</c> line.</summary>
/// <param name="Part">The part's type name.</param>
public sealed record ApiSegment(string Part) : PageSegment;

/// <summary>One page of the site.</summary>
/// <param name="Slug">The route, without a leading slash; the home page is empty.</param>
/// <param name="Title">The page title.</param>
/// <param name="Subtitle">The line under the title, if any.</param>
/// <param name="Description">The meta description and the summary in <c>llms.txt</c>.</param>
/// <param name="Markdown">The Markdown body, front matter and title removed.</param>
/// <param name="Segments">The rendered body.</param>
/// <param name="Headings">The table of contents.</param>
/// <param name="InternalLinks">The site routes the page links to, without a leading slash or anchor.</param>
/// <param name="SourcePath">The page's source file, relative to the repository root.</param>
public sealed record DocPage(
    string Slug,
    string Title,
    string? Subtitle,
    string? Description,
    string Markdown,
    IReadOnlyList<PageSegment> Segments,
    IReadOnlyList<PageHeading> Headings,
    IReadOnlyList<string> InternalLinks,
    string SourcePath);
