# Contributing to Outline

Authors and reviewers follow the [RiseOn contribution process](https://github.com/riseongamestudio/upm/blob/c828f14202f77ead2ceb4c362be03f0cd00497c5/CONTRIBUTING.md).

Use the package's own reviewed immutable tooling pin and reusable workflow revision. Regenerate them through `update-tooling`; do not copy a digest from another package. Bootstrap verifies the pinned bytes before running tools.

```text
python tools/riseon.py bootstrap
python tools/riseon.py check --all --worktree --repository riseongamestudio/Outline
python tools/riseon.py check --all --ref HEAD --repository riseongamestudio/Outline
```

Stage new source files before checking. Use one affected batched Unity session and the required fresh Odin/no-Odin consumers under the current lean gate. Keep exact source/tooling/Unity identities, account-state guards and owned-process closure receipts. Hosted checks run on the final candidate SHA; do not replay green hosted jobs locally.

Membership tests and managed Editor/Android/iOS compilation do not establish image correctness, native shader/linker inclusion or device performance. Render on the supported private HiddenDesk route with a bounded timeout, retain failed runs, and inspect lossless images. Keep compile, render, native and performance results distinct. Never edit the original game project to make a package gate pass.


Reconciliation and migration: see [MIGRATION](MIGRATION.md). Keep existing owner .meta GUIDs. Do not copy regenerated Sandbox GUIDs or overwrite uncommitted Settings controls. The 2.0.0 manifest is a migration candidate; release metadata does not prove publication.
