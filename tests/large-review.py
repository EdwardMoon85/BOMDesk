from pathlib import Path
import acceptance as a,shutil,tempfile,sys,zipfile,json,uuid,os,openpyxl as x
p=Path(__file__).parent;kit=p/'Delivery';j=json.loads((p/'current-candidate.json').read_text());out=Path(tempfile.mkdtemp(dir=Path.home(),prefix='Bd1k-'));print('large-evidence='+str(out),flush=True)
exe=p/'LargeQA/bin/Release/net10.0-windows/LargeQA.exe';fx=Path(os.environ.get('BOMDESK_QA_WORKBOOK',str(p/'Frozen-1000-XLSX.xlsx'))).resolve(strict=True)
assert a.digest(fx)=='635d8f24fa085967f678c11ec6d96502c6e35a6cb12bf5ba821a2fc695e9f45d';shutil.copyfile(fx,out/'Frozen-1000-XLSX.xlsx')
w=x.load_workbook(fx,read_only=True);raw=list(w.active.values);w.close();assert len(raw)==1001 and sum(int(r[7]) for r in raw[1:])==4995
wb=x.Workbook();ws=wb.active;ws.append(raw[0])
for number in ['00123','123','1234567890123456']:ws.append([number,'Sensor','QA vendor','MD-01','구매품','R1','','2','EA'])
wb.save(out/'text-identifiers.xlsx');assert a.digest(kit/'candidate-x64.zip')==j['sha']
with zipfile.ZipFile(kit/'candidate-x64.zip') as z:z.extractall(out/'install')
with a.serve(out/'install/Server/Server.exe',out/'data/qa.sqlite',str(uuid.uuid4()),out,'work') as (port,env):
 env['BOMDESK_REVIEW_SETTINGS']=str(out/'prefs');cp=a.cli(exe,env,out/'install/Client/CertDesk.Client.dll',f'http://127.0.0.1:{port}/',out,('quiet' if '--quiet' in sys.argv else 'visible'),timeout=115);(out/'ui.log').write_bytes(cp.stdout+cp.stderr);print(ascii((cp.stdout+cp.stderr)[-1250:]),flush=True);cp.check_returncode()
book=x.load_workbook(out/'revision-1000.xlsx',read_only=True);vals=list(book.active.values);book.close();diff=[]
expected=[['Part number','Part name','Manufacturer','Model','Type','Revision','Drawing','Quantity','Unit']]+[list(row[:4])+[{'구매품':'Buy','제작품':'Fab'}[row[4]]]+list(row[5:]) for row in raw[1:]]
for i,(l,r) in enumerate(zip(expected,vals)):
 for k,(a_,b_) in enumerate(zip(l,r)):
  if (str(a_) if a_!=None else '')!=(str(b_) if b_!=None else ''):diff.append((i,k,a_,b_))
assert len(vals)==len(raw) and diff==[(850,2,'QA Assembly','QA Assembly Korea')],(len(vals),diff[:8])
book=x.load_workbook(out/'text-roundtrip.xlsx',read_only=True);cs=[(r[0].value,r[0].data_type) for r in list(book.active.rows)[1:]];book.close();assert cs==[(i,'s') for i in ['00123','123','1234567890123456']];(out/'exact-roundtrip.json').write_text(json.dumps({'cells':len(raw)*9,'changed':diff,'textIds':cs,'fixtureSha256':a.digest(fx),'candidateSha256':j['sha']},indent=2),'utf-8');(p/'last-large.txt').write_text(str(out),'utf-8');print('LARGE screen checks + 9,009 XLSX cells and three string IDs PASS',flush=True)