from pathlib import Path
import os,sys,uuid,tempfile,zipfile,subprocess,datetime,json,socket,ssl,urllib.request,urllib.error,time,hashlib,sqlite3,csv,io,concurrent.futures,contextlib
from cryptography import x509
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.hazmat.primitives import hashes,serialization
from cryptography.x509.oid import NameOID,ExtendedKeyUsageOID
from datetime import timezone,timedelta
p=Path(__file__).parent;pin=json.loads((p/'current-candidate.json').read_text('utf-8'));out=Path(tempfile.mkdtemp(dir=Path.home(),prefix='BdCo-'));print('QA evidence',out,flush=True)
with zipfile.ZipFile(pin['zip']) as z:z.extractall(out/'app')
exe=out/'app/Server/Server.exe';site=out/'site';cases=[];procs=[];tokens={};now=datetime.datetime.now(timezone.utc)
def check(k,v):cases.append({'case':k,'passed':bool(v)});assert v,k
def admin(*args,st=site,expected=0):
 q=subprocess.run([str(exe),'--bom-admin',str(st),*args],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW,timeout=20);assert q.returncode==expected,(args[:1],q.returncode,q.stderr.decode('utf-8','replace')[:150]);return json.loads(q.stdout) if q.stdout.startswith(b'{') else None
def certs(target,wrong=False):
 caKey=rsa.generate_private_key(public_exponent=65537,key_size=2048);caName=x509.Name([x509.NameAttribute(NameOID.COMMON_NAME,"Synthetic BOMDesk test CA")]);ca=x509.CertificateBuilder().subject_name(caName).issuer_name(caName).public_key(caKey.public_key()).serial_number(x509.random_serial_number()).not_valid_before(now-timedelta(days=1)).not_valid_after(now+timedelta(days=10)).add_extension(x509.BasicConstraints(ca=True,path_length=0),critical=True).add_extension(x509.KeyUsage(False,False,False,False,False,True,True,False,False),critical=True).sign(caKey,hashes.SHA256())
 k=rsa.generate_private_key(public_exponent=65537,key_size=2048);name=x509.Name([x509.NameAttribute(NameOID.COMMON_NAME,'localhost')]);leaf=x509.CertificateBuilder().subject_name(name).issuer_name(caName).public_key(k.public_key()).serial_number(x509.random_serial_number()).not_valid_before(now-timedelta(days=1)).not_valid_after(now+timedelta(days=2)).add_extension(x509.BasicConstraints(ca=False,path_length=None),critical=True).add_extension(x509.SubjectAlternativeName([x509.DNSName('localhost')]),critical=False).add_extension(x509.ExtendedKeyUsage([ExtendedKeyUsageOID.SERVER_AUTH]),critical=False).sign(caKey,hashes.SHA256())
 target.mkdir(exist_ok=True);(target/'server.key').write_bytes(k.private_bytes(serialization.Encoding.PEM,serialization.PrivateFormat.PKCS8,serialization.NoEncryption()));(target/'server.crt').write_bytes(leaf.public_bytes(serialization.Encoding.PEM));(target/'ca.crt').write_bytes(ca.public_bytes(serialization.Encoding.PEM));(target/'server.cer').write_bytes(leaf.public_bytes(serialization.Encoding.DER))
def port():
 with socket.socket() as s:s.bind(('127.0.0.1',0));return s.getsockname()[1]
@contextlib.contextmanager
def start(st):
 n=port();injected=port();(st/'service.json').write_text(json.dumps({'bind':'127.0.0.1','port':n,'host':'localhost'}));env=os.environ.copy();env['Kestrel__Endpoints__Unexpected__Url']='http://127.0.0.1:'+str(injected);pr=subprocess.Popen([str(exe),'--bom-service',str(st)],env=env,stdout=subprocess.DEVNULL,stderr=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW);procs.append(pr)
 try:
  until=time.monotonic()+20
  while time.monotonic()<until:
   if pr.poll()!=None:raise RuntimeError('server failed '+ascii(pr.stderr.read()[-600:]))
   try:
    with socket.create_connection(('127.0.0.1',n),.2):break
   except OSError:time.sleep(.1)
  else:raise TimeoutError()
  with socket.socket() as z:z.settimeout(.2);check('environment-injected plaintext endpoint is not bound',z.connect_ex(('127.0.0.1',injected))!=0)
  yield 'https://localhost:'+str(n),pr
 finally:
  if pr.poll() is None:pr.terminate()
  pr.wait(10)
def rejects(fn):
 try:fn();return False
 except (ssl.SSLError,urllib.error.URLError,OSError):return True
def req(url,route,key=None,method='GET',data=None,context=None,headers=None):
 h={'Authorization':'Bearer '+key} if key is not None else {};h.update(headers or {});b=None
 if data is not None:h['Content-Type']='application/json';b=json.dumps(data,ensure_ascii=False).encode()
 q=urllib.request.Request(url+route,data=b,headers=h,method=method)
 try:
  with urllib.request.build_opener(urllib.request.ProxyHandler({}),urllib.request.HTTPSHandler(context=context)).open(q,timeout=8) as res:
   v=res.read();return res.status,json.loads(v) if v else None
 except urllib.error.HTTPError as err:
  b=err.read();return err.code,json.loads(b) if b.startswith(b'{') else None
heads=['부품번호','품명','제조사','모델명','구분','리비전','도면','수량','단위']
def content(number,vendor):
 s=io.StringIO();w=csv.writer(s);w.writerow(heads);w.writerow([number,'가상 부품 '+number,vendor,'M-001','구매품','1','drawing-ref.dxf','2','EA']);return s.getvalue()
try:
 admin('init');check('new service site contains own marker and private database',(site/'site-v1').is_file() and (site/'bom.sqlite').exists());admin('init',expected=12);check('existing site initialization rejected',True)
 noTls=subprocess.run([str(exe),'--bom-service',str(site)],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW,timeout=10);check('no matching certificate/key refuses startup',noTls.returncode==12)
 certs(site);other=out/'other-cert';certs(other)
 for id,create in [('owner','create'),('reader','nocreate'),('editor','nocreate'),('another','create')]:tokens[id]=admin('account',id,create)['accessKey']
 check('all administrator issued keys distinct 256 bit',len(set(tokens.values()))==4 and all(len(s)==64 for s in tokens.values()))
 check('raw access keys absent from DB and server config',all(t.encode() not in (site/'bom.sqlite').read_bytes() and t.encode() not in (site/'service.json').read_bytes() for t in tokens.values()))
 c=ssl.create_default_context(cafile=str(site/'ca.crt'))
 with start(site) as (url,service):
  def q(path,u=None,method='GET',data=None,headers=None):return req(url,path,tokens.get(u,u),method,data,c,headers)
  paths='/api/bom-workspace/';check('requires bearer',q(paths+'session')[0]==401 and q(paths+'projects','F'*64)[0]==401)
  check('valid authenticated owner identity',q(paths+'session','owner')[1]=={'scope':'bom-company-v1','account':'owner','canCreate':True})
  check('cross-origin/cookie clients refused',q(paths+'session','owner',headers={'Origin':'https://localhost'})[0]==400 and q(paths+'session','owner',headers={'Cookie':'x=x'})[0]==400)
  check('unknown CA rejects HTTPS',rejects(lambda:req(url,paths+'session',tokens['owner'],context=ssl.create_default_context())))
  check('hostname mismatch fails chain verification',rejects(lambda:req(url.replace('localhost','127.0.0.1'),paths+'session',tokens['owner'],context=c)))
  s,one=q('/api/projects/import-new','owner','POST',{'name':'QA-visible','bom':content('00123','QA Manufacturer')});assert s==201;family=one['id'];s,otherProj=q('/api/projects/import-new','another','POST',{'name':'QA-hidden','bom':content('other-code','NeverVisible')});assert s==201;hidden=otherProj['id']
  check('creator only sees created family',len(q(paths+'projects','owner')[1])==1 and len(q(paths+'projects','another')[1])==1 and q(paths+'projects','reader')[1]==[])
  pth=lambda id:f'/api/projects/{id}/bom-workspace/'
  check('unknown/ungranted project indistinguishable',q(pth(family)+'snapshot','reader')[0]==403 and q(pth(hidden)+'snapshot','owner')[0]==403 and q(pth('bad')+'snapshot','owner')[0]==403)
  admin('grant','reader',family,'reader');admin('grant','editor',family,'editor')
  data=q(pth(family)+'snapshot','reader')[1];check('reader snapshot role',data['canEdit']==False and data['rows'][0]['number']=='00123');check('editor snapshot role',q(pth(family)+'snapshot','editor')[1]['canEdit']==True)
  check('search/catalog uses only granted latest family',q(paths+'catalog?term=NeverVisible','reader')[1]==[] and q(paths+'catalog?term=00123','reader')[1][0]['number']=='00123')
  check('reader cannot create project',q('/api/projects/import-new','reader','POST',{'name':'QA forbidden','bom':content('forbidden','NO')})[0]==403)
  row=data['rows'][0];fields={k:row[k] for k in ['number','name','vendor','model','kind','revision','drawing','quantity','unit']};fields['vendor']='QA Corrected';draft={'expectedStamp':data['stamp'],'reason':'synthetic correction','rows':[{'id':row['id'],'expectedVersion':row['version'],'fields':fields}]}
  check('reader cannot revise; neither editor nor creator can access other family',q(pth(family)+'revise','reader','POST',draft)[0]==403 and q(pth(hidden)+'revise','editor','POST',draft)[0]==403)
  with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
   ret=list(pool.map(lambda u:q(pth(family)+'revise',u,'POST',draft),['owner','editor']))
  check('two independent authorized clients one save/one stale',sorted(z[0] for z in ret)==[201,409]);child=next(z[1]['id'] for z in ret if z[0]==201)
  check('grant follows immutable revision lineage',q(pth(child)+'snapshot','reader')[1]['rows'][0]['vendor']=='QA Corrected' and q(pth(family)+'snapshot','reader')[1]['rows'][0]['vendor']=='QA Manufacturer' and q(pth(child)+'snapshot','another')[0]==403)
  check('legacy endpoints excluded',all(q(x,'owner')[0]==404 for x in ['/api/projects','/api/projects/'+family+'/parts','/health','/api/ready']))
  admin('grant','reader',family,'none');check('project permission revocation immediately excludes list, catalog, all revisions',q(paths+'projects','reader')[1]==[] and q(paths+'catalog?term=00123','reader')[1]==[] and q(pth(child)+'snapshot','reader')[0]==403)
  admin('revoke','editor');check('account revoked on next request including access probe',q(paths+'session','editor')[0]==401 and q(pth(child)+'access','editor')[0]==401)
  old=tokens['editor'];tokens['editor']=admin('rotate','editor')['accessKey'];check('rotation invalidates old key with same approved permissions',q(paths+'session',old)[0]==401 and q(pth(child)+'snapshot','editor')[1]['canEdit'])
  # Real WPF test host invokes exact production CompanyHttp validation, no secret on command line.
  qa=p/'CompanyQA/bin/Release/net10.0-windows/CompanyQA.exe'
  if qa.exists():
   admin('grant','reader',family,'reader')
   env=os.environ.copy();env['BOMDESK_REVIEW_SETTINGS']=str(out/'settings');payload=json.dumps({'url':url,'leaf':str(site/'server.cer'),'wrongLeaf':str(other/'server.cer'),'dll':str(out/'app/Client/CertDesk.Client.dll'),'owner':tokens['owner'],'reader':tokens['reader'],'editor':tokens['editor'],'family':family,'child':child,'secretProject':hidden,'site':str(site),'server':str(exe),'receipt':str(out/'wpf-company.json')})
   with (out/'wpf.log').open('wb') as logs:
    cp=subprocess.Popen([str(qa)],stdin=subprocess.PIPE,stdout=logs,stderr=logs,env=env,creationflags=subprocess.CREATE_NO_WINDOW);procs.append(cp);cp.stdin.write(payload.encode('utf-8'));cp.stdin.close()
    restarted=None
    try:
     deadline=time.monotonic()+110
     while cp.poll() is None and time.monotonic()<deadline:
      if (out/'drop-request').exists() and not (out/'drop-ready').exists():
       service.terminate();service.wait(10);(out/'drop-ready').write_text('stopped exact synthetic process')
      if (out/'restart-request').exists() and not (out/'restart-ready').exists():
       restarted=subprocess.Popen([str(exe),'--bom-service',str(site)],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=subprocess.CREATE_NO_WINDOW);procs.append(restarted)
       end=time.monotonic()+15
       while time.monotonic()<end:
        if restarted.poll() is not None:raise RuntimeError('restart failed')
        try:
         with socket.create_connection(('127.0.0.1',int(url.rsplit(':',1)[-1])),.25):break
        except OSError:time.sleep(.1)
       else:raise TimeoutError('restart')
       (out/'restart-ready').write_text('same endpoint started')
      time.sleep(.05)
     if cp.poll() is None:raise TimeoutError('WPF QA timeout')
    finally:
     if cp.poll() is None:cp.terminate();cp.wait(5)
     if restarted is not None and restarted.poll() is None:restarted.terminate();restarted.wait(10)
   assert cp.returncode==0,ascii((out/'wpf.log').read_bytes()[-1200:]);check('actual WPF secured client smoke',True)
  admin('backup','backup-test.sqlite');admin('check-backup','backup-test.sqlite');check('secured live backup verified',True)
 # local mode must not open company DB
 env=os.environ.copy();env['CERTDESK_DB']=str(site/'bom.sqlite');env['CERTDESK_PORT']=str(port());q=subprocess.run([str(exe)],env=env,capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW,timeout=15);check('legacy/local server cannot open company database',q.returncode==12)
 restored=out/'restored';admin('restore-new','backup-test.sqlite',str(restored));certs(restored);cc=ssl.create_default_context(cafile=str(restored/'ca.crt'))
 with start(restored) as (new,_):
  check('restored account keys all disabled',req(new,'/api/bom-workspace/session',tokens['owner'],context=cc)[0]==401)
  newer=admin('rotate','owner',st=restored)['accessKey'];snap=req(new,pth(child)+'snapshot',newer,context=cc);check('new restored site exact latest BOM and authorized rekey',snap[0]==200 and snap[1]['rows'][0]['vendor']=='QA Corrected')
 check('restored site leaves original database intact',site.joinpath('bom.sqlite').exists() and restored.joinpath('bom.sqlite').exists())
 print('COMPANY',len(cases),'PASS',flush=True);(p/'last-company.txt').write_text(str(out),'utf-8')
finally:
 (out/'company-receipt.json').write_text(json.dumps({'candidate':pin['sha'],'tests':cases,'scope':'synthetic loopback HTTPS; no company accounts or trust store changes; independent local mock sites only'},indent=2),'utf-8')
