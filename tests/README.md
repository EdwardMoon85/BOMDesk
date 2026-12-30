# Development tests

Use a NEW disposable Windows development workspace, the exact reviewed candidate payload, .NET 10 SDK and Python 3 with installed openpyxl/cryptography/Pillow. Never point tests at an existing user's settings, BOM database, company endpoint or real access key.

- Build the app and the new `LanguageQA` project as described in [BUILD.md](../docs/BUILD.md).
- For targeted language/author/file-format tests, use the actual newly built Client DLL and a new isolated output directory. See [README-LANGUAGE.md](README-LANGUAGE.md).
- For the full standalone candidate and optional server acceptance, see [README-STANDALONE.md](README-STANDALONE.md) and [README-COMPANY.md](README-COMPANY.md). The current source's binary must be newly built and pinned before using any payload-bound driver. Historical packages retain their own test scripts.
- Scope: all file exchange tests retain exact BOM identities, quantities, revisions, privileges and data atomicity. English/KO export changes alter only header and the reversible type representation; every remaining data value is unchanged.

Keep synthetic outputs, private payloads, real DBs, access keys/certificates, screenshots and logs out of Git.
