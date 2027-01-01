using System.ComponentModel;using System.Runtime.CompilerServices;using System.Net.Http;using System.Net.Http.Json;using System.Text.Json;using System.IO;using System.Text;
namespace CertDesk.Client;
internal sealed record DeskFields(string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Drawing,string Quantity,string Unit){internal string[] Columns()=>[Number,Name,Vendor,Model,Kind,Revision,Drawing,Quantity,Unit];}
internal sealed record DeskRow(string Id,string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Drawing,string Quantity,string Unit,string QuantityIssue,long Version){internal DeskFields Fields()=>new(Number,Name,Vendor,Model,Kind,Revision,Drawing,Quantity,Unit);}
internal sealed record DeskHistory(string Id,string Name,int Revision,string Parent,string Reason,string At){public override string ToString()=> $"R{Revision} · "+(Reason.Length>0?Reason:UiText.Get("First"));}
internal sealed record DeskSnapshot(string Id,string Name,string Family,int Revision,long Stamp,bool Archived,DeskHistory[] History,DeskRow[] Rows){public bool CanEdit{get;init;}=true;}
internal sealed record DeskProject(string Id,string Name,int Revision,int RowCount){public override string ToString()=>Name;}
internal sealed record CatalogRow(string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Drawing){public override string ToString()=>$"{Number}   ·   {Name}   ·   {Vendor} / {Model}   ·   {Revision}";}
internal sealed class DraftPart:INotifyPropertyChanged,IEditableObject{
 public string Id{get;}public long Version{get;}readonly string[] values;internal event Action? Modified;
 static readonly string[] propertyNames=[nameof(Number),nameof(Name),nameof(Vendor),nameof(Model),nameof(Kind),nameof(Revision),nameof(Drawing),nameof(Quantity),nameof(Unit)];string[]? rowStart;
 internal string CaptureCell(string property)=>values[Array.IndexOf(propertyNames,property)];internal void RestoreCell(string property,string previous)=>Set(Array.IndexOf(propertyNames,property),previous,property);
 void IEditableObject.BeginEdit()=>rowStart??=(string[])values.Clone();
 void IEditableObject.EndEdit()=>rowStart=null;
 void IEditableObject.CancelEdit(){var original=rowStart;rowStart=null;if(original==null)return;int mask=0;for(int i=0;i<values.Length;i++)if(values[i]!=original[i])mask|=1<<i;if(mask==0)return;Array.Copy(original,values,values.Length);for(int i=0;i<values.Length;i++)if((mask&(1<<i))!=0)PropertyChanged?.Invoke(this,new(propertyNames[i]));Modified?.Invoke();}
 internal DraftPart(string id,long ver,DeskFields f){Id=id;Version=ver;values=f.Columns();}
 internal static DraftPart From(DeskRow r)=>new(r.Id,r.Version,r.Fields());
 internal DeskFields Fields()=>new(Number,Name,Vendor,Model,Kind,Revision,Drawing,Quantity,Unit);
 internal static DraftPart Blank()=>new("",0,new("","","","","구매품","","","",""));
 internal static DraftPart Reuse(CatalogRow r)=>new("",0,new(r.Number,r.Name,r.Vendor,r.Model,r.Kind,r.Revision,r.Drawing,"",""));
 void Set(int i,string? value,[CallerMemberName]string? prop=null){var v=value??"";if(values[i]==v)return;values[i]=v;PropertyChanged?.Invoke(this,new(prop));Modified?.Invoke();}
 public string Number{get=>values[0];set=>Set(0,value);}public string Name{get=>values[1];set=>Set(1,value);}public string Vendor{get=>values[2];set=>Set(2,value);}public string Model{get=>values[3];set=>Set(3,value);}public string Kind{get=>values[4];set=>Set(4,value);}public string Revision{get=>values[5];set=>Set(5,value);}public string Drawing{get=>values[6];set=>Set(6,value);}public string Quantity{get=>values[7];set=>Set(7,value);}public string Unit{get=>values[8];set=>Set(8,value);}public event PropertyChangedEventHandler? PropertyChanged;
}
internal interface IDeskRepository:IDisposable{
 Task<DeskAccess> Access(string id);
 Task<DeskSession> Session();
 Task<DeskProject[]> Projects();
 Task<DeskSnapshot> Snapshot(string id);
 Task<CatalogRow[]> Catalog(string q);
 Task<ImportOutcome> Import(string name,string csv,Func<string,ImportCollision,ImportDecision?> choose);
 Task<string> Commit(DeskSnapshot src,IReadOnlyList<DraftPart> rows,string note);
}
internal sealed class SourceIntegrityException():IOException(StorageErrors.RawSourceMismatch){}
internal sealed class DeskApi(HttpClient api):IDeskRepository{
 static readonly JsonSerializerOptions J=new(JsonSerializerDefaults.Web);
 async Task<T> Get<T>(string path,bool rawSourceChecked=false){using var r=await api.GetAsync(path);await Ensure(r,rawSourceChecked);return await r.Content.ReadFromJsonAsync<T>(J)??throw new IOException("서버 응답을 읽을 수 없습니다.");}
 public Task<DeskAccess> Access(string id)=>Get<DeskAccess>("/api/projects/"+Uri.EscapeDataString(id)+"/bom-workspace/access");
 public Task<DeskSession> Session()=>CompanyHttp.Verify(api);
 public Task<DeskProject[]> Projects()=>Get<DeskProject[]>("/api/bom-workspace/projects");
 public Task<DeskSnapshot> Snapshot(string id)=>Get<DeskSnapshot>("/api/projects/"+Uri.EscapeDataString(id)+"/bom-workspace/snapshot");
 public Task<CatalogRow[]> Catalog(string q)=>Get<CatalogRow[]>("/api/bom-workspace/catalog?term="+Uri.EscapeDataString(q),rawSourceChecked:true);
 public Task<ImportOutcome> Import(string name,string csv,Func<string,ImportCollision,ImportDecision?> choose)=>GuardedBomImport.Run(api,name,csv,choose);
 static async Task Ensure(HttpResponseMessage r,bool rawSourceChecked=false){if(r.IsSuccessStatusCode)return;if((int)r.StatusCode is 401 or 403)throw new DeskAccessException((int)r.StatusCode);string m="서버 응답 "+(int)r.StatusCode;try{var v=await r.Content.ReadFromJsonAsync<JsonElement>();if(rawSourceChecked&&(int)r.StatusCode==400&&v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("errorCode",out var code)&&code.ValueKind==JsonValueKind.String&&code.GetString()==StorageErrors.RawSourceMismatch)throw new SourceIntegrityException();if(v.TryGetProperty("message",out var n)&&n.GetString() is {} s)m=s;}catch(JsonException){}throw new IOException((int)r.StatusCode==409?"CONFLICT":(int)r.StatusCode==400?"INVALID":m);}
 public async Task<string> Commit(DeskSnapshot src,IReadOnlyList<DraftPart> rows,string note){using var r=await api.PostAsJsonAsync("/api/projects/"+Uri.EscapeDataString(src.Id)+"/bom-workspace/revise",new{expectedStamp=src.Stamp,reason=note,rows=rows.Select(x=>new{id=x.Id,expectedVersion=x.Version,fields=x.Fields()})});await Ensure(r,rawSourceChecked:true);var value=await r.Content.ReadFromJsonAsync<JsonElement>();return value.GetProperty("id").GetString()!;}
 public void Dispose()=>api.Dispose();
}
internal static class DeskFiles{
 internal static string Csv(IEnumerable<DeskFields> rows,bool external)=>CsvFormat(rows,external,false);
 static string CsvFormat(IEnumerable<DeskFields> rows,bool external,bool english){static string Esc(string v)=>"\""+v.Replace("\"","\"\"")+"\"";var list=new[]{english?BomExchange.EnglishHeaders():BomDifference.Fields}.Concat(rows.Select(x=>english?BomExchange.EnglishRow(x.Columns()):x.Columns()));var b=new StringBuilder();int count=0;long canonical=BomImportLimits.CanonicalHeaderBudget;
 foreach(var r in list){if(++count>BomImportLimits.MaxRows+1)throw new InvalidDataException("BOM 행 한도를 초과했습니다.");if(count>1)canonical+=BomImportLimits.CanonicalRowChars(r);if(!BomImportLimits.Fits(canonical))throw new InvalidDataException("BOM 텍스트 용량 한도를 초과했습니다.");if(external&&r.Any(v=>{var t=v.TrimStart();return t.Length>0&&"=+-@".Contains(t[0])||v.Length>0&&v[0] is '\r' or '\n' or '\t';}))throw new InvalidDataException("수식처럼 보이는 문자로 시작하는 값이 있습니다. 원문을 훼손하지 않도록 XLSX로 저장하세요.");
 b.AppendLine(string.Join(",",r.Select(Esc)));}return b.ToString();}
 internal static void Export(string fname,bool xlsx,IReadOnlyList<DeskFields> rows)=>ExportLocalized(fname,xlsx,rows,UiText.Code=="en");
 internal static void ExportLocalized(string fname,bool xlsx,IReadOnlyList<DeskFields> rows,bool english){if(rows.Count<1||rows.Count>BomImportLimits.MaxRows)throw new InvalidDataException("1~10,000행만 내보낼 수 있습니다.");if(!BomImportLimits.Fits(BomImportLimits.CanonicalHeaderBudget+rows.Sum(x=>BomImportLimits.CanonicalRowChars(x.Columns()))))throw new InvalidDataException("BOM 텍스트 용량 한도를 초과했습니다.");var p=Path.GetFullPath(fname);if(!String.Equals(Path.GetExtension(p),xlsx?".xlsx":".csv",StringComparison.OrdinalIgnoreCase)||p.StartsWith(@"\\")||File.Exists(p))throw new IOException("새 로컬 파일 이름을 선택하세요. 기존 파일은 덮어쓰지 않습니다.");var dir=Path.GetDirectoryName(p)!;var tmp=Path.Combine(dir,".bomdesk-"+Guid.NewGuid().ToString("N")+".tmp");try{using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){if(xlsx)DiffXlsx.WriteTable(s,english?BomExchange.EnglishHeaders():BomDifference.Fields,rows.Select(x=>english?BomExchange.EnglishRow(x.Columns()):x.Columns()),"BOM");else{using var w=new StreamWriter(s,new UTF8Encoding(true),-1,true);w.Write(CsvFormat(rows,true,english));}s.Flush(true);}File.Move(tmp,p,false);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
 internal static Change[] Compare(DeskSnapshot lhs,DeskSnapshot rhs)=>BomDifference.Compare(lhs.Rows.Select((r,i)=>new Row(i+1,r.Fields().Columns())).ToArray(),rhs.Rows.Select((r,i)=>new Row(i+1,r.Fields().Columns())).ToArray());
}

