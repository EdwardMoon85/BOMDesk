"""CertDesk December release acceptance. Local, disposable test folders only.
Example: python acceptance.py previous.zip candidate.zip
The only network target is a dynamically chosen 127.0.0.1 port. Never pass company data.
"""
import csv, hashlib, io, json, os, shutil, socket, subprocess, sys, tempfile, threading, time, uuid, zipfile
from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager
from datetime import datetime, timezone
from http.client import HTTPConnection
from pathlib import Path
PREV='512e39ac6c807b486c6a9fbec21d638d00f0bd5ebf620085dad372f8932ea83b'
CUR='c42297b1e96403ed6390ea1210fedc68e1eba1f7600f3ea0f99f2015cfbc0f41'
paths={'CertDesk.Local.exe',*('Client/CertDesk.Client.'+a for a in ('dll','exe','deps.json','runtimeconfig.json')),*('Server/Server.'+a for a in ('dll','exe','deps.json','runtimeconfig.json','staticwebassets.endpoints.json'))}
def sha(v):return hashlib.sha256(v).hexdigest()
def digest(p):return sha(p.read_bytes())
def dump(p,o):p.write_text(json.dumps(o,ensure_ascii=False,indent=2),encoding='utf-8')
def pinset(pkg,expected):
 if expected not in (PREV,CUR) or digest(pkg)!=expected:raise ValueError('unapproved archive digest')
 with zipfile.ZipFile(pkg) as z:
  names=[i.filename for i in z.infolist() if not i.is_dir()]
  if len(names)!=len(paths) or set(names)!=paths:raise ValueError('unexpected inventory')
  return {n:sha(z.read(n)) for n in sorted(names)}
def install(site,pkg,expected):
 manifest=pinset(pkg,expected)
 dest=site/'versions'/expected
 if not dest.exists():
  pending=site/('stage-'+uuid.uuid4().hex);pending.mkdir()
  with zipfile.ZipFile(pkg) as z:
   for n in sorted(manifest):
    p=pending/n;p.parent.mkdir(exist_ok=True);p.write_bytes(z.read(n))
  if {p.relative_to(pending).as_posix():digest(p) for p in pending.rglob('*') if p.is_file()}!=manifest:raise ValueError('installation readback failed')
  dest.parent.mkdir(exist_ok=True);os.replace(pending,dest)
 actual={p.relative_to(dest).as_posix():digest(p) for p in dest.rglob('*') if p.is_file()}
 if actual!=manifest:raise ValueError('installed file mismatch')
 tmp=site/'active.new';tmp.write_text(expected,encoding='ascii');os.replace(tmp,site/'active')
 return dest
def active(site):return site/'versions'/(site/'active').read_text('ascii')
def startsite(target):target.mkdir();(target/'isolated-test-only').write_text('private disposable test created by acceptance.py','ascii')
cases=[]
def check(name,success,detail=None):
 entry=dict(id=name,ok=bool(success),detail=detail);cases.append(entry)
 if not success:raise AssertionError(str(entry))
def port():
 with socket.socket() as s:s.bind(('127.0.0.1',0));return s.getsockname()[1]
def req(n,method,path,data=None):
 c=HTTPConnection('127.0.0.1',n,timeout=20)
 try:
  payload=None if data is None else json.dumps(data,ensure_ascii=False).encode()
  c.request(method,path,payload,{'Content-Type':'application/json; charset=utf-8'});r=c.getresponse();b=r.read()
  try:doc=json.loads(b)
  except (ValueError,UnicodeDecodeError):doc=None
  return r.status,doc,dict((k.lower(),v) for k,v in r.getheaders())
 finally:c.close()
def cli(binary,env,*args,timeout=35):return subprocess.run([str(binary),*map(str,args)],env=env,stdin=subprocess.DEVNULL,capture_output=True,timeout=timeout,creationflags=subprocess.CREATE_NO_WINDOW)
@contextmanager
def serve(binary,db,ins,out,label):
 p=port();env=dict(os.environ,CERTDESK_DB=str(db),CERTDESK_PORT=str(p),CERTDESK_SERVER_INSTANCE_ID=ins,ASPNETCORE_ENVIRONMENT='Production')
 with (out/(label+'-server.log')).open('wb') as log:
  child=subprocess.Popen([str(binary)],cwd=str(binary.parent),env=env,stdin=subprocess.DEVNULL,stdout=log,stderr=log,creationflags=subprocess.CREATE_NO_WINDOW)
  try:
   deadline=time.monotonic()+20
   while time.monotonic()<deadline:
    if child.poll()!=None:raise RuntimeError('server exited '+str(child.returncode))
    try:
     if req(p,'GET','/health')[:2]==(200,{'status':'ok','scope':'local-demo'}):break
    except OSError:pass
    time.sleep(.08)
   else:raise TimeoutError('no isolated health')
   yield p,env
  finally:
   if child.poll()==None:child.terminate()
   child.wait(10)
def main():
 prev,new=map(lambda x:Path(x).resolve(),sys.argv[1:3])
 out=Path(tempfile.mkdtemp(dir=Path(__file__).parent,prefix='run-'));print('evidence='+str(out),flush=True)
 meta={'scope':'Local synthetic Windows x64 only; does NOT establish company auth or networked two-device acceptance','computer':socket.gethostname(),'start':datetime.now(timezone.utc).isoformat(),'fixtures':{'previous':PREV,'candidate':CUR}}
 try:
  manifests={h:pinset(f,h) for f,h in [(prev,PREV),(new,CUR)]};dump(out/'verified-payloads.json',manifests)
  site=out/'review-install';startsite(site);db=out/'synthetic-data'/'qa.sqlite';snap=out/'qa-backup.sqlite';inst=str(uuid.uuid4())
  pristine=install(site,prev,PREV);check('previous-clean-install',active(site)==pristine and len(manifests[PREV])==10)
  fields=['부품번호','품명','제조사','모델명','구분','리비전','도면','수량','단위'];buf=io.StringIO();writer=csv.writer(buf);writer.writerow(fields)
  for i in range(1000):writer.writerow([f'QA-{i:04}',('한글 부품','部品Δ','Sensor, "blue"','Pièce Ö')[i%4],('가상 제조사 A','QA 日本 B')[i%2],f'Q-{1000-i:04}', '구매품','R1',f'QA-{i:04}.dxf',str(i%13+1),'EA'])
  bom=buf.getvalue();payload={'name':'합성 QA 전용 1000행','bom':bom}
  def read(p,pid):
   code,doc,_=req(p,'GET',f'/api/projects/{pid}/parts');check('read-'+str(len(cases)),code==200 and len(doc)==1000);return doc
  with serve(pristine/'Server/Server.exe',db,inst,out,'v1') as (n,env):
   code,result,_=req(n,'POST','/api/projects/import-new',payload);check('previous-import-1000',code==201,code);pid=result['id'];rows=read(n,pid)
   check('previous-1000-unique',len({r['number'] for r in rows})==1000)
  candidate=install(site,new,CUR);check('upgrade-exact',active(site)==candidate and len(manifests[CUR])==10)
  # Exact software only; explicitly do not install synthetic providers into the shipped product.
  standalone=dict(os.environ,CERTDESK_DB=str(out/'never-created'/'unused.sqlite'),CERTDESK_PORT='53719')
  cp=cli(candidate/'Server/Server.exe',standalone,'--check-setup');(out/'preflight.json').write_bytes(cp.stdout);check('official-preflight-fail-closed',cp.returncode==2 and not (out/'never-created').exists(),cp.returncode)
  with serve(candidate/'Server/Server.exe',db,inst,out,'v2') as (n,env):
   rows2=read(n,pid);check('upgrade-retains-exact-1000-rows',rows2==rows)
   check('unicode-and-csv-roundtrip',[(r['number'],r['name'],r['model']) for r in rows2]==[(f'QA-{i:04}',('한글 부품','部品Δ','Sensor, "blue"','Pièce Ö')[i%4],f'Q-{1000-i:04}') for i in range(1000)])
   code,doc,_=req(n,'POST','/api/projects/import-new',payload);check('duplicate-project-choice',code==409 and doc.get('code')=='PROJECT_NAME_EXISTS',code)
   row=rows2[0];url=f"/api/projects/{pid}/parts/{row['id']}";start=threading.Barrier(2)
   def edit(label):
    start.wait(5);return req(n,'PUT',url,{'version':row['version'],'evidence':label,'drawing':'qa-original.dxf','state':'근거 확인'})[0],label
   with ThreadPoolExecutor(max_workers=2) as pool:results=list(pool.map(edit,['synthetic-client-A','synthetic-client-B']))
   check('two-independent-requests-concurrent-one-winner',sorted(i[0] for i in results)==[200,409],results)
   final=read(n,pid);winner=next(label for status,label in results if status==200)
   check('winner-and-version-preserved',final[0]['version']==row['version']+1 and final[0]['evidence']==winner)
   code,doc,_=req(n,'PUT',url,{'version':final[0]['version'],'evidence':'','state':'근거 확인','drawing':''});check('reject-empty-certificate-evidence',code==400,code)
   for name,path in [('catalog-no-company-port',f'/api/connection/v1/{inst}/projects'),('staff-receipt-no-authority',f'/api/projects/{pid}/staff-deliveries/{uuid.uuid4()}/receipt')]:
    code,doc,headers=req(n,'GET',path);check(name,code==503 and 'no-store' in headers.get('cache-control','') and not doc,code)
   cp=cli(candidate/'Server/Server.exe',env,'--backup',snap);check('online-snapshot',cp.returncode==0 and snap.is_file(),cp.returncode)
   cp=cli(candidate/'Server/Server.exe',env,'--check-db',snap);check('fresh-snapshot-readable',cp.returncode==0)
   snapshot_hash=digest(snap);cp=cli(candidate/'Server/Server.exe',env,'--backup',snap);check('refuses-overwrite-existing-backup',cp.returncode!=0 and digest(snap)==snapshot_hash,cp.returncode)
  # Roll back executable, leave database exactly where it was. Upgrade again without data loss.
  install(site,prev,PREV)
  with serve(active(site)/'Server/Server.exe',db,inst,out,'rollback') as (n,env):check('rollback-retains-saved-state',read(n,pid)==final)
  install(site,new,CUR);restored=out/'restored'/'verified.sqlite';restored.parent.mkdir();shutil.copyfile(snap,restored)
  with serve(active(site)/'Server/Server.exe',restored,inst,out,'restore-reconnect') as (n,env):check('fresh-restore-restart-equivalence',read(n,pid)==final and digest(snap)==snapshot_hash)
  corrupt=out/'bad-qa-copy.sqlite';corrupt.write_bytes(b'CertDesk synthetic damaged DB');cp=cli(candidate/'Server/Server.exe',standalone,'--check-db',corrupt);check('corrupt-db-rejected',cp.returncode!=0,cp.returncode)
  bad=out/'unapproved.zip';bad.write_bytes(b'This is a synthetic damaged archive')
  try:install(site,bad,CUR)
  except ValueError as ex:check('damaged-update-refused-active-unchanged',active(site)==candidate,str(ex))
  else:raise AssertionError('corrupt update accepted')
  # Deliberately do not automate uninstall against any host install. Only delete known files in this disposable test root.
  before=digest(db); private=site/'operator.keep';private.write_bytes(b'preserve unknown file')
  for h,man in manifests.items():
   for name,hh in man.items():
    f=site/'versions'/h/name
    if digest(f)!=hh:raise ValueError('uninstall hash mismatch')
    f.unlink()
  (site/'active').unlink();check('remove-payload-only-preserves-db-backup-unknown',not (site/'active').exists() and private.read_bytes()==b'preserve unknown file' and digest(db)==before and digest(snap)==snapshot_hash)
  meta.update(projectRowCount=1000,backupSha=snapshot_hash,completed=True)
 finally:
  meta.update(end=datetime.now(timezone.utc).isoformat(),cases=cases);dump(out/'acceptance.json',meta)
 print('verified',len(cases),'checks',flush=True)
if __name__=='__main__':main()


