# Verification

Previous isolated Windows tests on synthetic data established direct-local operation, 1k/5k/10k BOM handling, immutable revisions, concurrent-save protection, safe file limits, exact-value exports, backup/restore, language/theme combinations and explicitly configured loopback TLS. They are not a verification of every future build.

LanguageQA exercises actual language preferences, file aliases, author footer, direct local DB and WPF UI. See [test instructions](../tests/README-LANGUAGE.md). A fresh package must have its own verified digest before running package-bound tests. No real company deployment, live credentials or signed installer are claimed.

## Revision workspace update — Debug validation

The latest private Windows x64 Debug build completed 72 targeted checks for omitted optional columns versus blank cells across CSV/XLSX, both directions and both locales, plus 54 revised workspace checks, 60 retained UI checks, four explicit-theme preference checks and four restart checks (194 total) on fictional data. Separate CSV and XLSX exports matched across 243 cells. The updated UI screenshots are from that actual build. A new public Release binary must be built and verified separately; these results do not certify an older download, a company deployment, network service, CAD integration or a new backup/restore run.
