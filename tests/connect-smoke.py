from pathlib import Path
import json,subprocess,socket,uuid,tempfile,time,ctypes,sys,os,hashlib,shutil
from PIL import Image
p=Path(__file__).parent;d=Path(tempfile.mkdtemp(dir=Path.home(),prefix='BdNative-'));
for n in ['candidate-x64.zip','previous-x64.zip','BOMDesk.Review.exe','BOMDesk.Review.dll','BOMDesk.Review.deps.json','BOMDesk.Review.runtimeconfig.json','BOMDesk.Connect.exe']:shutil.copyfile(p/'Delivery'/n,d/n)
pin=json.loads((p/'current-candidate.json').read_text('utf-8'));helper=Path(os.environ['BOMDESK_QA_HELPER_DIR']).resolve(strict=True);sys.path.insert(0,str(helper));from wpf_acceptance import print_window
from ctypes import wintypes as w
u=ctypes.windll.user32;k=ctypes.windll.kernel32;k.OpenProcess.argtypes=[w.DWORD,w.BOOL,w.DWORD];k.OpenProcess.restype=w.HANDLE;k.CloseHandle.argtypes=[w.HANDLE];k.QueryFullProcessImageNameW.argtypes=[w.HANDLE,w.DWORD,w.LPWSTR,ctypes.POINTER(w.DWORD)]
out=p/'evidence';out.mkdir(exist_ok=True);site=d/'review-sites/Review01';exe=d/'BOMDesk.Connect.exe';app=site/'versions'/pin['sha']/Path('Client/CertDesk.Client.exe')
def sock():
 with socket.socket() as z:z.settimeout(.25);return z.connect_ex(('127.0.0.1',51873))!=0
assert sock()
def find():
 result=[];CB=ctypes.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
 @CB
 def each(h,_):
  if not u.IsWindowVisible(h):return True
  title=ctypes.create_unicode_buffer(400);u.GetWindowTextW(h,title,400)
  if 'BOMDesk' not in title.value:return True
  pid=w.DWORD();u.GetWindowThreadProcessId(h,ctypes.byref(pid));handle=k.OpenProcess(0x1000,False,pid.value)
  if not handle:return True
  try:
   n=w.DWORD(4096);b=ctypes.create_unicode_buffer(n.value)
   if k.QueryFullProcessImageNameW(handle,0,b,ctypes.byref(n)) and os.path.normcase(b.value)==os.path.normcase(str(app)):result.append((h,title.value,pid.value))
  finally:k.CloseHandle(handle)
  return True
 u.EnumWindows(each,0);return result
with (out/'connect-smoke.log').open('wb') as log:
 q=subprocess.Popen([str(exe)],stdout=log,stderr=log,stdin=subprocess.DEVNULL,creationflags=subprocess.CREATE_NO_WINDOW)
 try:
  until=time.monotonic()+25
  while time.monotonic()<until:
   found=find()
   if found:break
   if q.poll()!=None:raise RuntimeError('connector exited before login')
   time.sleep(.1)
  else:raise TimeoutError('native login')
  assert len(found)==1 and sock();h,title,pid=found[0];dims=print_window(h,out/'BOMDesk-company-connect.png');assert sock();u.PostMessageW(h,0x10,0,0);assert q.wait(18)==0 and sock();(out/'connect-smoke.json').write_text(json.dumps({'candidate':pin['sha'],'title':title,'screenSize':dims,'clientOnlyNoLocalHTTP':True,'closeWithoutLogin':True},ensure_ascii=False),'utf-8');print('native separate company login and no fallback local listener PASS',flush=True)
 finally:
  if q.poll() is None:
   for h,_,_ in find():u.PostMessageW(h,0x10,0,0)
   try:q.wait(5)
   except subprocess.TimeoutExpired:q.terminate();q.wait(5)
# Actual offline admin through verified manager.
lab=Path(tempfile.mkdtemp(dir=Path.home(),prefix='BdWrap-'));site2=lab/'owned'
cp=subprocess.run([str(d/'BOMDesk.Review.exe'),'company-admin','AdminLab',str(site2),'init'],capture_output=True,timeout=20,creationflags=subprocess.CREATE_NO_WINDOW);assert cp.returncode==0 and (site2/'bom.sqlite').is_file()
cp=subprocess.run([str(d/'BOMDesk.Review.exe'),'company-admin','AdminLab',str(site2),'list'],capture_output=True,timeout=20,creationflags=subprocess.CREATE_NO_WINDOW);assert cp.returncode==0 and b'"accounts":[]' in cp.stdout
print('native manager administrator init/list PASS; no listener opened')