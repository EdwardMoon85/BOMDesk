# Verification

Previous isolated Windows tests on synthetic data established direct-local operation, 1k/5k/10k BOM handling, immutable revisions, concurrent-save protection, safe file limits, exact-value exports, backup/restore, language/theme combinations and explicitly configured loopback TLS. They are not a verification of every future build.

LanguageQA exercises actual language preferences, file aliases, author footer, direct local DB and WPF UI. See [test instructions](../tests/README-LANGUAGE.md). A fresh package must have its own verified digest before running package-bound tests. No real company deployment, live credentials or signed installer are claimed.
