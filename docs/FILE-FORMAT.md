# BOM file format (CSV and XLSX)

BOMDesk accepts either English or Korean headers, independent of display language. Headers may be reordered. Use exactly one header per field; mixed-language duplicates, unknown columns, ambiguous worksheets, unsupported macros, external links and formulas in imported fields remain rejected. The seven required columns may be extended with Quantity and Unit (either or both may be present, with missing values handled as before).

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

Start with [example-bom-en.csv](../samples/example-bom-en.csv), a fictional three-row fixture. In Excel, save identifiers such as 000101 and 1234567890123456 as text. Use XLSX rather than opening CSV in Excel if automatic number or formula interpretation could change the input. BOMDesk keeps existing safe file, cell, row, and XML constraints: 10,000 rows, 1,000 characters per cell, 4 million canonical CSV characters plus the existing raw file budgets. Export refuses to overwrite a file. This change does not alter valuation, quantity normalization, authorization or database structure.
