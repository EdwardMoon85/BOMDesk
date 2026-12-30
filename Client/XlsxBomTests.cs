using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace CertDesk.Client;
internal static class XlsxBomTests
{
    internal static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    internal static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    internal static readonly XNamespace P = "http://schemas.openxmlformats.org/package/2006/relationships";
    internal static readonly XNamespace T = "http://schemas.openxmlformats.org/package/2006/content-types";

    static void Need(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); }
    internal static string Check()
    {
        var pass = new List<string>();
        void Test(string label, Action test) { test(); pass.Add(label); }
        void Reject(string issue, Action test)
        {
            try { test(); } catch (InvalidDataException ex) { Need(ex.Message.Contains(issue,StringComparison.Ordinal),ex.Message); return; }
            throw new InvalidOperationException("Expected workbook rejection: " + issue);
        }

        Test("Korean headers, rich/shared strings, text IDs and model suffixes", () => {
            using var fixture = Sample();
            var csv=XlsxBom.Read(fixture);
            Need(csv.StartsWith("부품번호,품명,제조사,모델명,구분,리비전,도면\n",StringComparison.Ordinal),"Korean schema");
            Need(csv.Contains("\"0007\",\"릴레이, \"\"이중\"\"\",\"예시전기\",\"SR-2CH-A\",\"구매품\",\"A\",\"EL-07.SLDDRW\"",StringComparison.Ordinal),"first row and CSV escaping");
            Need(csv.Contains("\"0007\",\"릴레이\",\"예시전기\",\"SR-2CH-B\",\"구매품\",\"B\",\"\"",StringComparison.Ordinal),"second suffix and empty drawing");
        });
        Test("reject formula using cached value in an imported field", () => { using var f=Sample(formula:true); Reject("수식",()=>XlsxBom.Read(f)); });
        Test("reject workbook ZIP disguised as XLSX with macros", () => { using var f=Sample(macro:true); Reject("매크로",()=>XlsxBom.Read(f)); });
        Test("reject an external worksheet without loading its URL", () => { using var f=Sample(external:true); Reject("외부",()=>XlsxBom.Read(f)); });
        Test("reject a duplicate required header", () => { using var f=Sample(duplicate:true); Reject("중복",()=>XlsxBom.Read(f)); });
        Test("reject formatted numeric SKU rather than misidentify leading zeros", () => { using var f=Sample(formattedId:true); Reject("텍스트",()=>XlsxBom.Read(f)); });
        Test("reject over configured BOM row limit", () => { using var f=Sample(excessRows:true); Reject(BomImportLimits.Format(BomImportLimits.MaxRows),()=>XlsxBom.Read(f)); });
        Test("reject ZIP exceeding compressed workbook size limit", () => { using var f=new MemoryStream(); f.SetLength(BomImportLimits.MaxXlsxFileBytes+1); Reject("16 MB",()=>XlsxBom.Read(f)); });
        Test("reject XML DTD without external lookups", () => { using var f=Sample(dtd:true); Reject("XML",()=>XlsxBom.Read(f)); });
        Test("reject excessive XML nesting before constructing DOM",()=>{using var fixture=Sample();using var malformed=WithNoise(fixture,true);Reject("범위",()=>XlsxBom.Read(malformed));});
        Test("reject excessive XML nodes before constructing DOM",()=>{using var fixture=Sample();using var malformed=WithNoise(fixture,false);Reject("범위",()=>XlsxBom.Read(malformed));});
        Test("reject multiple-sheet BOM ambiguity", () => { using var f=Sample(secondSheet:true); Reject("여러 시트",()=>XlsxBom.Read(f)); });
        return string.Join("\n",pass);
    }

    static MemoryStream WithNoise(MemoryStream source,bool deep){
        source.Position=0;var result=new MemoryStream();using(var read=new ZipArchive(source,ZipArchiveMode.Read,true))using(var write=new ZipArchive(result,ZipArchiveMode.Create,true)){
            foreach(var entry in read.Entries){using var dst=write.CreateEntry(entry.FullName).Open();using var src=entry.Open();
              if(!entry.FullName.StartsWith("xl/worksheets/")||!entry.FullName.EndsWith(".xml")){src.CopyTo(dst);continue;}
              using var text=new StreamReader(src);var xml=text.ReadToEnd();var close=xml.LastIndexOf("</",StringComparison.Ordinal);
              var noise=deep?string.Concat(Enumerable.Repeat("<x>",BomImportLimits.MaxXmlDepth+2))+string.Concat(Enumerable.Repeat("</x>",BomImportLimits.MaxXmlDepth+2)):string.Concat(Enumerable.Repeat("<x/>",BomImportLimits.MaxXmlElements+1));
              using var output=new StreamWriter(dst);output.Write(xml.Insert(close,noise));
            }
        }result.Position=0;return result;
    }
    internal static MemoryStream Sample(bool formula=false,bool macro=false,bool external=false,bool duplicate=false,bool formattedId=false,bool excessRows=false,bool dtd=false,bool secondSheet=false)
    {
        XElement Str(string r,string value)=>new(S+"c", new XAttribute("r",r),new XAttribute("t","inlineStr"),new XElement(S+"is",new XElement(S+"t",value)));
        XElement Shared(string r,int index)=>new(S+"c",new XAttribute("r",r),new XAttribute("t","s"),new XElement(S+"v",index));
        var sheetData = new XElement(S+"sheetData",
            new XElement(S+"row",new XAttribute("r",1),Str("A1","Sample title")),
            new XElement(S+"row",new XAttribute("r",3),Str("A3","모델명"),Shared("B3",0),Str("C3","제조사"),Str("D3","품명"),Str("E3","도면"),Str("F3","구분"),Str("G3","리비전"),Str("H3",duplicate?"모델명":"수량")),
            new XElement(S+"row",new XAttribute("r",4),formula?new XElement(S+"c",new XAttribute("r","A4"),new XAttribute("t","str"),new XElement(S+"f","FORMULA"),new XElement(S+"v","SR-2CH-A")):Shared("A4",1),
                formattedId?new XElement(S+"c",new XAttribute("r","B4"),new XAttribute("s","1"),new XElement(S+"v",7)):Str("B4","0007"),Str("C4","예시전기"),Str("D4","릴레이, \"이중\""),Str("E4","EL-07.SLDDRW"),Str("F4","구매품"),Str("G4","A")),
            new XElement(S+"row",new XAttribute("r",5),Str("A5","SR-2CH-B"),Str("B5","0007"),Str("C5","예시전기"),Str("D5","릴레이"),Str("F5","구매품"),Str("G5","B")));
        if(excessRows)for(var i=6;i<=BomImportLimits.MaxRows+5;i++)sheetData.Add(new XElement(S+"row",new XAttribute("r",i),Str("D"+i,"릴레이"),Str("B"+i,"B"+i),Str("F"+i,"구매품")));
        var book = new MemoryStream();
        using(var zip=new ZipArchive(book,ZipArchiveMode.Create,true))
        {
            void Add(string path,XElement e,bool addDtd=false) { using var w=new StreamWriter(zip.CreateEntry(path).Open()); if(addDtd)w.Write("<!DOCTYPE worksheet SYSTEM 'file:///C:/nonexistent-certdesk-dtd.dtd'>"); w.Write(e.ToString(SaveOptions.DisableFormatting)); }
            XElement Rel(string id,string type,string path,bool remote=false)=>new(P+"Relationship",new XAttribute("Id",id),new XAttribute("Type",R.NamespaceName+"/"+type),new XAttribute("Target",path),remote?new XAttribute("TargetMode","External"):null);
            Add("[Content_Types].xml",new XElement(T+"Types",new XElement(T+"Override",new XAttribute("PartName","/xl/workbook.xml"),new XAttribute("ContentType",macro?"application/vnd.ms-excel.sheet.macroEnabled.main+xml":"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"))));
            Add("_rels/.rels",new XElement(P+"Relationships",Rel("workbook","officeDocument","xl/workbook.xml")));
            Add("xl/workbook.xml",new XElement(S+"workbook",new XElement(S+"sheets",new XElement(S+"sheet",new XAttribute("name","BOM"),new XAttribute(R+"id","s1")),secondSheet?new XElement(S+"sheet",new XAttribute("name","BOM2"),new XAttribute(R+"id","s2")):null)));
            Add("xl/_rels/workbook.xml.rels",new XElement(P+"Relationships",Rel("s1","worksheet",external?"https://example.invalid/sheet.xml":"worksheets/sheet1.xml",external),Rel("ss","sharedStrings","/xl/sharedStrings.xml"),secondSheet?Rel("s2","worksheet","worksheets/another.xml"):null));
            Add("xl/sharedStrings.xml",new XElement(S+"sst",new XElement(S+"si",new XElement(S+"t","부품 번호")),new XElement(S+"si",new XElement(S+"r",new XElement(S+"t","SR-2CH")),new XElement(S+"r",new XElement(S+"t","-A")))));
            Add("xl/worksheets/sheet1.xml",new XElement(S+"worksheet",sheetData),dtd);
            if(secondSheet)Add("xl/worksheets/another.xml",new XElement(S+"worksheet",new XElement(sheetData)));
        }
        book.Position=0;
        return book;
    }
}