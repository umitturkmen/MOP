## Summary

<!-- Describe what this PR changes and why. -->

## Related Issue

<!-- Closes #123 (if applicable) -->

## Checklist

- [ ] `dotnet build Mop.slnx` succeeds with zero warnings/errors (`CA1416` clean in `Mop.Core`)
- [ ] `dotnet test --solution Mop.slnx` passes
- [ ] Localization keys updated in both `en.json` and `tr.json` (if UI text changed)
- [ ] File deletions use `PathGuard` and default to Recycle Bin (if applicable)
- [ ] System/registry tweaks include backup & 1-to-1 revert support (if applicable)
