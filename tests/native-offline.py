from pathlib import Path
import os,sys,ctypes,subprocess,time,socket,tempfile,zipfile,json,sqlite3,hashlib,threading
from ctypes import wintypes as w
p=Path(__file__).parent;meta=json.loads((p/'current-candidate.json').read_text());old='512e39ac6c807b486c6a9fbec21d638d00f0bd5ebf620085dad372f8932ea83b';e=p/'evidence';e.mkdir(exist_ok=True)
helper=Path(os.environ['BOMDESK_QA_HELPER_DIR']).resolve(strict=True);sys.path.insert(0,str(helper));from wpf_acceptance import print_window
k=ctypes.windll.kernel32;u=ctypes.windll.user32
k.CreateToolhelp32Snapshot.argtypes=[w.DWORD,w.DWORD];k.CreateToolhelp32Snapshot.restype=w.HANDLE;k.CloseHandle.argtypes=[w.HANDLE]
class Proc(ctypes.Structure):
 _fields_=[('dwSize',w.DWORD),('cntUsage',w.DWORD),('pid',w.DWORD),('heap',ctypes.c_size_t),('module',w.DWORD),('threads',w.DWORD),('parent',w.DWORD),('priority',w.LONG),('flags',w.DWORD),('name',ctypes.c_wchar*260)]
k.Process32FirstW.argtypes=[w.HANDLE,ctypes.POINTER(Proc)];k.Process32NextW.argtypes=k.Process32FirstW.argtypes
def descendants(root):
 snap=k.CreateToolhelp32Snapshot(2,0);s=Proc();s.dwSize=ctypes.sizeof(s);items={}
 try:
  v=k.Process32FirstW(snap,ctypes.byref(s))
  while v:items[s.pid]=(s.parent,s.name);v=k.Process32NextW(snap,ctypes.byref(s))
 finally:k.CloseHandle(snap)
 pids={root}
 for _ in range(16):
  new=pids|{a for a,(b,n) in items.items() if b in pids}
  if new==pids:break
  pids=new
 return {pid:items[pid][1] for pid in pids if pid in items}
def listener_pids():
 table=ctypes.windll.iphlpapi.GetExtendedTcpTable;table.argtypes=[ctypes.c_void_p,ctypes.POINTER(w.ULONG),w.BOOL,w.ULONG,ctypes.c_int,w.ULONG];table.restype=w.DWORD;rows=[]
 import struct
 for af,row,off in [(2,24,20),(23,56,52)]:
  size=w.ULONG();ret=table(None,ctypes.byref(size),False,af,3,0)
  if ret not in [0,122]:raise RuntimeError('TCP table read failed')
  if size.value==0:continue
  buf=ctypes.create_string_buffer(size.value)
  if table(buf,ctypes.byref(size),False,af,3,0)!=0:raise RuntimeError('TCP listeners read failed')
  count=struct.unpack_from('<I',buf.raw,0)[0]
  for i in range(count):rows.append(struct.unpack_from('<I',buf.raw,4+i*row+off)[0])
 return set(rows)
def is_free():
 with socket.socket() as s:s.settimeout(.15);return s.connect_ex(('127.0.0.1',51873))!=0
def windows(pidset):
 out=[];CB=ctypes.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
 @CB
 def each(h,_):
  pid=w.DWORD();u.GetWindowThreadProcessId(h,ctypes.byref(pid))
  if pid.value in pidset and u.IsWindowVisible(h):
   buf=ctypes.create_unicode_buffer(500);u.GetWindowTextW(h,buf,500)
   if 'BOMDesk' in buf.value:out.append((h,pid.value,buf.value))
  return True
 u.EnumWindows(each,0);return out
def await_window(proc):
 end=time.monotonic()+30
 while time.monotonic()<end:
  if proc.poll()!=None:raise RuntimeError('launcher exited: '+str(proc.returncode))
  child=descendants(proc.pid);w0=windows(set(child))
  if w0:return w0[0]
  time.sleep(.12)
 raise TimeoutError('native WPF')
def close(proc):
 if proc.poll()!=None:return
 for h,_,_ in windows(set(descendants(proc.pid))):u.PostMessageW(h,0x10,0,0)
 try:proc.wait(12)
 except subprocess.TimeoutExpired:proc.terminate();proc.wait(5)
def launch(kit,name):
 return subprocess.Popen([str(kit/name)],cwd=kit,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,stdin=subprocess.DEVNULL,creationflags=subprocess.CREATE_NO_WINDOW)
def invoke(hwnd,aid):
 script="""
Add-Type -AssemblyName UIAutomationClient; Add-Type -AssemblyName UIAutomationTypes;
$z=[Windows.Automation.AutomationElement]::FromHandle([IntPtr]HANDLE);
$el=$z.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'AUTOID'));
if($null -eq $el){throw 'Button missing'}; $pattern=$el.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern);$pattern.Invoke();
""".replace('HANDLE',str(hwnd)).replace('AUTOID',aid)
 cp=subprocess.run(['powershell.exe','-NoProfile','-NonInteractive','-Command',script],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW,timeout=12);assert cp.returncode==0,ascii(cp.stderr[-230:])
def count_db(db):
 with sqlite3.connect(str(db)+'?mode=ro',uri=False) as c:pass
def read_db(db):
 with sqlite3.connect(db.as_uri()+'?mode=ro',uri=True) as c:return c.execute('select count(*) from projects').fetchone()[0],c.execute('select count(*) from parts').fetchone()[0],c.execute("select count(*) from sqlite_schema where name='bd_company_v1'").fetchone()[0]
def wait_db(db,expected=None):
 until=time.monotonic()+15
 while time.monotonic()<until:
  try:
   a=read_db(db)
   if expected is None or a[0]>=expected:return a
  except sqlite3.Error:pass
  time.sleep(.1)
 raise TimeoutError('DB state')
kits=Path(tempfile.mkdtemp(prefix='BdOff-',dir=Path.home()));print(kits,flush=True);assert is_free(),'default port already in use; leave user service alone';records=[];jobs=[]
try:
 if '--baseline' in sys.argv:
  k0=kits/'old';k0.mkdir()
  with zipfile.ZipFile(p/'baseline-operator.zip') as z:
   for n in ['BOMDesk.Review.exe','BOMDesk.Review.dll','BOMDesk.Review.deps.json','BOMDesk.Review.runtimeconfig.json','candidate-x64.zip','previous-x64.zip']:(k0/n).write_bytes(z.read(n))
  j=launch(k0,'BOMDesk.Review.exe');jobs.append(j);h,_,_=await_window(j);ch=descendants(j.pid);owned=listener_pids()&set(ch);assert any(ch.get(i,'')=='Server.exe' for i in owned) and not is_free()
  records.append({'build':old,'defaultHttpListener':True,'ownedProcesses':list(ch.values()),'listenerOwnedBy':list(owned)});close(j);assert is_free()
 k1=kits/'new';k1.mkdir()
 for n in ['BOMDesk.exe','BOMDesk.Review.exe','BOMDesk.Review.dll','BOMDesk.Review.deps.json','BOMDesk.Review.runtimeconfig.json','candidate-x64.zip','previous-x64.zip']: (k1/n).write_bytes((p/'Delivery'/n).read_bytes())
 # Prove the app cannot depend on the historic port: a private test socket occupies it, no connection is accepted.
 got=[];stop=threading.Event()
 with socket.socket() as trap:
  trap.bind(('127.0.0.1',51873));trap.listen();trap.settimeout(.1)
  def monitor():
   while not stop.is_set():
    try:s,_=trap.accept();got.append(True);s.close()
    except TimeoutError:pass
  watch=threading.Thread(target=monitor);watch.start()
  try:
   j1=launch(k1,'BOMDesk.exe');jobs.append(j1);h1,pid1,title1=await_window(j1);db=k1/'review-sites/Review01/data/local-review.sqlite';assert wait_db(db)==(0,0,0)
   j2=launch(k1,'BOMDesk.exe');jobs.append(j2);h2,pid2,title2=await_window(j2);assert pid1!=pid2
   for j in [j1,j2]:
    ch=descendants(j.pid);assert 'Server.exe' not in ch.values() and not(listener_pids()&set(ch)),ch
   invoke(h1,'SampleBtn');dbState=wait_db(db,1);assert dbState[0]==1 and dbState[1]>=10 and dbState[2]==0
   invoke(h2,'RefreshBtn');time.sleep(.4);print_window(h2,e/'native-two-instance-local.png')
   records.append({'build':meta['sha'],'twoNativeClients':[pid1,pid2],'noOwnedListeners':True,'noServerChild':True,'sameLocalDatabase':dbState,'historicalPortTrapConnections':len(got),'scope':'local user data separated; synthetic'})
   assert not got
   close(j1);close(j2);assert j1.returncode==j2.returncode==0
   restart=launch(k1,'BOMDesk.exe');jobs.append(restart);h,pr,title=await_window(restart);time.sleep(.4);assert read_db(db)==dbState and not(listener_pids()&set(descendants(restart.pid))) and not got
   print_window(h,e/'native-local-restart.png');records.append({'nativeRestartPersisted':True,'dbState':dbState,'noFallback':True});close(restart)
  finally:stop.set();watch.join()
 assert is_free();(e/'native-offline.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),'utf-8');print('native local standalone two processes and restart no HTTP PASS',flush=True)
finally:
 for pr in jobs:
  if pr.poll() is None:close(pr)
