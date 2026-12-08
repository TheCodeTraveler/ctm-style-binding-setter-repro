# Style binding setter repro

In .NET MAUI 11.0.20, a `Style` setter that is a `Binding` now overwrites a value that was written at handler specificity (`Element.SetValueFromRenderer`).
In 11.0.10 the handler value was kept, so CommunityToolkit.Maui's animations broke when a binding Style was applied mid-run.

## Run it

```
dotnet run --project src/MauiPrecedenceRepro -c Release -p:MauiVersion=11.0.20 -- --expect setter-applied
```

Use `-p:MauiVersion=11.0.10 -- --expect frame-kept` for the older behavior. The program exits 0 only if scenario 1 matches `--expect` and the plain-setter control (scenario 2) applies its value.

## Scenarios

1. A handler-specificity value (86.39), then a Style whose setter binds -66. 11.0.10 keeps 86.39 with no `PropertyChanged` (`frame-kept`). 11.0.20 applies -66 with `PropertyChanged` (`setter-applied`).
2. Control: the same Style with a plain -66. Both versions apply -66.
3. The shape of dotnet/maui#16569: a VisualState setter, then the binding Style, then the state is left.

## What the CI legs prove

Job `maui-only` (MAUI alone, no CTM):

- `control` (11.0.10): `frame-kept`.
- `bug` (11.0.20): `setter-applied`.
- Each leg checks that its restore file holds the intended `Microsoft.Maui.Controls.Core` version.

Job `ctm-theory` (CTM at `0597a8261f984c1c8c2aee690d50e06300ab19bc`, `BindingSetMidRunTests`):

- `control` (11.0.10, no fix): passes.
- `bug` (11.0.20, no fix): fails with 24 failures and `the run never saw the setter`.
- `fix` (11.0.10 and 11.0.20): passes with `patches/ctm-fix.patch` applied.

The run is green only when all legs hold.

## Links

- dotnet/maui#40327
- dotnet/maui#16569
- CTM issue: https://github.com/CommunityToolkit/Maui/issues/3531
- Latest run: https://github.com/TheCodeTraveler/ctm-style-binding-setter-repro/actions/runs/48182068938

> [!NOTE]
> Drafted by Brandon's Claude (AI) on Brandon's behalf.
