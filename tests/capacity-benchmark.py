from pathlib import Path
import openpyxl as x,threading,time,ctypes
from ctypes import wintypes
p=Path(__file__).resolve().parent;helper=(p/'company_acceptance.py').read_text('utf-8');split=helper.index('\ntry:\n admin(');exec(compile(helper[:split],str(p/'company_acceptance.py'),'exec'))
mode='new' if '--expect10k' in sys.argv else 'baseline';results=[];allchecks=[]
def ok(v,s):allchecks.append({'case':s,'pass':bool(v)});assert v,s
def make(n,d,bad=False):
 wb=x.Workbook(write_only=True);sheet=wb.create_sheet('BOM');sheet.append(heads);bb=io.StringIO();writer=csv.writer(bb);writer.writerow(heads);rows=[]
 for i in range(1,n+1):
  num='00123' if i==1 else '123' if i==2 else '1234567890123456' if i==3 else f'{i:06}'
  row=[num,('한국 조립, "센서"','部品Δ','Pièce E','Fixture')[i%4], 'QA Factory',f'M-{i:06}', '구매품' if i%2 else '제작품','R01',f'QA-DWG-{i:06}',str((i%9)+1),'EA'];rows.append(row);sheet.append(row);writer.writerow(row)
 wb.save(d/'input.xlsx');return rows,bb.getvalue()
try:
 admin('init');certs(site);tokens['maker']=admin('account','maker','create')['accessKey'];ctx=ssl.create_default_context(cafile=str(site/'ca.crt'))
 with start(site) as (url,proc):
  def q(path,method='GET',data=None):return req(url,path,tokens['maker'],method,data,ctx)
  for n in (1000,5000,10000):
   d=out/str(n);d.mkdir();original,csvtext=make(n,d);name='QA capacity '+str(n)+' '+mode;baselineCount=len(q('/api/bom-workspace/projects')[1]);peak=[0];stop=threading.Event()
   def memory():
    class Counter(ctypes.Structure):
     _fields_=[("cb",wintypes.DWORD),("faults",wintypes.DWORD)]+[(k,ctypes.c_size_t) for k in ["peakWorkingSet","workingSet","quotaPeakPaged","quotaPaged","quotaPeakNonPaged","quotaNonPaged","pagefile","peakPagefile","privateUsage"]]
    k=ctypes.windll.kernel32;k.OpenProcess.argtypes=[wintypes.DWORD,wintypes.BOOL,wintypes.DWORD];k.OpenProcess.restype=wintypes.HANDLE
    k.CloseHandle.argtypes=[wintypes.HANDLE];h=k.OpenProcess(0x0400|0x0010,False,proc.pid)
    if not h:return
    api=ctypes.windll.psapi.GetProcessMemoryInfo;api.argtypes=[wintypes.HANDLE,ctypes.POINTER(Counter),wintypes.DWORD];api.restype=wintypes.BOOL
    try:
     while not stop.is_set():
      c=Counter();c.cb=ctypes.sizeof(c)
      if api(h,ctypes.byref(c),c.cb):peak[0]=max(peak[0],c.peakWorkingSet)
      stop.wait(.05)
    finally:k.CloseHandle(h)
   watcher=threading.Thread(target=memory);watcher.start();env=os.environ.copy();env['BOMDESK_REVIEW_SETTINGS']=str(d/'prefs')
   data=json.dumps({'url':url,'key':tokens['maker'],'leaf':str(site/'server.cer'),'dll':str(out/'app/Client/CertDesk.Client.dll'),'rows':n,'dir':str(d),'name':name,'quiet':('--quiet' in sys.argv),'mustPass':mode=='new' or n==1000},ensure_ascii=False)
   t0=time.perf_counter()
   try:cp=subprocess.run([str(p/'CapacityQA/bin/Release/net10.0-windows/CapacityQA.exe')],input=data.encode('utf-8'),capture_output=True,env=env,timeout=180,creationflags=subprocess.CREATE_NO_WINDOW)
   finally:stop.set();watcher.join()
   (d/'wpf.log').write_bytes(cp.stdout+cp.stderr);print(n,'WPF exit',cp.returncode,ascii((cp.stdout+cp.stderr)[-350:]),flush=True);r=json.loads((d/'wpf-receipt.json').read_text('utf-8'));r.update(clientWholeRunMs=(time.perf_counter()-t0)*1000,serverPeakWorkingSetBytes=peak[0],sourceXlsxBytes=(d/'input.xlsx').stat().st_size,csvChars=len(csvtext),csvUtf8Bytes=len(csvtext.encode('utf-8')),sourceXmlBytes=sum(x.file_size for x in zipfile.ZipFile(d/'input.xlsx').infolist()),processStatus=cp.returncode)
   results.append(r)
   if cp.returncode:raise RuntimeError('actual WPF capacity flow failed at '+str(n))
   if not r['accepted']:
    ok(len(q('/api/bom-workspace/projects')[1])==baselineCount,f'{n} failed WPF import makes no partial project')
    t=time.perf_counter();status,_=q('/api/projects/import-new','POST',{'name':name+'-direct','bom':csvtext});r['directRejectedStatus']=status;r['directMs']=(time.perf_counter()-t)*1000;ok(status in (400,413) and len(q('/api/bom-workspace/projects')[1])==baselineCount,f'{n} direct API rejects with no partial project')
   else:
    wb=x.load_workbook(d/'export.xlsx',read_only=True);actual=list(wb.active.values);wb.close();actual=[['' if v is None else str(v) for v in row] for row in actual];expected=[['Part number','Part name','Manufacturer','Model','Type','Revision','Drawing','Quantity','Unit']]+[row[:4]+[{'구매품':'Buy','제작품':'Fab'}[row[4]]]+row[5:] for row in original] if mode=='new' else [heads]+original;changes=[(i,k,l,c) for i,(a0,b0) in enumerate(zip(expected,actual)) for k,(l,c) in enumerate(zip(a0,b0)) if l!=c]
    ok(len(actual)==n+1 and changes==[(n,2,'QA Factory','QA Last Correction')],f'{n} openpyxl independent exact Excel roundtrip only last manufacturer changed');r['independentFieldsChecked']=(n+1)*9;r['changedFields']=changes
    ok(len(q('/api/bom-workspace/projects')[1])==baselineCount+1,f'{n} only one completed family, not two separate projects')
   if mode=='new':ok(r['accepted'],f'new candidate supports {n} rows without split')
  if mode=='new':
   d=out/'boundary';d.mkdir();_,over=make(10001,d);count0=len(q('/api/bom-workspace/projects')[1]);status,_=q('/api/projects/import-new','POST',{'name':'overflow-10001','bom':over});ok(status==400 and len(q('/api/bom-workspace/projects')[1])==count0,'10001 row API hard limit, no partial project')
   # Valid text count limit plus invalid late input: no partially committed draft.
   rows=list(csv.reader(io.StringIO(over)))[:10001];rows[-1][1]='';bad=io.StringIO();csv.writer(bad).writerows(rows);status,_=q('/api/projects/import-new','POST',{'name':'late-invalid-name','bom':bad.getvalue()});ok(status==400 and len(q('/api/bom-workspace/projects')[1])==count0,'invalid last row rejects entire import transaction')
   latest=next(z for z in q('/api/bom-workspace/projects')[1] if z['rowCount']==10000);doc=q(f"/api/projects/{latest['id']}/bom-workspace/snapshot")[1];fields=['number','name','vendor','model','kind','revision','drawing','quantity','unit'];draft={'expectedStamp':doc['stamp'],'reason':'over-cap draft','rows':[{'id':r['id'],'expectedVersion':r['version'],'fields':{k:r[k] for k in fields}} for r in doc['rows']]};draft['rows'].append({'id':'','expectedVersion':0,'fields':dict(draft['rows'][-1]['fields'],number='OVER10001')})
   status,_=q(f"/api/projects/{latest['id']}/bom-workspace/revise",'POST',draft);ok(status==400 and q(f"/api/projects/{latest['id']}/bom-workspace/snapshot")[1]['rows']==doc['rows'],'10001 row draft rejected atomically and current revision equal')
   draft['rows'].pop()
   for r in draft['rows']:r['fields']['name']='X'*500
   status,_=q(f"/api/projects/{latest['id']}/bom-workspace/revise",'POST',draft);ok(status==400 and q(f"/api/projects/{latest['id']}/bom-workspace/snapshot")[1]['rows']==doc['rows'],'within row cap but over canonical text budget rejects whole draft')
   overtext=list(csv.reader(io.StringIO(over)))[:10001]
   for row in overtext[1:]:row[1]='X'*500
   huge=io.StringIO();csv.writer(huge).writerows(overtext);status,_=q('/api/projects/import-new','POST',{'name':'over-text-budget','bom':huge.getvalue()});ok(status==400 and len(q('/api/bom-workspace/projects')[1])==count0,'aggregate character ceiling rejects whole import')
   import http.client
   host='localhost';port0=int(url.rsplit(':',1)[-1]);conn=http.client.HTTPSConnection(host,port0,context=ctx,timeout=5);conn.putrequest('POST',f"/api/projects/{latest['id']}/bom-workspace/revise");conn.putheader('Authorization','Bearer '+tokens['maker']);conn.putheader('Content-Type','application/json');conn.putheader('Content-Length',str(6*4000000+10000*512+4096+1));conn.endheaders();rsp=conn.getresponse();ok(rsp.status==413,'declared over-limit draft HTTP body rejected before upload');rsp.close();conn.close()
   for row in results:
    ok(row['timingMs']['importUiMs']<15000 and row['timingMs']['saveRevisionUiMs']<15000,'bounded import/save time '+str(row['target']))
    ok(row['clientPeakWorkingSetBytes']<1200*1024*1024 and row['serverPeakWorkingSetBytes']<400*1024*1024,'bounded measured client/server peak memory '+str(row['target']))

 print(mode,'checks',len(allchecks),'PASS',flush=True)
finally:
 report={'mode':mode,'candidate':pin['sha'],'computer':socket.gethostname(),'data':'synthetic one XLSX per size; actual WPF→licensed local HTTPS service, no actual company network','results':results,'checks':allchecks};(out/'capacity-report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),'utf-8');(p/('last-capacity-'+mode+'.txt')).write_text(str(out),'utf-8')
