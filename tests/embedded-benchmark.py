from pathlib import Path
import openpyxl as x,sys,subprocess,os,json,zipfile,tempfile,hashlib,time,sqlite3,socket
p=Path(__file__).parent;pin=json.loads((p/'current-candidate.json').read_text('utf-8'));o=Path(tempfile.mkdtemp(dir=Path.home(),prefix='BdEmbed-'));print(o,flush=True);app=o/'app';db=o/'data/local-review.sqlite';report=[]
with zipfile.ZipFile(pin['zip']) as z:z.extractall(app)
env=os.environ.copy();env['BOMDESK_REVIEW_SETTINGS']=str(o/'prefs')
heads=['부품번호','품명','제조사','모델명','구분','리비전','도면','수량','단위']
checks=[]
def ok(v,k):checks.append({'case':k,'passed':bool(v)});assert v,k
def read_db():
 if not db.exists():return None
 with sqlite3.connect(db.as_uri()+'?mode=ro',uri=True) as c:return c.execute('select count(*) from projects').fetchone()[0],c.execute('select count(*) from parts').fetchone()[0],c.execute("select count(*) from sqlite_schema where name='bd_company_v1'").fetchone()[0]
def make(n,d,invalid=False):
 xlsx=x.Workbook(write_only=True);sheet=xlsx.create_sheet('BOM');sheet.append(heads);rows=[]
 for i in range(1,n+1):
  num='00123' if i==1 else '123' if i==2 else '1234567890123456' if i==3 else f'{i:06}'
  row=[num,('한국 조립, "센서"','部品Δ','Pièce E','Fixture')[i%4], 'QA Factory',f'M-{i:06}', '구매품' if i%2 else '제작품','R01',f'QA-DWG-{i:06}',str((i%9)+1),'EA']
  if invalid and i==n:row[1]=''
  rows.append(row);sheet.append(row)
 xlsx.save(d/'input.xlsx');return rows
def run(n,label,must):
 d=o/label;d.mkdir();orig=make(n,d,label=='invalid-last');before=read_db();args={'dll':str(app/'Client/CertDesk.Client.dll'),'db':str(db),'dir':str(d),'rows':n,'name':'Local BOM '+label,'quiet':'--quiet' in sys.argv,'mustPass':must}
 t=time.perf_counter();cp=subprocess.run([str(p/'EmbeddedCapacityQA/bin/Release/net10.0-windows/EmbeddedCapacityQA.exe')],input=json.dumps(args).encode(),capture_output=True,env=env,timeout=120,creationflags=subprocess.CREATE_NO_WINDOW);(d/'wpf.log').write_bytes(cp.stdout+cp.stderr);print(n,label,cp.returncode,ascii((cp.stdout+cp.stderr)[-220:]),flush=True);cp.check_returncode()
 r=json.loads((d/'wpf-receipt.json').read_text('utf-8'));r['wholeRunMs']=(time.perf_counter()-t)*1000;r['sourceXlsxBytes']=(d/'input.xlsx').stat().st_size
 after=read_db();ok(after[2]==0,'local DB has no company account or authority schema')
 if must:
  ok(r['accepted'] and after[0]==(0 if before==None else before[0])+2 and after[1]==(0 if before==None else before[1])+2*n,f'{n} direct transaction exactly 2 revisions and all original/new rows')
  wb=x.load_workbook(d/'export.xlsx',read_only=True);vals=[['' if v is None else str(v) for v in z] for z in wb.active.values];wb.close()
  expected=[['Part number','Part name','Manufacturer','Model','Type','Revision','Drawing','Quantity','Unit']]+[row[:4]+[{'구매품':'Buy','제작품':'Fab'}[row[4]]]+row[5:] for row in orig]
  diffs=[(i,k,l,r) for i,(aa,bb) in enumerate(zip(expected,vals)) for k,(l,r) in enumerate(zip(aa,bb)) if l!=r]
  ok(len(vals)==n+1 and diffs==[(n,2,'QA Factory','QA Last Correction')],f'{n} independent Excel export exact last cell difference only');r['xlsxCells']=(n+1)*9;r['changed']=diffs
 else:ok(not r['accepted'] and before==after,label+' rejected without partial database write')
 report.append(r)
try:
 for n in [1000,5000,10000]:run(n,str(n),True)
 run(10001,'overflow-10001',False);run(10000,'invalid-last',False)
 # New DB is private and persists across five independent WPF processes.
 ok(read_db()==(6,32000,0),'all saved revisions retained after independent process restart (6 immutable snapshots, 32k rows)')
 with sqlite3.connect(db.as_uri()+'?mode=ro',uri=True) as c:
  ok(c.execute('select count(*) from bom_revision_links').fetchone()[0]==3,'only one new revision per full workbook')
 print('standalone raw WPF+SQLite capacity',len(checks),'PASS',flush=True)
finally:
 (o/'embedded-capacity.json').write_text(json.dumps({'candidate':pin['sha'],'machine':socket.gethostname(),'checks':checks,'results':report,'scope':'No HTTP client/service/auth required. Actual product WPF direct SQLite, synthetic data only.'},ensure_ascii=False,indent=2),'utf-8');(p/'last-embedded-capacity.txt').write_text(str(o),'utf-8')
