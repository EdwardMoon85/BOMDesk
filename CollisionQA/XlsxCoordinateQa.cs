using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Xml.Linq;

// Independent decoder assertions: only generated memory workbooks, no user files/settings.
internal static class XlsxCoordinateQa
{
    static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace P = "http://schemas.openxmlformats.org/package/2006/relationships";
    static readonly XNamespace T = "http://schemas.openxmlformats.org/package/2006/content-types";
    static readonly string[] Headers = ["Part number","Part name","Manufacturer","Model","Type","Revision","Drawing","Quantity","Unit"];
    static readonly string[] First = ["F-001","Fictional bracket","Example Works","M-01","Buy","A","D-01","2","EA"];
    static XElement Row(int? declared,int? address,string[] values)
    {
        var row=new XElement(S+"row");if(declared is int r)row.SetAttributeValue("r",r);
        for(int i=0;i<values.Length;i++){
            var cell=new XElement(S+"c",new XAttribute("t","inlineStr"),new XElement(S+"is",new XElement(S+"t",values[i])));
            if(address is int a)cell.SetAttributeValue("r",((char)('A'+i)).ToString()+a);
            row.Add(cell);
        }
        return row;
    }
    static XElement Head(int? row=1,int? address=1,bool seven=false)=>Row(row,address,seven?Headers[..7]:Headers);
    static XElement Part(int? row=2,int? address=2,string qty="2",bool seven=false)
    {
        var fields=First.ToArray();fields[7]=qty;return Row(row,address,seven?fields[..7]:fields);
    }
    static XElement CellAddress(XElement row,int column,string? value){row.Elements(S+"c").ElementAt(column).SetAttributeValue("r",value);return row;}
    static XElement DeclaredRow(XElement row,string value){row.SetAttributeValue("r",value);return row;}
    static MemoryStream Book(params XElement[] rows)
    {
        var result=new MemoryStream();
        using(var zip=new ZipArchive(result,ZipArchiveMode.Create,true)){
            void Add(string file,XElement xml){using var writer=new StreamWriter(zip.CreateEntry(file).Open(),new UTF8Encoding(false));writer.Write(xml.ToString(SaveOptions.DisableFormatting));}
            XElement Rel(string id,string kind,string path)=>new(P+"Relationship",new XAttribute("Id",id),new XAttribute("Type",R.NamespaceName+"/"+kind),new XAttribute("Target",path));
            Add("[Content_Types].xml",new XElement(T+"Types",new XElement(T+"Override",new XAttribute("PartName","/xl/workbook.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"))));
            Add("_rels/.rels",new XElement(P+"Relationships",Rel("book","officeDocument","xl/workbook.xml")));
            Add("xl/workbook.xml",new XElement(S+"workbook",new XElement(S+"sheets",new XElement(S+"sheet",new XAttribute("name","Fictional BOM"),new XAttribute(R+"id","s1")))));
            Add("xl/_rels/workbook.xml.rels",new XElement(P+"Relationships",Rel("s1","worksheet","worksheets/sheet1.xml")));
            Add("xl/worksheets/sheet1.xml",new XElement(S+"worksheet",new XElement(S+"sheetData",rows)));
        }
        result.Position=0;return result;
    }
    static string Expected(bool import,bool seven,string[] qty)
    {
        bool quantity=import&&!seven;
        var header="부품번호,품명,제조사,모델명,구분,리비전,도면"+(quantity?",수량,단위":"")+"\n";
        return header+string.Concat(qty.Select(q=>"\"F-001\",\"Fictional bracket\",\"Example Works\",\"M-01\",\"구매품\",\"A\",\"D-01\""+(quantity?",\""+q+"\",\"EA\"":"")+"\n"));
    }
    internal static void Run(Assembly product,Action<bool,string> check)
    {
        var decoder=product.GetType("CertDesk.Client.XlsxBom",true)!;
        (string Name,Func<MemoryStream> Create,bool Valid,bool Seven,string[] Qty)[] cases=[
            ("valid distant sparse worksheet row",()=>Book(Head(),Part(1048576,1048576)),true,false,["2"]),
            ("valid fully implicit coordinates",()=>Book(Head(null,null),Part(null,null)),true,false,["2"]),
            ("valid inferred row with first implicit cell",()=>Book(Head(),CellAddress(Part(null,9),0,null)),true,false,["2"]),
            ("valid declared row lexical integer implicit cells",()=>Book(Head(),DeclaredRow(Part(2,null)," +002 ")),true,false,["2"]),
            ("valid repeated part number different worksheet rows",()=>Book(Head(),Part(2,2),Part(8,8,"4")),true,false,["2","4"]),
            ("valid seven-column BOM unchanged",()=>Book(Head(seven:true),Part(seven:true)),true,true,["2"]),
            ("reject one cell outside declared row",()=>Book(Head(),CellAddress(Part(),0,"A9")),false,false,[]),
            ("reject full cell set outside declared row",()=>Book(Head(),Part(2,9)),false,false,[]),
            ("reject mixed inferred row addresses",()=>Book(Head(),CellAddress(Part(null,2),0,"A9")),false,false,[]),
            ("reject cell row zero",()=>Book(Head(),CellAddress(Part(),0,"A0")),false,false,[]),
            ("reject cell row above maximum",()=>Book(Head(),CellAddress(Part(),0,"A1048577")),false,false,[]),
            ("reject duplicate physical worksheet row",()=>Book(Head(),Part(2,2),Part(2,2,"4")),false,false,[]),
            ("reject descending physical row identity",()=>Book(Head(),Part(9,9),Part(3,3,"4")),false,false,[]),
            ("reject nonnumeric declared row",()=>Book(Head(),DeclaredRow(Part(),"bad")),false,false,[]),
            ("reject implicit row after worksheet maximum",()=>Book(Head(),Part(1048576,1048576),Part(null,null,"4")),false,false,[]),
            ("reject header cell outside declared row",()=>Book(CellAddress(Head(),0,"A2"),Part()),false,false,[])
        ];
        foreach(var scenario in cases)foreach(bool import in new[]{false,true}){
            string method=import?"ReadForImport":"Read";
            var read=decoder.GetMethod(method,BindingFlags.Static|BindingFlags.NonPublic,null,[typeof(Stream)],null)??throw new MissingMethodException(method);
            using var input=scenario.Create();bool passed;
            try{var actual=(string)read.Invoke(null,[input])!;passed=scenario.Valid&&string.Equals(actual,Expected(import,scenario.Seven,scenario.Qty),StringComparison.Ordinal);}
            catch(TargetInvocationException ex)when(ex.InnerException is InvalidDataException){passed=!scenario.Valid;}
            check(passed,"xlsx coordinates "+(import?"import":"legacy")+": "+scenario.Name);
        }
    }
}
