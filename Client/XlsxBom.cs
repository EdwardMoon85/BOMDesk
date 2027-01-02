using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace CertDesk.Client;

internal static class XlsxBom
{
    internal const int MaxFileBytes=BomImportLimits.MaxXlsxFileBytes;
    const int MaxPartBytes=BomImportLimits.MaxXlsxPartBytes, MaxExpandedBytes=BomImportLimits.MaxXlsxExpandedBytes;
    const int MaxWorksheetRow=1_048_576;
    static readonly XNamespace P="http://schemas.openxmlformats.org/package/2006/relationships";
    static readonly XNamespace T="http://schemas.openxmlformats.org/package/2006/content-types";
    const string OfficeR="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    const string StrictR="http://purl.oclc.org/ooxml/officeDocument/relationships";
    const string SheetNs="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    const string StrictSheetNs="http://purl.oclc.org/ooxml/spreadsheetml/main";
    const string BookType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";
    static readonly string[] Headers=["부품번호","품명","제조사","모델명","구분","리비전","도면"];
    static readonly string[] QuantityHeaders=["수량","단위"];
    static readonly Regex EscapedLiteral=new("_x005[Ff]_x[0-9A-Fa-f]{4}_",RegexOptions.CultureInvariant);

    internal static string Read(Stream input) => Read(input, includeQuantity: false);
    internal static string ReadForImport(Stream input) => Read(input, includeQuantity: true);

    private static string Read(Stream input, bool includeQuantity)
    {
        if(!input.CanRead||!input.CanSeek) throw Bad("읽을 수 없는 XLSX입니다.");
        if(input.Length>MaxFileBytes) throw Bad("XLSX는 16 MB 이하로 나눠 주세요.");
        try
        {
            using var zip=new ZipArchive(input,ZipArchiveMode.Read,leaveOpen:true);
            var entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            if(zip.Entries.Count>512) throw Bad("XLSX 내부 파일 수가 너무 많습니다.");
            long expanded=0;
            foreach(var e in zip.Entries)
            {
                if(e.FullName.EndsWith("/",StringComparison.Ordinal)) continue;
                if(!entries.TryAdd(e.FullName,e)) throw Bad("XLSX 내부 파일 경로가 중복됩니다.");
                if(e.Name.Equals("vbaProject.bin",StringComparison.OrdinalIgnoreCase)) throw Bad("매크로가 없는 XLSX만 지원합니다.");
                if(e.Length>MaxExpandedBytes-expanded) throw Bad("XLSX 압축 해제 크기가 제한을 넘습니다.");
                expanded+=e.Length;
            }
            XElement XmlPart(string path)
            {
                if(!entries.TryGetValue(path,out var e)) throw Bad("XLSX에 필요한 XML이 없습니다.");
                if(e.Length>MaxPartBytes) throw Bad("XLSX의 개별 XML 크기가 제한을 넘습니다.");
                XmlReaderSettings ReaderSettings()=>new(){DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,
                    MaxCharactersInDocument=MaxPartBytes,IgnoreComments=true,IgnoreProcessingInstructions=true};
                // A byte budget alone does not limit millions of short XML nodes or deep nesting.
                using(var scan=e.Open())using(var pre=XmlReader.Create(scan,ReaderSettings())){
                    int elements=0;while(pre.Read()){
                        if(pre.Depth>BomImportLimits.MaxXmlDepth||(pre.NodeType==XmlNodeType.Element&&++elements>BomImportLimits.MaxXmlElements))
                            throw Bad("XLSX XML 구조가 안전한 범위를 초과합니다.");
                    }
                }
                using var stream=e.Open();
                using var xml=XmlReader.Create(stream,ReaderSettings());
                return XDocument.Load(xml,LoadOptions.PreserveWhitespace).Root??throw Bad("빈 XLSX XML입니다.");
            }

            var types=XmlPart("[Content_Types].xml");
            if(types.Name!=T+"Types")throw Bad("XLSX 콘텐츠 형식이 올바르지 않습니다.");
            if(types.Elements().Any(e=>((string?)e.Attribute("ContentType"))?.Contains("macroEnabled",StringComparison.OrdinalIgnoreCase)==true))
                throw Bad("매크로가 없는 XLSX만 지원합니다.");
            var package=Relations(XmlPart("_rels/.rels"));
            var bookLink=Single(package,"officeDocument",required:true)!;
            string bookPath=Resolve("",bookLink);
            if(!types.Elements(T+"Override").Any(e=>(string?)e.Attribute("PartName")=="/"+bookPath &&
                (string?)e.Attribute("ContentType")==BookType))throw Bad("일반 XLSX 통합 문서만 지원합니다.");
            var book=XmlPart(bookPath);
            var ns=SpreadsheetNamespace(book,"workbook");
            var slash=bookPath.LastIndexOf('/');
            var relPath=bookPath[..(slash+1)]+"_rels/"+bookPath[(slash+1)..]+".rels";
            var rels=Relations(XmlPart(relPath));
            var ss=Single(rels,"sharedStrings",required:false);
            string[] shared=[];
            if(ss!=null)
            {
                var strings=XmlPart(Resolve(bookPath,ss));
                var ssNs=SpreadsheetNamespace(strings,"sst");
                shared=strings.Elements(ssNs+"si").Select(s=>Rich(s,ssNs)).ToArray();
            }

            var visible=book.Element(ns+"sheets")?.Elements(ns+"sheet")
                .Where(s=>(string?)s.Attribute("state") is null or "visible").ToArray()??[];
            if(visible.Length>24)throw Bad("표시된 시트가 24개 이하인 XLSX를 사용하세요.");
            string? found=null;
            foreach(var s in visible)
            {
                string? id=(string?)s.Attribute(XName.Get("id",OfficeR))??(string?)s.Attribute(XName.Get("id",StrictR));
                if(id==null||!rels.TryGetValue(id,out var link))throw Bad("XLSX 시트 연결이 올바르지 않습니다.");
                if(!Kind(link,"worksheet"))continue;
                var sheet=XmlPart(Resolve(bookPath,link));
                var sheetNs=SpreadsheetNamespace(sheet,"worksheet");
                string? csv=ConvertSheet(sheet,sheetNs,shared,includeQuantity);
                if(csv==null)continue;
                if(found!=null)throw Bad("여러 시트에 BOM 표가 있습니다. BOM 시트 하나만 남겨 주세요.");
                found=csv;
            }
            return found??throw Bad("BOM 헤더 없음: 부품번호, 품명, 제조사, 모델명, 구분, 리비전, 도면.");
        }
        catch(XmlException ex){throw Bad("XLSX XML이 잘못되었거나 제한을 넘습니다.",ex);}
        catch(NotSupportedException ex){throw Bad("지원하지 않는 XLSX 압축 형식입니다.",ex);}
    }

    static string? ConvertSheet(XElement sheet,XNamespace ns,string[] shared,bool includeQuantity)
    {
        var allRows=sheet.Element(ns+"sheetData")?.Elements(ns+"row");
        if(allRows==null)return null;
        int[]? columns=null; StringBuilder? csv=null; int index=0,count=0,previousRow=0;
        foreach(var row in allRows)
        {
            if(++index>BomImportLimits.MaxPhysicalRows)throw Bad("BOM 시트의 전체 행이 너무 많습니다.");
            // Explicit coordinates identify the same physical row; never combine
            // cells addressed to different rows or silently reuse an earlier row.
            int? rowNumber=null;
            if((string?)row.Attribute("r") is string declared){
                if(!int.TryParse(declared,NumberStyles.Integer,CultureInfo.InvariantCulture,out int parsed)||
                    parsed<1||parsed>MaxWorksheetRow)throw CoordinateBad("XLSX 행 주소가 잘못됐습니다.");
                rowNumber=parsed;
            }
            var cells=Cells(row,ns,ref rowNumber);
            int currentRow=rowNumber??previousRow+1;
            if(currentRow<=previousRow||currentRow>MaxWorksheetRow)
                throw CoordinateBad("XLSX 행 주소가 중복되거나 순서 또는 범위를 벗어납니다.");
            previousRow=currentRow;
            var rowLabel=currentRow.ToString(CultureInfo.InvariantCulture);
            if(columns==null)
            {
                if(index>25)return null;
                var headings=cells.Where(kv=>!kv.Value.Elements(ns+"f").Any())
                    .Select(kv=>(kv.Key,Text(kv.Value,ns,shared,rowLabel,false,header:true)))
                    .Where(kv=>kv.Item2.Length>0)
                    .ToLookup(kv=>BomExchange.NormalizeHeader(kv.Item2),kv=>kv.Key,StringComparer.Ordinal);
                if(!Headers.All(h=>headings.Contains(h)))continue;
                // A detected BOM header must not silently omit a formula-valued optional or duplicate column.
                if(cells.Values.Any(c=>c.Elements(ns+"f").Any())){
                    var error=Bad($"BOM {rowLabel}행 헤더에 수식이 있습니다. 값으로 붙여넣고 다시 시도하세요.");
                    throw includeQuantity ? BomFileIntake.Tag(error,BomFileIntake.Issue.FormulaHeader) : error;
                }
                if(Headers.Any(h=>headings[h].Count()!=1))throw Bad("BOM 헤더가 중복됩니다.");
                var optional=includeQuantity ? QuantityHeaders.Where(headings.Contains).ToArray() : [];
                if(includeQuantity && (optional.Any(h=>headings[h].Count()!=1) ||
                    headings.Any(h=>!Headers.Contains(h.Key) && !QuantityHeaders.Contains(h.Key))))
                    throw Bad("BOM에 중복되거나 지원하지 않는 열이 있습니다.");
                var outputHeaders=Headers.Concat(optional).ToArray();
                columns=outputHeaders.Select(h=>headings[h].Single()).ToArray();
                csv=new StringBuilder(string.Join(",",outputHeaders)+"\n");
                continue;
            }
            var values=columns.Select((column,field)=>{
                if(!cells.TryGetValue(column,out var cell)) return "";
                var value=Text(cell,ns,shared,rowLabel,field is 0 or 3 or 5).Trim();
                if(field>=Headers.Length && value.Length>0 &&
                    (string?)cell.Attribute("t") is null or "n" &&
                    (string?)cell.Attribute("s") is not (null or "0"))
                    throw Bad($"BOM {rowLabel}행의 수량·단위는 서식을 제거하거나 텍스트로 입력하세요.");
                return value;
            }).ToArray();
            if(values.All(v=>v.Length==0))continue;
            if(++count>BomImportLimits.MaxRows)throw Bad($"BOM 데이터는 최대 {BomImportLimits.Format(BomImportLimits.MaxRows)}행입니다.");
            if(values.Any(v=>v.Length>BomImportLimits.MaxCellChars||v.Contains('\0')))throw Bad($"BOM {rowLabel}행에 너무 길거나 잘못된 값이 있습니다.");
            values[4]=BomExchange.NormalizeKind(values[4]);
            if(values[0].Length==0||values[1].Length==0||values[4] is not ("구매품" or "제작품"))
                throw Bad($"BOM {rowLabel}행의 부품번호, 품명, 구분(구매품/제작품)을 확인하세요.");
            csv!.Append(string.Join(",",values.Select(Escape))).Append('\n');
            if(csv.Length>BomImportLimits.MaxTextChars)
                throw Bad($"BOM 텍스트는 최대 {BomImportLimits.Format(BomImportLimits.MaxTextChars)}자입니다. XLSX를 나눠 주세요.");
        }
        if(columns==null)return null;
        if(count==0)throw Bad("BOM 데이터가 없습니다.");
        return csv!.ToString();
    }

    static Dictionary<int,XElement> Cells(XElement row,XNamespace ns,ref int? rowNumber)
    {
        var fields=new Dictionary<int,XElement>();
        int last=0;
        foreach(var c in row.Elements(ns+"c"))
        {
            string? a=(string?)c.Attribute("r");
            int col=0;
            if(a!=null)
            {
                int i=0;
                while(i<a.Length&&a[i] is >= 'A' and <= 'Z'&&i<3){col=col*26+a[i]-'A'+1;i++;}
                if(i==0||i==a.Length||!a[i..].All(char.IsAsciiDigit)||col>16384||
                    !int.TryParse(a.AsSpan(i),NumberStyles.None,CultureInfo.InvariantCulture,out int cellRow)||
                    cellRow<1||cellRow>MaxWorksheetRow)throw CoordinateBad("XLSX 셀 주소가 잘못됐습니다.");
                if(rowNumber is int expected&&cellRow!=expected)throw CoordinateBad("XLSX 행과 셀 주소가 일치하지 않습니다.");
                rowNumber=cellRow;
            }
            else col=last+1;
            if(col>16384||!fields.TryAdd(col,c))throw CoordinateBad("XLSX 셀 주소가 중복되거나 범위를 벗어납니다.");
            if(fields.Count>BomImportLimits.MaxCellsPerPhysicalRow)throw Bad("XLSX 행의 셀이 너무 많습니다.");last=col;
        }
        return fields;
    }

    static string Text(XElement cell,XNamespace ns,string[] shared,string row,bool identifier,bool header=false)
    {
        if(cell.Element(ns+"f")!=null)throw Bad($"BOM {row}행에 수식이 있습니다. 값으로 붙여넣고 다시 시도하세요.");
        string type=(string?)cell.Attribute("t")??"n";
        var v=cell.Element(ns+"v")?.Value??"";
        switch(type)
        {
            case "s":
                if(int.TryParse(v,NumberStyles.None,CultureInfo.InvariantCulture,out var id)&&(uint)id<(uint)shared.Length)return shared[id];
                throw Bad("XLSX 공유 문자열을 찾을 수 없습니다.");
            case "inlineStr":return Rich(cell.Element(ns+"is"),ns);
            case "str":return DecodeEscapedLiteral(v);
            case "n":
                if(!header&&identifier&&v.Length>0&&
                    ((string?)cell.Attribute("s") is not (null or "0")||v.Length>15||!v.All(char.IsAsciiDigit)))
                    throw Bad($"BOM {row}행의 부품번호·모델명·리비전은 텍스트로 명시해 주세요.");
                return v;
            default:
                if(header)return "";
                throw Bad($"BOM {row}행에 날짜·논리·오류 등 지원하지 않는 셀이 있습니다.");
        }
    }

    // Reverse only the escaped lead underscore used for literal _xHHHH_ text.
    // Do this once per text value; do not interpret unrelated escape codes or join rich runs first.
    static string DecodeEscapedLiteral(string value)=>EscapedLiteral.Replace(value,m=>"_"+m.Value[7..]);

    static string Rich(XElement? text,XNamespace ns)=>text==null?"":string.Concat(text.Elements()
        .SelectMany(e=>e.Name==ns+"t"?new[]{e}:e.Name==ns+"r"?e.Elements(ns+"t"):Enumerable.Empty<XElement>())
        .Select(e=>DecodeEscapedLiteral(e.Value)));

    static XNamespace SpreadsheetNamespace(XElement root,string name)
    {
        if(root.Name.LocalName!=name||root.Name.NamespaceName is not (SheetNs or StrictSheetNs))throw Bad("XLSX 시트 형식이 올바르지 않습니다.");
        return root.Name.Namespace;
    }

    static Dictionary<string,XElement> Relations(XElement entry)
    {
        if(entry.Name!=P+"Relationships")throw Bad("XLSX 연결 XML이 잘못됐습니다.");
        var result=new Dictionary<string,XElement>(StringComparer.Ordinal);
        foreach(var e in entry.Elements(P+"Relationship"))
        {
            var id=(string?)e.Attribute("Id");
            if(string.IsNullOrWhiteSpace(id)||!result.TryAdd(id,e))throw Bad("XLSX 연결이 중복되거나 누락됐습니다.");
        }
        return result;
    }

    static XElement? Single(Dictionary<string,XElement> relations,string name,bool required)
    {
        var matches=relations.Values.Where(e=>Kind(e,name)).ToArray();
        if(matches.Length>1||(required&&matches.Length==0))throw Bad("XLSX 구성 요소가 중복되거나 누락됐습니다.");
        return matches.SingleOrDefault();
    }

    static bool Kind(XElement relation,string name)=>(string?)relation.Attribute("Type") is string type &&
        (type==OfficeR+"/"+name||type==StrictR+"/"+name);

    static string Resolve(string from,XElement relation)
    {
        string target=(string?)relation.Attribute("Target")??"";
        if((string?)relation.Attribute("TargetMode") is not (null or "Internal")||target.StartsWith("//",StringComparison.Ordinal)||
            target.Any(c=>c is ':' or '\\' or '%' or '?' or '#' || char.IsControl(c)))
            throw Bad("외부 연결은 읽지 않습니다.");
        string result=target.StartsWith("/",StringComparison.Ordinal)?target[1..]:from[..(from.LastIndexOf('/')+1)]+target;
        if(string.IsNullOrWhiteSpace(result)||result.Split('/').Any(s=>s is "" or "." or ".."))
            throw Bad("XLSX 내부 경로가 올바르지 않습니다.");
        return result;
    }

    static InvalidDataException CoordinateBad(string message)=>BomFileIntake.Tag(Bad(message),BomFileIntake.Issue.WorksheetCoordinates);
    static InvalidDataException Bad(string message,Exception? inner=null)=>new(message,inner);
    static string Escape(string cell)=>"\""+cell.Replace("\"","\"\"",StringComparison.Ordinal)+"\"";
}
