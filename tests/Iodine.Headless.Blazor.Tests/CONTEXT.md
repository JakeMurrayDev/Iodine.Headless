# tests/Iodine.Headless.Blazor.Tests

L1: xUnit with no Blazor. The reference graph enforces the layer rule.

## Inputs

- `../../src/Iodine.Headless.Blazor` (the only library reference; never bUnit, never a Blazor test host) and the generators as an analyzer, so the project's own test state records are projected (`Rendering/TestStates.cs`, `[PartState]`) and given their `Copy` and `ShallowEquals` (`Store/TestStates.cs`, `[StoreState]`) as a consumer's would be.
- The `Test:` lines tagged `[L1]` in `docs/components/*.md` and `docs/architecture/*.md`; decision records 06 §1 and 16 rule 7.
- `docs/components/*.md` at test time, for the ownership lint (ADR 11 §5); `Lints/` finds them through `TestSupport/RepositoryRoot`, so `dotnet test` works from the repository root and from this folder.

## Job

Tests what needs no renderer: store and selectors, `MergeProps` and the merge rules, the generated projection, the id generator, event details and reasons, C# timers under `FakeTimeProvider`, and the allocation budgets (`GC.GetAllocatedBytesForCurrentThread()` around a part render, a store notification and a merge; every `*AllocationBudgetTests` class is in the `AllocationBudgets` collection, run with parallelization disabled, `TestSupport/AllocationBudgetsCollection`; issue 112). `AssemblyContractTests` pins the build-level contracts: trim and AOT metadata, `BaseUIVersion`, and that this assembly depends on neither bUnit nor a Blazor test host.

Invariant globalization (2026-12-01, audit finding F2): the globalization mode is read once per process, so a class whose code must also hold under `InvariantGlobalization` runs twice. `NumberField/NumberFieldCulturePathsTests` runs in the main run under ICU, and `NumberFieldInvariantGlobalizationTests` starts this test application again as a child process with `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` and `IODINE_TESTS_INVARIANT_CHILD=1`, filtered to that class with the in-process runner's `-class` option (an xunit.v3 application started directly runs that runner, not Microsoft.Testing.Platform). Under the marker the class first asserts that `en-US` does not exist, so a child that silently kept ICU fails; the parent asserts the child's exit code, and that its summary counts the class's `[Fact]` methods (`Total: N,`, N read by reflection), so a filter that ran nothing fails. The child is bounded at 120 s, linked to the run's cancellation, and killed with its process tree if it outlives the test. A new invariant-mode test goes into that class.

`Lints/` is the ownership lint (ADR 11 §5, `Writer` column of conventions 3.4): `WriterColumn` reads every table whose last column is `Writer` (also composite cells such as `C# (boolean); JS (`"until-found"`)`), `OwnershipRegistry.Declared` is the list of JavaScript-owned attributes by family, part (a whole word of the document heading) and attribute, and `OwnershipLint` compares them. A `JS` or `C# → JS` row without an entry fails; an entry whose row says `C#`, says something else or does not exist fails; every `[MirroredField]` property of a library `[PartState]` record must be named by an entry's `StateField`. A family with no folder under `src/Iodine.Headless.Blazor/` is skipped and counted (`The_documents_and_the_ownership_registry_agree` prints the counts), so the lint is green while no family exists. A family's pull request adds its entries to `OwnershipRegistry.Declared`.

## Outputs

- A pass or fail per test through `dotnet test --project tests/Iodine.Headless.Blazor.Tests` (Microsoft.Testing.Platform runner, set in `global.json`).
- Run by the `build-and-test` CI job on every change outside `docs/`.

## Human check

- A new test keeps Base UI's title and is shown failing with its fix reverted before it counts (ADR 06 §1).
- No `using Bunit`, no `WebApplicationFactory`; a test that needs a renderer belongs in `Tests.Components`.
- The development warnings switch is on for the whole run (`TestSupport/DevelopmentWarningsSwitch`, a module initializer). A class that turns it off runs in the non-parallel `DevelopmentWarningsOff` collection (`TestSupport/DevelopmentWarningsOffCollection`, 2026-12-03), since the switch is process-wide: `ControlledTests` turned it off in a parallel collection, and a test that wrote a warning inside that window received none (the AlertDialog handle titles, intermittently).
- An allocation budget only tightens (ADR 16 rule 7). The two projects that hold budgets build with dynamic PGO off (`<TieredPGO>false</TieredPGO>`), and a main run skips the collection's classes: `node .github/scripts/allocation-budgets.mjs` runs each of them in a process of its own (`--exclusions <project>` prints the `--filter-not-class` arguments a main run passes), because inside a full run the state earlier tests leave in the process moved some budgets' figures (ADR 16 Amendments 2026-11-11, issue 216). A budget that fails inside a plain local `dotnet test` of the whole project is re-checked with the script first.
