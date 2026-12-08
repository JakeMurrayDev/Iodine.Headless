# samples

The sample application: a Blazor Web App with one page per ported family, in both render modes, for trying a milestone's families by hand. Decision record 09 (Amendments 2026-10-22) is the contract; this file says how it is built.

## Inputs

- `../src/Iodine.Headless.Blazor`, by project reference; the application registers it with `AddIodineHeadlessBlazor()` in both hosts, as `tests/Iodine.Headless.Blazor.Fixtures*` does.
- The Base UI documentation's Tailwind hero demos in the pinned checkout: `reference/base-ui/docs/src/app/(docs)/react/components/<family>/demos/hero/tailwind/index.tsx`, and the documentation's Tailwind theme and theme tokens in `reference/base-ui/docs/src/css/index.css`.
- The root `node_modules` (`npm ci`): the Tailwind CLI the client project's build runs, the way the library's build runs esbuild.
- `docs/components/<family>.md` and the XML documentation of the parts, for the parameter names the markup is translated to.

## Job

- `Iodine.Headless.Blazor.Demo/` (the host): `Components/Pages/DemoPage.razor` is the one route, `/{mode}/{family}`; the page is static (the navigation) and the family's demo is an interactive island with `InteractiveServerRenderMode(prerender: true)` or `InteractiveWebAssemblyRenderMode(prerender: true)` built from the segment, as `tests/Iodine.Headless.Blazor.Fixtures` resolves its mode but with prerendering on. `Components/Pages/Home.razor` lists every family with both links. `wwwroot/app.css` holds the documentation's theme tokens and the chrome around the demos, in the `components` layer so it never overrides a demo's utility class. Enhanced navigation is off, so every link is a full page load and a mode always starts from scratch.
- `Iodine.Headless.Blazor.Demo.Client/` (the pages): `DemoCatalog.cs` is the list the host and the home page read; `Demos/<Family>Demo.razor` is one family's page; `Styles/tailwind.css` is the Tailwind input; `Demos/DemoFrame.razor` is the frame they share (heading, mode badge, the hero demo in the documentation's demo box, an optional "Try it" block of variants); `ModeBadge.razor` shows the mode the address asked for and the one the page runs in (`RendererInfo`).
- A page is the hero demo's markup translated to the port's parts (`Meter.Root` becomes `MeterRoot`, `className` becomes `class`, `data-*` attributes stay), with the demo's Tailwind classes unchanged; a class string a page repeats is a `const` in its `@code`. `Styles/tailwind.css` (client project) is the Tailwind input: the documentation's theme and the preflight over Tailwind's defaults, scanning `Demos/` only. The client project's build runs the Tailwind CLI on it and writes `wwwroot/tailwind.css` (ignored by git). Anything the documentation's demo does not have (the "Try it" controls) uses the same utilities or the small chrome classes of `app.css`.
- To add a family when its milestone lands: copy the Tailwind hero demo, add `Demos/<Family>Demo.razor`, add a `DemoEntry` to `DemoCatalog`, add a "Try it" block only if the family has behaviour worth trying by hand.

## Outputs

- A running site, `dotnet run --project samples/Iodine.Headless.Blazor.Demo` (`http://localhost:5290`). Nothing is packed or published: both projects have `IsPackable` false.
- A build in CI: `build-and-test` runs one `dotnet build` of the host and nothing else from this folder (`.github/CONTEXT.md`); the Tailwind step needs the root `node_modules`, which that job installs before any build.

## Human check

- Every family of every milestone that has closed has a page, in both modes, and each page works in both: the hero demo does what the documentation's does, and a variant that needs interaction (a trigger, an image load, a button's states) responds on Server and on WebAssembly.
- The badge under each title reads `interactive` once the page loads; a page that stays `prerendered` has a mode that did not start.
- No file here references the specification (decision numbers, requirement IDs) in text a user reads in the app, and nothing under `src/` references this folder.
- A defect a page reveals stays visible on its page and is reported with a reproduction; the page is not changed to hide it.
