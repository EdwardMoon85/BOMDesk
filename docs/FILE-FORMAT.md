# BOM file format (CSV and XLSX)

BOMDesk accepts either English or Korean headers, independent of display language. Headers may be reordered. Use exactly one header per field; mixed-language duplicates, unknown columns, ambiguous worksheets, unsupported macros, external links and formulas in imported fields remain rejected. The seven required columns may be extended with Quantity and Unit (either or both may be present, with missing values handled as before).

Use UTF-8 CSV (with or without a UTF-8 BOM) or macro-free XLSX. Invalid UTF-8 CSV is rejected rather than silently replacing text. Formula-valued cells in the detected XLSX BOM header row are rejected, including optional or duplicate headers; use literal text for headers and imported values. Decorative rows above the detected header are not themselves treated as the BOM header.

| English export header | Existing Korean header |
| --- | --- |
| Part number | 부품번호 |
| Part name | 품명 |
| Manufacturer | 제조사 |
| Model | 모델명 |
| Type | 구분 |
| Revision | 리비전 |
| Drawing | 도면 |
| Quantity | 수량 |
| Unit | 단위 |

English headers are case-insensitive. Common explicit aliases include Part no., Name, Maker, Model name, Part type, Part rev., Drawing ref. and Qty. The app continues to use the existing canonical Korean schema internally. For Type, `Buy` (Purchased/Bought) maps to 구매품; `Fab` (Manufactured/Mfg/Make/Made) maps to 제작품. Unknown types are rejected; no new storage type is inferred. Export uses compact `Buy` and `Fab` to preserve the existing character budget. In Korean UI mode, export keeps the original Korean headers and values. Other cells, including part name, manufacturer, model, drawing, units and revision text, are never translated. Both formats reimport into the same canonical data.

**Repeated rows:** for compatibility, files containing only the seven required columns collapse identical repeated rows. Include the Quantity or Unit column (blank values are accepted) to retain each occurrence. Duplicate part numbers with different row data remain separate.

**BOM exchange is not a database backup.** CSV and XLSX exports carry the nine canonical BOM fields; they do not carry revision history or reasons, local evidence/notes, drawing-link metadata, or the original invalid quantity diagnostics. An invalid imported quantity is unavailable, and its exported value can be blank. Retain the original source file if you need to inspect the invalid input values. Use a verified database backup for saved revision and metadata history, and keep original drawing files separately.

Start with [example-bom-en.csv](../samples/example-bom-en.csv), a fictional three-row fixture. In Excel, save identifiers such as 000101 and 1234567890123456 as text. Use XLSX rather than opening CSV in Excel if automatic number or formula interpretation could change the input. BOMDesk keeps existing safe file, cell, row, and XML constraints: 10,000 rows, 1,000 characters per cell, 4 million canonical CSV characters plus the existing raw file budgets. Export refuses to overwrite a file. This change does not alter valuation, quantity normalization, authorization or database structure.
