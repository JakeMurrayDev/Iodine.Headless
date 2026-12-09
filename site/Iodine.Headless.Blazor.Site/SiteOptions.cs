namespace Iodine.Headless.Blazor.Site;

/// <summary>The site's addresses.</summary>
/// <param name="SiteUrl">The site's public address, ending in a slash; canonical links and <c>llms.txt</c> use it.</param>
/// <param name="HubUrl">The Iodine hub the logo links to, or <see langword="null"/> while there is none (the logo links home).</param>
public sealed record SiteOptions(string SiteUrl, string? HubUrl);
