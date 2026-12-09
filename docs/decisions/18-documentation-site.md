# ADR 18 — Documentation site

| | |
|---|---|
| Status | accepted (2026-12-09) |
| Project | Iodine.Headless.Blazor |
| Decides | whether the package has a documentation website, what it covers, where its content comes from, how its pages and demos are written and rendered, its visual identity, where it is hosted and when it deploys, and how CI checks it |
| Affects | no requirement IDs; amends ADR 09 (a `site/` folder beside `src/`, `tests/` and `samples/`) and ADR 11 (the site's checks and its deploy workflow) by dated amendments |

## Context

The package reached nuget.org readiness on 2026-12-09 (`v1.0.0-rc.1`, ADR 10 Amendments 2026-12-09) with a package README and the Base UI translation guide (`docs/guides/base-ui-to-iodine.md`), but no website. Consumers coming from Base UI expect its documentation's shape: an overview, a handbook, one page per component with live demos and API tables.

Base UI's documentation is in the pinned checkout (`reference/base-ui/docs`, tag `v1.9.0`) under the repository's MIT licence: 84 MDX pages (overview, handbook, 39 component pages, utilities), and 265 demos, 138 in CSS Modules and 127 in Tailwind, switchable per demo. Its typefaces (Die Grotesk A and B, Paper Mono, `docs/public/fonts`) are commercial and licensed to MUI, not covered by MIT. Its logos are MUI's marks. ADR 17 and the trademark finding of ADR 08 Amendments 2026-12-09 rest on the port being visibly unofficial.

The sample application (`samples/`, ADR 09 Amendments 2026-10-22) is the user's tool for trying families by hand in both render modes; it is not documentation.

The repository is public, so GitHub Pages hosts a static site at no cost. A static host can serve Blazor WebAssembly but not Blazor Server.

## Decision

1. **A documentation site, modelled on Base UI's, with Iodine's own identity (chosen by the user 2026-12-09).** The site takes Base UI's information architecture and adapts its text and demos under MIT, with attribution on every page and in the site's notices. It does not reuse Base UI's typefaces, logos or overall look: no page may pass for base-ui.com, and every page carries the unofficial notice. The samples are not used by the site and stay as they are.
2. **Full parity (chosen by the user 2026-12-09).** Every Base UI page that applies to the port: the overview (quick start, accessibility, releases, about), the handbook (styling, animation, composition, customization, forms; TypeScript becomes a C# page), the 38 families, and the utilities (`DirectionProvider`, `CspProvider`, `RenderElement<TState>` for `useRender`, `MergeProps`). Pages that concern MUI rather than the library (careers, community) are dropped. The translation guide becomes a page of the site and stays the package's copy.
3. **Markdown pages with Razor demos (chosen by the user 2026-12-09).** Each page is a Markdown file translated from Base UI's MDX. A build step (Markdig) turns it into the page's HTML; a demo placeholder in the Markdown mounts a Razor demo component by name. API tables are generated from the library's XML documentation, never written by hand. The same Markdown produces `llms.txt` and `llms-full.txt` at the site root.
4. **Both demo flavours (chosen by the user 2026-12-09; the CSS flavour's mechanism amended 2026-12-09, see Amendments).** Every demo exists in plain CSS (for Base UI's CSS Modules) and in Tailwind, with a switcher as in Base UI. The CSS flavour is a global stylesheet per family with class names prefixed by the family (`.Popover-Popup`), not Blazor CSS isolation.
5. **Static HTML with WebAssembly islands (chosen by the user 2026-12-09).** The site is a Blazor Web App whose pages render with static server-side rendering; only the live demos are `InteractiveWebAssembly` islands. A build-time export runs the app and writes every route as an HTML file, so pages load without the .NET runtime, and search engines and agents read their full text. The export is what is deployed.
6. **The iodine palette, light and dark (chosen by the user 2026-12-09; gradients, motion and the squircle added 2026-12-09, see Amendments).** The brand colours are iodine's: purplish-black, grey, and the violet of its vapour. The site follows the system's colour scheme with a manual toggle. Dark: background `#16121c`, surface `#201a29`, border `#362d42`, text `#e6e3ea`, muted `#9a93a5`, accent `#a77bdc`. Light: background `#faf9fb`, surface `#f2f0f5`, border `#dcd7e2`, text `#1c1623`, muted `#6b6377`, accent `#4b2a6e`. Text is set in Geist and code in Geist Mono (SIL Open Font Licence), self-hosted. The logo is the project's own element tile ("I", 53), a squircle filled with the vapour gradient (amended 2026-12-09, see Amendments).
7. **Deployed to GitHub Pages on release tags (chosen by the user 2026-12-09).** A pushed `v*` tag builds the site from that tag and deploys it; a manual run deploys docs-only fixes. The site documents the package on nuget.org. It is served at `https://jakemurraydev.github.io/Iodine.Headless.Blazor/`, so the export writes every link under that base path.
8. **CI builds, exports and smoke-tests the site (chosen by the user 2026-12-09).** A pull request that touches `site/`, `src/` or `docs/guides/` builds the site and runs the export, which fails on a route that does not render, an internal link that resolves to no page, a demo placeholder that names no component, and an API table that names a part the library does not declare (the tables are read from the library itself, so their parameters cannot fall out of date). One Playwright spec loads every page, checks that the demos become interactive in both flavours, and checks the theme switch (amended 2026-12-09, see Amendments).
9. **Layout (settled with the decisions above).** `site/Iodine.Headless.Blazor.Site` is the host (pages, layout, Markdown pipeline, export); `site/Iodine.Headless.Blazor.Site.Client` holds the demos, WebAssembly-capable; `site/content/` holds the Markdown. Neither project is packed. `site/CONTEXT.md` is the folder's contract.

## Consequences

* About 80 pages and 265 demos are translated from Base UI's; the first version is built in phases (the shell, the pipeline and a pilot of pages first, then the rest), each phase reviewed by the user.
* A public API change that alters a documented parameter fails the site's check until its page is updated.
* A re-pin (ADR 15) re-translates the pages and demos whose Base UI sources changed; the triage note lists them.
* The site documents WebAssembly behaviour live; Server behaviour is described, with the relaxation table of ADR 01, not demonstrated.

## Alternatives considered

* A shared demos library with the samples, or reusing the samples' demos: rejected by the user; the samples are personal testing tools.
* Components first, or a pilot only: rejected for full parity at launch.
* Hand-written Razor pages, or Markdown rendered in the browser: rejected for the cost of prose in markup, hand-kept API tables, a larger download and nothing for search engines before the runtime loads.
* A single styling flavour (scoped CSS or Tailwind only): rejected for parity with Base UI.
* A whole-site WebAssembly app, with or without prerendered snapshots: rejected because every visitor would download the runtime before anything is interactive.
* Dark only, or light by default: rejected for following the system's choice.
* Deploying every push to `main`, or a versioned site with `/next/`: rejected so the site matches the published package without a version switcher.
* Build-only checks, or a Playwright check of every demo: rejected for missed breakage on one side and a long, flaky job on the other.

## Amendments

**2026-12-09, the CSS flavour and the site's checks, as built (phase 1, the shell and the pilot pages).** Decision 4 said scoped CSS through Blazor CSS isolation. Isolation scopes a rule to the elements of the component's own markup: the elements a part renders are outside it, and a popup that a portal moves to the `<body>` is outside the component altogether, so an isolated stylesheet cannot style a popover. The CSS flavour is therefore one global stylesheet per demo or per family (`site/Iodine.Headless.Blazor.Site.Client/Demos/<Family>/**/*.css`, concatenated into one `demos.css` at build), with class names prefixed by the family. Its dark styles sit under `[data-theme='dark']`, the attribute the site's theme switch sets, because the switch overrides the system's choice (decision 6). The Styling handbook page tells consumers the same. Decision 8's API-table check became "names a part the library does not declare": the tables are generated by reflection over the library's `[Parameter]` properties and its XML documentation, so a renamed parameter changes the table rather than breaking it. The smoke spec (`site/tests/smoke.spec.ts`) visits every page `llms.txt` lists. The `site` job runs for a change under `site/`, `src/Iodine.Headless.Blazor/` or `docs/guides/`, or to the files that pin the toolchain and the packages (`Directory.*.props`, `global.json`, `package.json`, `package-lock.json`); `site/` is inert for L4. The `github-pages` environment allows deployments from `main` and from `v*` tags.

**2026-12-09, a look of its own: gradients, motion and the squircle (asked by the user the same day).** The pilot looked too close to Base UI's documentation, whose demos are black-and-white with square corners. Decision 6 gains: a vapour gradient, purplish-black through violet to orchid (`--iod-vapour-1..3`: light `#4b2a6e`, `#8b5cc9`, `#c05ac2`; dark `#6b3fa6`, `#a77bdc`, `#e39be3`), used for the logo, page titles, the current navigation item, the header's hairline, the demo frame's border and the active flavour; squircle corners (`corner-shape: squircle` where the browser has it, plain rounded corners elsewhere) on the logo, the demo frame and stage, code blocks and controls; motion on spring and expo-out easings (a vapour haze drifting behind each page, pages rising in, a shimmer along the header's hairline, a theme change revealed as a circle growing from the toggle through view transitions), all of it stopped under `prefers-reduced-motion`. The demos keep what Base UI's show but not their look: the iodine palette (a Tailwind theme with `iodine`, `orchid` and `ink` scales and an `ease-spring` easing, and the same values in the CSS flavour), a gradient-filled switch track with a thumb that springs and stretches, a gradient-edged trigger, and a frosted popup that springs open and blurs away. The demo stage is the site's surface with a dotted field, not Base UI's white or black.
