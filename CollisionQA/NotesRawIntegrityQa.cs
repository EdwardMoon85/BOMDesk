using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

// Pure actual shared storage API regression; no WPF modal, picker, company
// endpoint, user DB, or product changes. Pass the existing isolated QA root.
internal static class NotesRawIntegrityQa {
 internal static void Run(Assembly product,string isolatedRoot,Action<bool,string> check){
  if(!Path.IsPathFullyQualified(isolatedRoot)||!Directory.Exists(isolatedRoot)||File.Exists(isolatedRoot))throw new IOException("An isolated existing QA folder is required.");
  string root=Path.Combine(isolatedRoot,"notes-raw-integrity-generated");
  if(File.Exists(root)||Directory.Exists(root))throw new IOException("Notes raw integrity fixture must be fresh.");
  Directory.CreateDirectory(root);new Runner(product,check).Run(root);
 }
 sealed class Runner(Assembly product,Action<bool,string> check){
  const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
  const string RawMismatch="BOM_SOURCE_RAW_MISMATCH";
  Type T(string name)=>product.GetType(name,true)!;
  static object? Call(Type type,object? target,string name,params object?[] args){
   try{return type.GetMethod(name,All)!.Invoke(target,args);}
   catch(TargetInvocationException ex)when(ex.InnerException!=null){System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();throw;}
  }
  static object? Prop(object value,string name)=>value.GetType().GetProperty(name,All)!.GetValue(value);
  static string S(object value,string name)=>Prop(value,name)?.ToString()??"";
  static long N(object value,string name)=>Convert.ToInt64(Prop(value,name));
  sealed class Db:IDisposable {
   readonly Runner owner;internal object Value{get;}
   internal Db(Runner owner,string f,bool readOnly=false,bool createIfMissing=true){this.owner=owner;Value=Activator.CreateInstance(owner.T("Db"),All,null,[f,readOnly,createIfMissing],null)!;}
   internal int Exec(string q,params object[] args)=>Convert.ToInt32(Call(Value.GetType(),Value,"Exec",q,args));
   internal T[] Query<T>(string q,Func<Row,T> read,params object[] args){
    var method=Value.GetType().GetMethod("Query",All)!.MakeGenericMethod(typeof(T));var d=method.GetParameters()[1].ParameterType;
    Func<object,T> mapped=actual=>read(new Row(actual));var row=Expression.Parameter(d.GenericTypeArguments[0],"row");
    var reader=Expression.Lambda(d,Expression.Invoke(Expression.Constant(mapped),Expression.Convert(row,typeof(object))),row).Compile();
    try{return ((IEnumerable)method.Invoke(Value,[q,reader,args])!).Cast<T>().ToArray();}
    catch(TargetInvocationException ex)when(ex.InnerException!=null){System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();throw;}
   }
   public void Dispose()=>((IDisposable)Value).Dispose();
  }
  sealed class Row(object value){internal string Text(int i)=>(string)Call(value.GetType(),value,"Text",i)!;internal long Integer(int i)=>Convert.ToInt64(Call(value.GetType(),value,"Integer",i));}
  sealed record Part(long Version,string Evidence,string Drawing,string State);
  sealed record Update(long Version,string? Evidence,string? Drawing,string? State);
  sealed record Result(int Status,string? ErrorCode);
  Part ReadPart(string f){var result=Call(T("PartEvidenceCore"),null,"Read",f,Project,PartId)!;var value=Prop(result,"Value")??throw new InvalidOperationException("Expected generated part");return new(N(value,"Version"),S(value,"Evidence"),S(value,"Drawing"),S(value,"State"));}
  Result Save(string f,string project,string part,Update update){var dto=Activator.CreateInstance(T("Update"),All,null,[update.Version,update.Evidence,update.Drawing,update.State],null)!;var result=Call(T("PartEvidenceCore"),null,"Save",f,project,part,dto)!;return new(Convert.ToInt32(Prop(result,"Status")),Prop(result,"ErrorCode") as string);}
 static string H(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));static string Sha(string f)=>H(File.ReadAllBytes(f));static string Hex(string s)=>Convert.ToHexString(Encoding.UTF8.GetBytes(s));
 const string Project="11111111111111111111111111111111",PartId="22222222222222222222222222222222",Next="33333333333333333333333333333333";
 string Make(string root,string n,bool overlay=true,string? encoding=null){string f=Path.Combine(root,n+".sqlite");if(File.Exists(f))throw new IOException("fresh synthetic DB required");using var d=new Db(this,f);if(encoding!=null){if(encoding is not ("UTF-16le" or "UTF-16be"))throw new ArgumentException();d.Exec("PRAGMA encoding='"+encoding+"'");}Call(T("LocalSchema"),null,"Init",d.Value);d.Exec("INSERT INTO projects(id,name,created) VALUES(?,?,'2001-01-01')",Project,"Fictional notes fixture");d.Exec("INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,evidence,drawing,state,version) VALUES(?,?,?,?,?,?,?,?,?,?,?,1)",PartId,Project,"N-001","Fictional part","Example maker","M-1","구매품","A","Fictional evidence","Fictional note","미확인");if(overlay)Call(T("BomWorkspaceCore"),null,"Init",d.Value);return f;}
 void Sql(string f,string s,params object[] a){using var d=new Db(this,f,false,false);d.Exec(s,a);}
 string Raw(string f,string col){if(col is not ("evidence" or "drawing" or "state" or "name"))throw new ArgumentException();using var d=new Db(this,f,false,false);return d.Query("SELECT hex("+col+") FROM parts WHERE id=?",r=>r.Text(0),PartId).Single();}
 int Overlay(string f){using var d=new Db(this,f,false,false);return (int)d.Query("SELECT COUNT(*) FROM bom_source_drawing WHERE part_id=?",r=>r.Integer(0),PartId).Single();}
 int History(string f){using var d=new Db(this,f,false,false);return (int)d.Query("SELECT COUNT(*) FROM history WHERE part_id=?",r=>r.Integer(0),PartId).Single();}
 Part Read(string f)=>ReadPart(f);
 static Update Change(Part p,string col)=>col switch{"evidence"=>new(p.Version,"Fictional evidence changed",p.Drawing,p.State),"drawing"=>new(p.Version,p.Evidence,"Fictional note changed",p.State),"state"=>new(p.Version,p.Evidence,p.Drawing,"검토 필요"),_=>throw new ArgumentException()};
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
  void Check(bool b,string label,string details)=>check(b,"local notes raw: "+label); // fixture details remain in the separate focus QA.
  internal void Run(string root){
 {
  string f=Make(root,"ordinary");var p=Read(f);var res=Save(f,Project,PartId,Change(p,"evidence"));Check(res.Status==200&&Read(f).Evidence=="Fictional evidence changed"&&Read(f).Drawing==p.Drawing&&Read(f).Version==p.Version+1&&History(f)==1&&Overlay(f)==1,"ordinary explicit note change persists","status="+res.Status+" history="+History(f));
 }
 foreach(var (column,mutate,change) in new[]{("evidence","nul","drawing"),("evidence","utf8","state"),("drawing","nul","evidence"),("drawing","utf8","state"),("state","nul","evidence")}){
  string f=Make(root,column+"-"+mutate);string prefix=column=="state"?"미확인":"Fictional hidden";
  if(mutate=="nul")Sql(f,"UPDATE parts SET "+column+"=? || char(0) || 'suffix' WHERE id=?",prefix,PartId);else Sql(f,"UPDATE parts SET "+column+"=CAST(X'46696374696F6E616CFF7461696C' AS TEXT) WHERE id=?",PartId);
  var p=Read(f);string decoded=column=="evidence"?p.Evidence:column=="drawing"?p.Drawing:p.State;string raw=Raw(f,column);Need(raw!=Hex(decoded),"actual malformed source must differ from decoded");var prior=Sha(f);int h=History(f);var res=Save(f,Project,PartId,Change(p,change));string after=Raw(f,column);bool untouched=Sha(f)==prior&&after==raw&&History(f)==h&&Read(f).Version==p.Version;
  Check(res.Status==400&&res.ErrorCode==RawMismatch&&untouched,"malformed retained note "+column+" "+mutate+" must not be silently replaced by unrelated edit","status="+res.Status+" rawBefore="+raw+" rawAfter="+after+" bytesUnchanged="+(Sha(f)==prior)+" version="+Read(f).Version+" code="+(res.ErrorCode??"none"));
 }
 {
  string f=Make(root,"normal-stale");var p=Read(f);string before=Sha(f);var r=Save(f,Project,PartId,Change(p,"evidence") with{Version=p.Version+1});Check(r.Status==409&&Sha(f)==before&&Overlay(f)==1&&History(f)==0,"ordinary stale version conflict non-mutating","status="+r.Status+" bytesUnchanged="+(Sha(f)==before));
 }
 {
  string f=Make(root,"missing-overlay-stale",false);Need(Overlay(f)==0,"actual fixture missing source row");var p=Read(f);string before=Sha(f);var r=Save(f,Project,PartId,Change(p,"evidence") with{Version=p.Version+1});Check(r.Status==409&&Sha(f)==before&&Overlay(f)==0&&History(f)==0,"stale version conflict with missing source overlay must not write compensating row","status="+r.Status+" overlay="+Overlay(f)+" bytesUnchanged="+(Sha(f)==before));
 }
 {
  string f=Make(root,"archived-missing-overlay",false);using(var d=new Db(this,f,false,false)){d.Exec("INSERT INTO projects(id,name,created) VALUES(?,?,'2001-01-02')",Next,"Fictional successor");d.Exec("INSERT INTO bom_revision_links(project_id,family_id,parent_id,rev,reason,at) VALUES(?,?,?,2,'Fictional','2001-01-02')",Next,Project,Project);}var p=Read(f);string before=Sha(f);var r=Save(f,Project,PartId,Change(p,"evidence"));Check(r.Status==409&&Sha(f)==before&&Overlay(f)==0&&History(f)==0,"actual successor archived note conflict non-mutating","status="+r.Status+" bytesUnchanged="+(Sha(f)==before));
 }
 {
  string f=Make(root,"legitimate-multiline");Sql(f,"UPDATE parts SET evidence=? WHERE id=?","Line one\nLine two",PartId);var p=Read(f);var r=Save(f,Project,PartId,Change(p,"state"));Check(r.Status==200&&Raw(f,"evidence")==Hex("Line one\nLine two")&&Read(f).State=="검토 필요","normal existing multiline evidence retained with status change","status="+r.Status);
 }
 {
  string f=Make(root,"unrelated-name-raw");Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",PartId);string raw=Raw(f,"name");var p=Read(f);var r=Save(f,Project,PartId,Change(p,"evidence"));Check(r.Status==200&&Raw(f,"name")==raw&&History(f)==1,"unrelated original BOM name bytes are not modified by notes save","status="+r.Status+" nameRawUnchanged="+(Raw(f,"name")==raw));
 }
 {
  string f=Make(root,"legacy-alias");Sql(f,"UPDATE parts SET state=? WHERE id=?","확인 필요",PartId);var p=Read(f);var r=Save(f,Project,PartId,Change(p,"state"));Check(r.Status==200&&Read(f).State=="검토 필요","legacy visible review alias may be deliberately normalized","status="+r.Status);
 }
 {
  string f=Make(root,"active-missing-overlay",false);var p=Read(f);var res=Save(f,Project,PartId,Change(p,"drawing"));using var db=new Db(this,f,false,false);var raw=db.Query("SELECT hex(drawing) FROM bom_source_drawing WHERE part_id=?",r=>r.Text(0),PartId).Single();Check(res.Status==200&&Read(f).Drawing=="Fictional note changed"&&raw==Hex(p.Drawing)&&History(f)==1,"successful missing-overlay update keeps verified original drawing not changed note","status="+res.Status+" original="+raw);
 }
 {
  string f=Make(root,"ignored-update-missing-overlay",false);Sql(f,"CREATE TRIGGER qa_ignore_note BEFORE UPDATE ON parts BEGIN SELECT RAISE(IGNORE); END");var p=Read(f);string before=Sha(f);var res=Save(f,Project,PartId,Change(p,"drawing"));Check(res.Status==409&&Overlay(f)==0&&Sha(f)==before&&History(f)==0,"synthetic ignored UPDATE conflict cannot insert missing overlay","status="+res.Status+" overlay="+Overlay(f)+" bytesUnchanged="+(Sha(f)==before));
 }
 {
  string f=Make(root,"noninteger-version",false);Sql(f,"UPDATE parts SET version=1.5 WHERE id=?",PartId);var p=Read(f);string before=Sha(f);var res=Save(f,Project,PartId,Change(p,"drawing"));Check(res.Status==409&&Overlay(f)==0&&Sha(f)==before&&History(f)==0,"synthetic fractional stored version mismatch cannot insert missing overlay","status="+res.Status+" overlay="+Overlay(f)+" bytesUnchanged="+(Sha(f)==before));
 }
 {
  string f=Make(root,"missing-part");var p=Read(f);string before=Sha(f);var res=Save(f,Project,"44444444444444444444444444444444",Change(p,"drawing"));Check(res.Status==404&&Sha(f)==before&&History(f)==0,"missing selected part returns404 without a write","status="+res.Status);
 }
 {
  string f=Make(root,"invalid-state");var p=Read(f);string before=Sha(f);var res=Save(f,Project,PartId,new(p.Version,p.Evidence,p.Drawing,"invalid"));Check(res.Status==400&&res.ErrorCode==null&&Sha(f)==before,"ordinary invalid note state remains generic400 without a write","status="+res.Status+" code="+(res.ErrorCode??"none"));
 }
 {
  string f=Make(root,"evidence-required");var p=Read(f);string before=Sha(f);var res=Save(f,Project,PartId,new(p.Version,"",p.Drawing,"근거 확인"));Check(res.Status==400&&res.ErrorCode==null&&Sha(f)==before,"reference-check state still requires evidence","status="+res.Status);
 }
 {
  string f=Make(root,"company-local");Sql(f,"CREATE TABLE bd_company_v1(dummy TEXT)");string before=Sha(f);bool denied=false;try{Save(f,Project,PartId,new(1,"Fictional", "Fictional", "미확인"));}catch(InvalidOperationException){denied=true;}Check(denied&&Sha(f)==before,"company marker excludes local note mutation","denied="+denied);
 }
 {
  string f=Make(root,"explicit-malformed-edit");Sql(f,"UPDATE parts SET evidence=evidence || char(0) || 'suffix' WHERE id=?",PartId);var p=Read(f);string raw=Raw(f,"evidence"),before=Sha(f);var res=Save(f,Project,PartId,Change(p,"evidence"));Check(res.Status==400&&res.ErrorCode==RawMismatch&&Raw(f,"evidence")==raw&&Sha(f)==before&&History(f)==0,"explicit note change cannot silently repair unseen malformed source bytes","status="+res.Status+" code="+(res.ErrorCode??"none")+" bytesUnchanged="+(Sha(f)==before));
 }
 foreach(string enc in new[]{"UTF-16le","UTF-16be"}){
  string f=Make(root,"ordinary-"+enc,encoding:enc);Sql(f,"UPDATE parts SET evidence=? WHERE id=?","합성 한글\nFictional Unicode Ω",PartId);var p=Read(f);string raw=Raw(f,"evidence");var res=Save(f,Project,PartId,Change(p,"state"));Check(res.Status==200&&Raw(f,"evidence")==raw&&History(f)==1,"valid existing Unicode multiline note " +enc+" retained with ordinary edit","status="+res.Status+" rawUnchanged="+(Raw(f,"evidence")==raw));
  string h=Make(root,"malformed-"+enc,encoding:enc);Sql(h,"UPDATE parts SET evidence=evidence || char(0) || 'suffix' WHERE id=?",PartId);var hp=Read(h);string rh=Raw(h,"evidence"),bh=Sha(h);var hr=Save(h,Project,PartId,Change(hp,"drawing"));Check(hr.Status==400&&hr.ErrorCode==RawMismatch&&Raw(h,"evidence")==rh&&Sha(h)==bh&&History(h)==0,"hidden NUL malformed note " +enc+" exact typed refusal","status="+hr.Status+" code="+(hr.ErrorCode??"none")+" bytesUnchanged="+(Sha(h)==bh));
 }
 {
  string f=Make(root,"unrelated-overlay-malformed");Sql(f,"UPDATE bom_source_drawing SET drawing=drawing || char(0) || 'suffix' WHERE part_id=?",PartId);string raw;using(var db=new Db(this,f,false,false))raw=db.Query("SELECT hex(drawing) FROM bom_source_drawing WHERE part_id=?",r=>r.Text(0),PartId).Single();var p=Read(f);var res=Save(f,Project,PartId,Change(p,"evidence"));string after;using(var db=new Db(this,f,false,false))after=db.Query("SELECT hex(drawing) FROM bom_source_drawing WHERE part_id=?",r=>r.Text(0),PartId).Single();Check(res.Status==200&&raw==after,"unrelated original drawing overlay raw bytes untouched by note edit","status="+res.Status+" rawUnchanged="+(raw==after));
 }
  }
 }
}
