from pathlib import Path
import json,subprocess,sqlite3,time,tempfile,shutil,os,hashlib,socket,sys
p=Path(__file__).parent;pin=json.loads((p/'current-candidate.json').read_text('utf-8'));source=Path((p/'last-embedded-capacity.txt').read_text('utf-8'));o=Path(tempfile.mkdtemp(dir=Path.home(),prefix='BdEConc-'));db=o/'local.sqlite';original=source/'data/local-review.sqlite';shutil.copyfile(original,db);app=source/'app';sha=lambda f:hashlib.sha256(f.read_bytes()).hexdigest();beforeHash=sha(original)
def get(file):
 with sqlite3.connect(file.as_uri()+'?mode=ro',uri=True) as c:
  all_=c.execute("SELECT id,name FROM projects ORDER BY id").fetchall();family=c.execute("select id from projects where name='Local BOM 10000'").fetchone()[0]
  rev=c.execute("select project_id,rev from bom_revision_links where family_id=? order by rev",(family,)).fetchall();ids=[family]+[x[0] for x in rev]
  data={id:c.execute("select p.number,p.name,p.vendor,p.model,p.kind,p.revision,p.drawing,coalesce(q.quantity,''),coalesce(q.unit,'') from parts p left join bom_quantities q on q.part_id=p.id where p.project_id=? order by p.rowid",(id,)).fetchall() for id in ids}
  return all_,ids,data
old=get(db);jobs=[];files=[];checks=[]
def ok(v,k):checks.append({'case':k,'pass':bool(v)});assert v,k
try:
 env=os.environ.copy();env['BOMDESK_REVIEW_SETTINGS']=str(o/'prefs')
 for seat in ['A','B']:
  f=(o/(seat+'.log')).open('wb');files.append(f);pr=subprocess.Popen([str(p/'EmbeddedConcurrentQA/bin/Release/net10.0-windows/EmbeddedConcurrentQA.exe'),str(app/'Client/CertDesk.Client.dll'),str(db),str(o),seat,*(['--quiet'] if '--quiet' in sys.argv else [])],stdout=f,stderr=f,env=env,creationflags=subprocess.CREATE_NO_WINDOW);jobs.append(pr)
 until=time.monotonic()+40
 while not all((o/(s+'.ready')).exists() for s in ['A','B']):
  if any(q.poll()!=None for q in jobs):raise RuntimeError('client before barrier')
  if time.monotonic()>until:raise TimeoutError()
  time.sleep(.05)
 t=time.perf_counter();(o/'go').write_text('commit','ascii');exitCodes=[j.wait(25) for j in jobs];assert exitCodes==[0,0],exitCodes
 ms=(time.perf_counter()-t)*1000;receipts=[json.loads((o/(s+'.json')).read_text()) for s in ['A','B']]
 ok(len(set(x['pid'] for x in receipts))==2 and sorted(x['saved'] for x in receipts)==[False,True],'two actual standalone processes, one immutable successor and one retained stale draft')
 a,ids,rows=get(db);ok(len(a)==len(old[0])+1 and len(ids)==3 and ids[:2]==old[1],'exactly one new revision, no partial or duplicate project')
 ok(all(rows[k]==old[2][k] for k in old[1]),'previous two revisions fully unchanged')
 changes=[(i,k,l,r) for i,(aa,bb) in enumerate(zip(rows[ids[1]],rows[ids[2]]),1) for k,(l,r) in enumerate(zip(aa,bb)) if l!=r]
 ok(len(rows[ids[2]])==10000 and len(changes)==1 and changes[0][:3]==(10000,2,'QA Last Correction'),'latest 10k differs in last vendor cell only')
 backup=o/'backup.sqlite';restored=o/'restored.sqlite';exe=app/'Client/CertDesk.Client.exe'
 for cmd in [['--bom-local-backup',str(db),str(backup)],['--bom-local-check',str(backup)],['--bom-local-backup',str(backup),str(restored)],['--bom-local-check',str(restored)]]:
  pr=subprocess.run([str(exe),*cmd],capture_output=True,timeout=60,creationflags=subprocess.CREATE_NO_WINDOW);ok(pr.returncode==0,'actual standalone client direct '+cmd[0])
 ok(get(restored)==get(db),'direct verified backup restored all 10k R1/R2/R3 and entire project list into new file')
 bh=sha(backup);pr=subprocess.run([str(exe),'--bom-local-backup',str(db),str(backup)],capture_output=True,timeout=25,creationflags=subprocess.CREATE_NO_WINDOW);ok(pr.returncode!=0 and sha(backup)==bh,'existing backup never overwritten')
 bad=o/'broken.sqlite';bad.write_bytes(b'not a sqlite database');target=o/'from-bad.sqlite';pr=subprocess.run([str(exe),'--bom-local-backup',str(bad),str(target)],capture_output=True,timeout=15,creationflags=subprocess.CREATE_NO_WINDOW);ok(pr.returncode!=0 and not target.exists(),'corrupt backup rejected; no restored file')
 ok(sha(original)==beforeHash,'original exact benchmark database left untouched')
 result={'candidate':pin['sha'],'computer':socket.gethostname(),'checks':checks,'twoProcesses':receipts,'competingMs':ms,'changes':changes,'backupBytes':backup.stat().st_size};(p/'embedded-concurrency.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),'utf-8');print('embedded two real process conflicts and backup',len(checks),'PASS',ms,flush=True)
finally:
 for q in jobs:
  if q.poll()==None:q.terminate();q.wait(5)
 for f in files:f.close()
