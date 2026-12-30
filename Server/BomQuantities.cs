using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
using CertDesk;
using Microsoft.VisualBasic.FileIO;

internal sealed record BomRow(BomPart Part, BomQuantity? Quantity);
internal sealed record BomQuantity(int RecordNumber, string? Quantity, string? Unit, string? Issue);
internal sealed record BomQuantityGroup(string Vendor, string Model, string Revision, string Unit,
    string? Quantity, int KnownRows, int UnknownRows);
internal sealed record BomQuantityIssue(int RecordNumber, string Vendor, string Model, string Revision,
    string? Unit, string Code);
internal sealed record BomQuantitySummary(BomQuantityGroup[] Groups, BomQuantityIssue[] Issues);

internal static class BomQuantities
{
    private static readonly string[] Required = ["부품번호", "품명", "제조사", "모델명", "구분", "리비전", "도면"];
    private static readonly HashSet<string> Allowed = new(Required.Concat(["수량", "단위"]), StringComparer.Ordinal);
    private static readonly Regex DecimalShape = new(@"\A[0-9]{1,18}(?:\.[0-9]{1,6})?\z", RegexOptions.CultureInvariant);
    private const string DecimalFormat = "0.######";

    internal static List<BomRow> Read(string text)
    {
        using var parser = new TextFieldParser(new StringReader(text.TrimStart('\uFEFF')))
        {
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        parser.SetDelimiters(",");
        var headers = parser.ReadFields() ?? [];
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < headers.Length; i++)
        {
            var header = BomExchange.NormalizeHeader(headers[i]);
            if (!Allowed.Contains(header) || !map.TryAdd(header, i))
                throw new FormatException("BOM에 중복되거나 지원하지 않는 열이 있습니다.");
        }
        if (!Required.All(map.ContainsKey))
            throw new FormatException("필수 CSV 열: 부품번호, 품명, 제조사, 모델명, 구분, 리비전, 도면");

        bool hasQuantity = map.ContainsKey("수량");
        bool extended = hasQuantity || map.ContainsKey("단위");
        var rows = new List<BomRow>();
        var seen = new HashSet<BomPart>();
        int record = 0;long canonical=BomImportLimits.CanonicalHeaderBudget;
        while (!parser.EndOfData)
        {
            var cells = parser.ReadFields() ?? [];
            if (++record > BomImportLimits.MaxRows)
                throw new FormatException($"BOM 데이터는 최대 {BomImportLimits.Format(BomImportLimits.MaxRows)}행입니다.");
            if (cells.Length != headers.Length || cells.Any(value => value.Length > BomImportLimits.MaxCellChars))
                throw new FormatException("각 BOM 행에는 헤더와 같은 수의 열이 필요하며 값은 1,000자 이하여야 합니다.");

            string Field(string header) => map.TryGetValue(header, out var column) ? cells[column].Trim() : "";
            var part = new BomPart(Field("부품번호"), Field("품명"), Field("제조사"), Field("모델명"),
                BomExchange.NormalizeKind(Field("구분")), Field("리비전"), Field("도면"));
            if (part.Number.Length == 0 || part.Name.Length == 0 || part.Kind is not ("구매품" or "제작품"))
                throw new FormatException("부품번호, 품명, 구분(구매품 또는 제작품)을 확인하세요.");

            var qty=extended?Normalize(record,Field("수량"),Field("단위"),hasQuantity):null;
            canonical+=BomImportLimits.CanonicalRowChars(new[]{part.Number,part.Name,part.Vendor,part.Model,part.Kind,part.Revision,part.Drawing,qty?.Quantity,qty?.Unit});
            if(!BomImportLimits.Fits(canonical))throw new FormatException($"BOM 텍스트는 최대 {BomImportLimits.Format(BomImportLimits.MaxTextChars)}자입니다.");
            if(extended||seen.Add(part))rows.Add(new(part,qty));
        }

        if (rows.Count == 0) throw new FormatException("부품 행을 한 개 이상 넣으세요.");
        return rows;
    }

    private static BomQuantity Normalize(int record, string quantity, string unit, bool hasQuantity)
    {
        string? validUnit = unit.Length is > 0 and <= 32 && !unit.Any(char.IsControl) ? unit : null;
        if (!hasQuantity) return new(record, null, validUnit, "quantity-column-absent");
        if (quantity.Length == 0) return new(record, null, validUnit, "quantity-cell-blank");
        if (!DecimalShape.IsMatch(quantity) || !decimal.TryParse(quantity, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var number))
            return new(record, null, validUnit, "quantity-invalid");
        if (validUnit == null) return new(record, null, null, "unit-required");
        return new(record, number.ToString(DecimalFormat, CultureInfo.InvariantCulture), validUnit, null);
    }

    // This additive table preserves the schema and response of the original parts endpoint.
    internal static void EnsureTable(Db db) =>
        db.Exec("""
            CREATE TABLE IF NOT EXISTS bom_quantities (
                part_id TEXT PRIMARY KEY REFERENCES parts(id) ON DELETE CASCADE,
                record_number INTEGER NOT NULL,
                quantity TEXT,
                unit TEXT,
                issue TEXT
            )
            """);

    internal static void Store(Db db, string partId, BomQuantity row) =>
        db.Exec("""
            INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue)
            VALUES (?,?,NULLIF(?,''),NULLIF(?,''),NULLIF(?,''))
            """, partId, row.RecordNumber, row.Quantity ?? "", row.Unit ?? "", row.Issue ?? "");

    internal static BomQuantitySummary Load(Db db, string projectId)
    {
        var rows = db.Query("""
            SELECT q.record_number,p.vendor,p.model,p.revision,q.unit,q.quantity,q.issue
            FROM parts p JOIN bom_quantities q ON q.part_id=p.id
            WHERE p.project_id=? ORDER BY q.record_number
            """, row => new StoredRow((int)row.Integer(0), row.Text(1), row.Text(2), row.Text(3),
                row.Text(4), row.Text(5), row.Text(6)), projectId);

        var groups = rows.Where(row => row.HasIdentity && row.Unit.Length != 0)
            .GroupBy(row => (row.Vendor, row.Model, row.Revision, row.Unit))
            .OrderBy(group => group.Key.Vendor, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Model, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Revision, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Unit, StringComparer.Ordinal)
            .Select(group =>
            {
                var known = group.Where(row => row.Quantity.Length != 0).ToArray();
                var sum = known.Length == 0 ? null : known.Sum(row => decimal.Parse(row.Quantity,
                    CultureInfo.InvariantCulture)).ToString(DecimalFormat, CultureInfo.InvariantCulture);
                return new BomQuantityGroup(group.Key.Vendor, group.Key.Model, group.Key.Revision,
                    group.Key.Unit, sum, known.Length, group.Count() - known.Length);
            }).ToArray();

        var issues = rows.Where(row => row.Issue.Length != 0 || !row.HasIdentity)
            .Select(row => new BomQuantityIssue(row.RecordNumber, row.Vendor, row.Model, row.Revision,
                row.Unit.Length == 0 ? null : row.Unit, row.Issue.Length == 0 ? "identity-incomplete" : row.Issue))
            .ToArray();
        return new(groups, issues);
    }

    private sealed record StoredRow(int RecordNumber, string Vendor, string Model, string Revision,
        string Unit, string Quantity, string Issue)
    {
        internal bool HasIdentity => Vendor.Length != 0 && Model.Length != 0 && Revision.Length != 0;
    }
}
