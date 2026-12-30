import os,socket,tempfile,subprocess,json,time,urllib.request,urllib.error,pathlib,sys
from contextlib import contextmanager
def call(url,method='GET',data=None):
    req=urllib.request.Request(url,data=None if data is None else json.dumps(data).encode(),method=method,headers={'Content-Type':'application/json'})
    try:r=urllib.request.urlopen(req,timeout=3)
    except urllib.error.HTTPError as e:r=e
    with r:
        raw=r.read()
        return r.status,json.loads(raw) if raw else None
@contextmanager
def start(db,dotnet,dll,folder):
    with socket.socket() as sock:
        sock.bind(('127.0.0.1',0))
        port=sock.getsockname()[1]
    env=dict(os.environ,CERTDESK_DB=str(db),CERTDESK_PORT=str(port))
    url=f'http://127.0.0.1:{port}'
    with open(folder/'api.log','ab') as log:
        p=subprocess.Popen([dotnet,dll],env=env,stdout=log,stderr=log,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        try:
            for _ in range(60):
                if p.poll() is not None:raise RuntimeError('server exited')
                try:
                    if call(url+'/health')[0]==200:break
                except OSError:pass
                time.sleep(.15)
            else:raise RuntimeError('server not ready')
            yield url
        finally:
            if p.poll() is None:
                p.terminate()
                p.wait(timeout=10)
bom='\ubd80\ud488\ubc88\ud638,\ud488\uba85,\uc81c\uc870\uc0ac,\ubaa8\ub378\uba85,\uad6c\ubd84,\ub9ac\ube44\uc804,\ub3c4\uba74\nP-1,"\uc804\uc6d0, 24 V",Demo Electric,X-100-A,\uad6c\ub9e4\ud488,A,\nP-1,"\uc804\uc6d0, 24 V",Demo Electric,X-100-A,\uad6c\ub9e4\ud488,A,\nP-2,\ube0c\ub798\ud0b7,,,\uc81c\uc791\ud488,B,BRACKET.SLDDRW\nP-3,\uc804\uc6d0,Demo Electric,X-100-B,\uad6c\ub9e4\ud488,A,'
with tempfile.TemporaryDirectory(prefix='certdesk-smoke-') as tmp:
    folder=pathlib.Path(tmp);db=folder/'smoke.db';dotnet,dll=sys.argv[1:3]
    try:
        with start(db,dotnet,dll,folder) as u:
            s,project=call(u+'/api/projects','POST',{'name':'DEMO-01','bom':bom})
            assert s==201,f'Expected BOM import 201, got {s}'
            assert call(u+'/api/projects')[1]==[project]
            base=u+'/api/projects/'+project['id']+'/parts'
            s,rows=call(base);assert s==200 and len(rows)==3
            assert {x['model'] for x in rows}=={'X-100-A','X-100-B',''}
            r=next(x for x in rows if x['number']=='P-1');assert r['name']=='\uc804\uc6d0, 24 V'
            sel=base+'/'+r['id'];other=base+'/'+next(x['id'] for x in rows if x['number']=='P-3')
            assert call(sel,'PUT',{'version':1,'evidence':'','drawing':'','state':'\uadfc\uac70 \ud655\uc778'})[0]==400
            update={'version':1,'evidence':'DEMO_EVIDENCE.pdf p.2','drawing':'','state':'\uadfc\uac70 \ud655\uc778'}
            assert call(sel,'PUT',update)[0]==200
            assert call(sel,'PUT',dict(update,evidence='Stale edit'))[0]==409
            assert call(other,'PUT',{'version':1,'evidence':'','drawing':'','state':'\uacf5\uae09\uc0ac \uc694\uccad'})[0]==200
            assert call(u+'/api/projects','POST',{'name':'BAD','bom':'a,b\n1,2'})[0]==400
            assert call(base.replace(project['id'],'missing'))[0]==404
            backup=folder/'backup.db'
            try:
                b=subprocess.run([dotnet,dll,'--backup',str(backup)],env=dict(os.environ,CERTDESK_DB=str(db)),capture_output=True,timeout=5)
            except subprocess.TimeoutExpired:raise AssertionError('Backup command did not finish') from None
            assert b.returncode==0 and backup.exists(),f'Expected verified backup file; exit={b.returncode}; {b.stderr!r}'
            repeat=subprocess.run([dotnet,dll,'--backup',str(backup)],env=dict(os.environ,CERTDESK_DB=str(db)),capture_output=True,timeout=5)
            assert repeat.returncode!=0,'Backup may not overwrite'
        verified=subprocess.run([dotnet,dll,'--check-db',str(backup)],capture_output=True,timeout=5)
        assert verified.returncode==0,f'Snapshot check failed: {verified.stderr!r}'
        for path in (db,backup):
            with start(path,dotnet,dll,folder) as u:
                s,rows=call(u+'/api/projects/'+project['id']+'/parts');assert s==200 and len(rows)==3
                r=next(x for x in rows if x['number']=='P-1')
                assert r['evidence']=='DEMO_EVIDENCE.pdf p.2' and r['version']==2
        print('PASS: BOM, duplicate and suffix, conflict, restart, live backup and isolated restore.')
    except Exception:
        print((folder/'api.log').read_text('utf-8',errors='replace')[-2400:])
        raise
