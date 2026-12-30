from pathlib import Path
import os,hashlib,zipfile,json,subprocess,tempfile,sys
p=Path(__file__).parent;j=json.loads((p/'current-candidate.json').read_text('utf-8'));d=p/'Delivery';o=Path(tempfile.mkdtemp(prefix='BdLogin-',dir=Path.home()));print('login real evidence',o,flush=True)
with zipfile.ZipFile(j['zip']) as z:z.extractall(o/'app')
env=os.environ.copy();env['BOMDESK_REVIEW_SETTINGS']=str(o/'prefs');qa=p/'LoginQA/bin/Release/net10.0-windows/LoginQA.exe'
for mode in ['setup','check','check2']:
 q=subprocess.run([str(qa),str(o/'app/Client/CertDesk.Client.dll'),str(o),mode,*(['--quiet'] if '--quiet' in sys.argv else [])],env=env,capture_output=True,timeout=30,creationflags=subprocess.CREATE_NO_WINDOW);(o/(mode+'.log')).write_bytes(q.stdout+q.stderr);print(mode,q.returncode,ascii((q.stdout+q.stderr)[-380:]),flush=True);q.check_returncode()
prefs=list((o/'prefs').glob('*'));assert all(f.name in ('language-v1.json','theme-v1.json') for f in prefs) and len(prefs)==2
assert all('invalid.example' not in f.read_text('utf-8') and 'B'*64 not in f.read_text('utf-8') for f in prefs)
for k in ['ko-light','ko-dark','en-light','en-dark']:assert (o/('login-'+k+'.png')).exists()
(p/'last-login.txt').write_text(str(o),'utf-8');print('login real all combinations / persistence / no credential settings PASS',flush=True)
