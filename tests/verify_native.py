"""Native Review.exe release tests, isolated under the extracted kit. No global install or external network."""
import ctypes,datetime,hashlib,json,os,shutil,socket,subprocess,sys,time,uuid
from ctypes import wintypes as w
from pathlib import Path
PREV='512e39ac6c807b486c6a9fbec21d638d00f0bd5ebf620085dad372f8932ea83b';CUR='c42297b1e96403ed6390ea1210fedc68e1eba1f7600f3ea0f99f2015cfbc0f41'
def find_window(path):
 u=ctypes.windll.user32;k=ctypes.windll.kernel32;k.OpenProcess.argtypes=[w.DWORD,w.BOOL,w.DWORD];k.OpenProcess.restype=w.HANDLE;k.CloseHandle.argtypes=[w.HANDLE];k.QueryFullProcessImageNameW.argtypes=[w.HANDLE,w.DWORD,w.LPWSTR,ctypes.POINTER(w.DWORD)]
 got=[];CB=ctypes.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
 @CB
 def each(h,_):
  if not u.IsWindowVisible(h):return True
  title=ctypes.create_unicode_buffer(400);u.GetWindowTextW(h,title,400)
  if 'BOMDesk' not in title.value:return True
  pid=w.DWORD();u.GetWindowThreadProcessId(h,ctypes.byref(pid));handle=k.OpenProcess(0x1000,False,pid.value)
  if not handle:return True
  try:
   n=w.DWORD(4096);buf=ctypes.create_unicode_buffer(n.value)
   if k.QueryFullProcessImageNameW(handle,0,buf,ctypes.byref(n)) and os.path.normcase(str(path))==os.path.normcase(buf.value):got.append((h,pid.value,title.value))
  finally:k.CloseHandle(handle)
  return True
 u.EnumWindows(each,0);return got
def main():
 k=Path(sys.argv[1]).resolve();out=Path(sys.argv[2]);quiet=('--no-visible' in sys.argv);site='Q'+uuid.uuid4().hex[:12];marker=k/'review-sites'/site;exe=k/'BOMDesk.Review.exe';cases=[];now=lambda:datetime.datetime.now(datetime.timezone.utc).isoformat();meta={'computer':socket.gethostname(),'start':now(),'sha':hashlib.sha256((k/'BOMDesk.Review.dll').read_bytes()).hexdigest(),'mode':'portable installer plus ownership-checked product client' if not quiet else 'installer-only; user desktop not touched'}
 def run(op,expected=0,siteName=site): 
  cp=subprocess.run([str(exe),op,siteName],stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=30,creationflags=subprocess.CREATE_NO_WINDOW);assert cp.returncode==expected,(op,cp.returncode,ascii(cp.stdout[-400:]));return cp.stdout.decode('utf-8','replace')
 def ck(name,bool_,detail=None):cases.append(dict(case=name,ok=bool(bool_),detail=detail));assert bool_,name
 try:
  run('install-previous');ck('previous verified installed',(marker/'active.sha256').read_text()==PREV)
  keep=marker/'keep.txt';keep.write_bytes(b'unknown file preserved');data=marker/'data';data.mkdir()
  fixture=data/'sample.txt';fixture.write_bytes(b'unrelated fixture stand-in')
  run('install');ck('current active verified',(marker/'active.sha256').read_text()==CUR and '10 files' in run('verify'))
  run('rollback');ck('rollback active verified',PREV in run('verify'));run('install')
  x=marker/'versions'/CUR/'Client'/'qa-extra.txt';x.write_bytes(b'unknown file in binary directory');run('uninstall',1);ck('rejects unexpected payload and preserves both installs',x.is_file() and (marker/'versions'/PREV/'CertDesk.Local.exe').is_file());x.unlink()
  f=marker/'versions'/CUR/'Client/CertDesk.Client.dll';original=f.read_bytes();f.write_bytes(b'synthetic changed QA copy');run('verify',1);ck('detects changed installed dll',f.read_bytes()!=original);f.write_bytes(original);run('verify')
  other=marker.with_name('Unowned-'+site);other.mkdir();(other/'keep').write_bytes(b'keep');run('install',1,other.name);ck('unowned install target not altered',sorted(p.name for p in other.iterdir())==['keep'])
  if not quiet:
   # Desktop capture/isolation are separately verified. Use only the window of this exact review site.
   known=ctypes.create_unicode_buffer(1024);assert ctypes.windll.shell32.SHGetFolderPathW(None,28,None,0,known)==0
   assert not (Path(known.value)/'BOMDesk'/'legacy-endpoint-v1.json').exists()
   with socket.socket() as s:s.settimeout(.25);assert s.connect_ex(('127.0.0.1',51873))!=0
   with (out.parent/'native-stdout.txt').open('wb') as log:
    pr=subprocess.Popen([str(exe),'start',site],stdout=log,stderr=log,stdin=subprocess.DEVNULL,creationflags=subprocess.CREATE_NO_WINDOW)
    def own():return find_window(marker/'versions'/CUR/'Client/CertDesk.Client.exe')
    seen=[];deadline=time.monotonic()+30
    try:
     while time.monotonic()<deadline and pr.poll()==None:
      seen=own()
      if seen:break
      time.sleep(.15)
     ck('native-managed ordinary WPF shows for exact owned exe',len(seen)==1,[{'hwnd':h,'pid':p,'title':t} for h,p,t in seen])
     run('uninstall',1);ck('cannot remove running review',len(own())==1)
     ctypes.windll.user32.PostMessageW(seen[0][0],0x10,0,0);rc=pr.wait(18);ck('WPF close exits owned launcher and leaves isolated DB',rc==0 and (data/'local-review.sqlite').is_file())
    finally:
     if pr.poll() is None:
      for h,_,_ in own():ctypes.windll.user32.PostMessageW(h,0x10,0,0)
      try:pr.wait(8)
      except subprocess.TimeoutExpired:pr.terminate();pr.wait(5)
   with socket.socket() as s:s.settimeout(.2);ck('private listener closed after app exit',s.connect_ex(('127.0.0.1',51873))!=0)
  if not quiet:
   import re
   backname=run('backup').split('BACKUP ')[-1].strip();bak=marker/'backups'/backname;ck('native backup creates separately validated snapshot',bak.is_file() and bak.stat().st_size>0)
   restoredResult=run('restore-new');rs=re.search(r'RESTORED_NEW (Restored-[0-9a-f]{12})',restoredResult);assert rs
   rd=marker.parent/rs.group(1)/'data/local-review.sqlite';ck('new-site restoration matches complete backup bytes',rd.read_bytes()==bak.read_bytes() and (data/'local-review.sqlite').is_file())
   cp=marker/'backups'/'20991231T2359590000000Z-bbbbbbbb.sqlite';cp.write_bytes(b'not a database');run('restore-new',1);ck('damaged latest backup rejected without changing known-good copy',rd.read_bytes()==bak.read_bytes())
  run('uninstall');ck('only known binaries removed',not (marker/'active.sha256').exists() and not (marker/'versions'/CUR).exists() and not (marker/'versions'/PREV).exists())
  ck('custom data retained',fixture.read_bytes()==b'unrelated fixture stand-in' and keep.read_bytes()==b'unknown file preserved')
  meta['completed']=True
 finally:
  meta.update(end=now(),checks=cases);out.write_text(json.dumps(meta,ensure_ascii=False,indent=2),'utf-8')
 print('verified-native',len(cases),'checks',meta.get('completed'))
if __name__=='__main__':main()

