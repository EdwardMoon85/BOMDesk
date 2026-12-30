using System.IO;using System.Globalization;using System.IO.Compression;using System.Text;using System.Text.RegularExpressions;using System.Xml;
namespace CertDesk.Client;
// Deterministic timestamps are packaging metadata, not the dates of approval or of creation.
internal static class DiffXlsx{
 internal static ZipArchiveEntry Entry(ZipArchive archive,string path,CompressionLevel level=CompressionLevel.Optimal){
  var e=archive.CreateEntry(path,level);e.LastWriteTime=new DateTimeOffset(1980,1,1,0,0,0,TimeSpan.Zero);return e;}
 const string x="http://schemas.openxmlformats.org/spreadsheetml/2006/main",r="http://schemas.openxmlformats.org/officeDocument/2006/relationships",rel="http://schemas.openxmlformats.org/package/2006/relationships",types="http://schemas.openxmlformats.org/package/2006/content-types";
 static readonly UTF8Encoding Utf8=new(false);static readonly Regex encoded=new("_x[0-9A-Fa-f]{4}_",RegexOptions.CultureInvariant);
 // Inline text cells never infer dates/numbers. No formula, macros, outside links or spreadsheet calculations.
 static string CellText(string? raw){var v=raw??"";if(v.Length>32767)throw new InvalidDataException("BOM 셀이 Excel 길이 제한을 넘습니다.");try{XmlConvert.VerifyXmlChars(v);}catch(XmlException){throw new InvalidDataException("BOM에 문서에 저장할 수 없는 문자가 있습니다.");}
 return encoded.Replace(v,m=>"_x005F_"+m.Value[1..]);}
 internal static void Write(Stream s,IEnumerable<string[]> rows)=>WriteTable(s,DiffResultFile.Header,rows,"BOM 비교");
 internal static void WriteTable(Stream s,string[] header,IEnumerable<string[]> rows,string sheetName){using var z=new ZipArchive(s,ZipArchiveMode.Create,true,Utf8);
 void Raw(string n,string body){using var e=Entry(z,n).Open();using var w=new StreamWriter(e,Utf8);w.Write(body);}
 Raw("[Content_Types].xml",$"<Types xmlns=\"{types}\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
 Raw("_rels/.rels",$"<Relationships xmlns=\"{rel}\"><Relationship Id=\"rId1\" Type=\"{r}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
 Raw("xl/workbook.xml",$"<workbook xmlns=\"{x}\" xmlns:r=\"{r}\"><sheets><sheet name=\"{sheetName}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
 Raw("xl/_rels/workbook.xml.rels",$"<Relationships xmlns=\"{rel}\"><Relationship Id=\"rId1\" Type=\"{r}/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
 using var stream=Entry(z,"xl/worksheets/sheet1.xml").Open();using var w=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=Utf8,NewLineHandling=NewLineHandling.Entitize});
 w.WriteStartElement("worksheet",x);w.WriteStartElement("sheetViews",x);w.WriteStartElement("sheetView",x);w.WriteAttributeString("workbookViewId","0");w.WriteStartElement("pane",x);w.WriteAttributeString("ySplit","1");w.WriteAttributeString("topLeftCell","A2");w.WriteAttributeString("activePane","bottomLeft");w.WriteAttributeString("state","frozen");w.WriteEndElement();w.WriteEndElement();w.WriteEndElement();
 w.WriteStartElement("cols",x);int col=0;foreach(var size in new[]{13,16,30,10,12,20,16,26,22,26,12,14,24,12,12,25}){var n=(++col).ToString(CultureInfo.InvariantCulture);w.WriteStartElement("col",x);w.WriteAttributeString("min",n);w.WriteAttributeString("max",n);w.WriteAttributeString("width",size.ToString(CultureInfo.InvariantCulture));w.WriteAttributeString("customWidth","1");w.WriteEndElement();}w.WriteEndElement();w.WriteStartElement("sheetData",x);int pos=0;
 void Row(params string?[] cells){string n=(++pos).ToString(CultureInfo.InvariantCulture);w.WriteStartElement("row",x);w.WriteAttributeString("r",n);for(int i=0;i<cells.Length;i++){w.WriteStartElement("c",x);w.WriteAttributeString("r",((char)('A'+i)).ToString()+n);w.WriteAttributeString("t","inlineStr");w.WriteStartElement("is",x);w.WriteStartElement("t",x);w.WriteAttributeString("xml","space","http://www.w3.org/XML/1998/namespace","preserve");w.WriteString(CellText(cells[i]));w.WriteEndElement();w.WriteEndElement();w.WriteEndElement();}w.WriteEndElement();}
 Row(header);foreach(var record in rows)Row(record);
 w.WriteEndElement();w.WriteStartElement("autoFilter",x);w.WriteAttributeString("ref","A1:"+((char)(64+header.Length))+pos.ToString(CultureInfo.InvariantCulture));w.WriteEndElement();w.WriteEndElement();}
}
