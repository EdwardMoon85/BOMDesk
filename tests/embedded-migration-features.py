from pathlib import Path
import json,sqlite3,shutil,hashlib,subprocess,os,tempfile,socket,sys,zipfile,uuid
p=Path(__file__).parent;pin=json.loads((p/'current-candidate.json').read_text('utf-8'));e=Path(tempfile.mkdtemp(dir=Path.home(),prefix='BdLocalMig-'));print(e,flush=True)
with zipfile.ZipFile(pin['zip']) as z:z.extractall(e/'app')
app=e/'app';exe=app/'Client/CertDesk.Client.exe';host=p/'EmbeddedFeatureQA/bin/Release/net10.0-windows/EmbeddedFeatureQA.exe';env=os.environ.copy();env['BOMDESK_REVIEW_SETTINGS']=str(e/'prefs');checks=[]
def ok(v,label):checks.append({'case':label,'passed':bool(v)});assert v,label
def read(db,coreOnly=False):
 with sqlite3.connect(db.as_uri()+'?mode=ro',uri=True) as q:
  names=['projects','parts','history'] if coreOnly else ['projects','parts','history','bom_revision_links','bom_source_drawing','bom_quantities']
  return {n:q.execute('select * from '+n).fetchall() for n in names}
def run(db,dir,mode,expect=0):
 dir.mkdir(exist_ok=True);r=subprocess.run([str(host),str(app/'Client/CertDesk.Client.dll'),str(db),str(dir),mode,*(['--quiet'] if '--quiet' in sys.argv else [])],env=env,capture_output=True,timeout=60,creationflags=subprocess.CREATE_NO_WINDOW);(dir/'run.log').write_bytes(r.stdout+r.stderr);assert r.returncode==expect,ascii((r.stdout+r.stderr)[-600:]);return r
sha=lambda x:hashlib.sha256(x.read_bytes()).hexdigest()
try:
 # Prior real local review DB from exact 512E39AC regression. Move only a synthetic copy.
 previous=next(r for r in [p.parent/'BOMDesk-Bulk10K-20261228',p.parent/'BOMDeskBulkQA-512E39AC'] if (r/'last-large.txt').exists());previousReceipt=Path((previous/'last-large.txt').read_text('utf-8'));old=previousReceipt/'data/qa.sqlite';assert old.exists();oldHash=sha(old);copy=e/'existing-512.sqlite';shutil.copyfile(old,copy);data=read(copy);run(copy,e/'existing-screen','migration');ok(read(copy)==data and sha(old)==oldHash,'existing 512E39AC local DB all rows/versions open unchanged; source copy unmodified')
 # Known pre-additive schema: preserve all old core rows and create automatic backup before migration.
 legacy=e/'legacy.sqlite';project=uuid.uuid4().hex;part=uuid.uuid4().hex
 with sqlite3.connect(legacy) as q:
  q.executescript("""CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,created TEXT NOT NULL);CREATE TABLE parts(id TEXT PRIMARY KEY,project_id TEXT NOT NULL REFERENCES projects(id),number TEXT NOT NULL,name TEXT NOT NULL,vendor TEXT NOT NULL,model TEXT NOT NULL,kind TEXT NOT NULL,revision TEXT NOT NULL,evidence TEXT NOT NULL DEFAULT '',drawing TEXT NOT NULL,state TEXT NOT NULL DEFAULT '미확인',version INTEGER NOT NULL DEFAULT 1);CREATE TABLE history(id INTEGER PRIMARY KEY,project_id TEXT NOT NULL,part_id TEXT NOT NULL,version INTEGER NOT NULL,event TEXT NOT NULL,at TEXT NOT NULL);""")
  q.execute("insert into projects values(?,?,?)",(project,'QA legacy unchanged','2026-12-28T00:00:00Z'));q.execute("insert into parts values(?,?,?,?,?,?,?,?,?,?,?,?)",(part,project,'00123','Legacy 한국 부품','QA Maker','M0001','구매품','R1','old note','original drawing','미확인',2));q.execute("insert into history(project_id,part_id,version,event,at) values(?,?,?,?,?)",(project,part,2,'old','2026-12-28'));q.commit()
 oldCore=read(legacy,True);run(legacy,e/'legacy-screen','migration');back=list(e.glob('pre-embedded-migration-*.sqlite'));ok(len(back)==1 and read(back[0],True)==oldCore,'verified non-destructive legacy backup before additive migration');ok(read(legacy,True)==oldCore and all(k in read(legacy) for k in ['bom_quantities','bom_revision_links']),'old core data exact after additive schema migration')
 # Company database initialized locally without starting its optional server.
 company=e/'company-only';cp=subprocess.run([str(app/'Server/Server.exe'),'--bom-admin',str(company),'init'],capture_output=True,timeout=20,creationflags=subprocess.CREATE_NO_WINDOW);assert cp.returncode==0
 src=company/'bom.sqlite';h=sha(src);r=run(src,e/'company-reject','migration',expect=1);ok(sha(src)==h and not Path(str(src)+'.init.lock').exists(),'actual local repository rejects dedicated company DB before any local init-lock or mutation')
 readonlyOut=e/'company-copy.sqlite';r=subprocess.run([str(exe),'--bom-local-backup',str(src),str(readonlyOut)],capture_output=True,timeout=30,creationflags=subprocess.CREATE_NO_WINDOW);ok(r.returncode==12 and not readonlyOut.exists() and sha(src)==h,'local backup rejects company DB too, no copy or mutation')
 # Existing synthetic local capacity DB; copy for actual local evidence notes and modal inspection.
 cap=Path((p/'last-embedded-capacity.txt').read_text('utf-8'));source=cap/'data/local-review.sqlite';original=sha(source);local=e/'feature.sqlite';shutil.copyfile(source,local);before=read(local);fd=e/'feature';run(local,fd,'features');after=read(local)
 ok(sha(source)==original,'actual local feature tests use a separate copy');target=[r for r in after['parts'] if r[2]=='010000' and r[8]=='Synthetic local-only evidence'];ok(len(target)==1 and target[0][9]=='QA Reference-only drawing memo','actual local note saved to selected row in same DB')
 ref=[r for r in after['bom_source_drawing'] if r[0]==target[0][0]];ok(ref and ref[0][1]=='QA-DWG-010000','original registered drawing stored separately from local note')
 features=json.loads((fd/'feature-receipt.json').read_text('utf-8'));print('local migration and reference/backup UI',len(checks),len(features['tests']),'PASS',flush=True)
 (p/'local-migration-features.json').write_text(json.dumps({'candidate':pin['sha'],'computer':socket.gethostname(),'checks':checks,'featureTests':features['tests'],'scope':'Only synthetic local 512 and older schema copies; company guard tested against empty synthetic dedicated DB.'},ensure_ascii=False,indent=2),'utf-8')
 (p/'last-local-features.txt').write_text(str(e),'utf-8')
finally:pass
