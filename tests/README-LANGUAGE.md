# English-first focused Windows acceptance

Build Client and LanguageQA as documented in docs/BUILD.md. Run the newly built LanguageQA executable with the absolute path to the matching Client DLL and a fresh, nonexistent local output path:

```powershell
.\LanguageQA\bin\Release\net10.0-windows\LanguageQA.exe <absolute-client-dll> <fresh-output-directory>
```

The actual existing Client assembly, CSV/XLSX parsers/writers, file compare, WPF forms, native direct SQLite and existing XLSX test suite are exercised. It uses only synthetic data, a fresh isolated preferences directory and a fresh local database, not existing user state. The four PNGs are off-screen actual WPF renderings (not browser, hardware or company network screenshots). The optional company login is opened without credentials or a connection. Retain the exit code and language-qa-result.json; run existing full standalone/optional company regression separately from a newly pinned candidate kit.
