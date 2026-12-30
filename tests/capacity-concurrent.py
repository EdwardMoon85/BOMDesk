from pathlib import Path
import openpyxl as x,threading,time
p=Path(__file__).resolve().parent;helper=(p/'company_acceptance.py').read_text('utf-8');split=helper.index('\ntry:\n admin(');exec(compile(helper[:split],str(p/'company_acceptance.py'),'exec'))
from decimal import Decimal
def ok(v,k):cases.append({'case':k,'passed':bool(v)});assert v,k
source=Path((p/'last-capacity-new.txt').read_text('utf-8'))/'10000/input.xlsx';w=x.load_workbook(source,read_only=True);table=list(w.active.values);w.close();b=io.StringIO();csv.writer(b).writerows(table);text=b.getvalue()
try:
 admin('init');certs(site);tokens['editorA']=admin('account','editorA','create')['accessKey'];tokens['editorB']=admin('account','editorB','nocreate')['accessKey'];ctx=ssl.create_default_context(cafile=str(site/'ca.crt'))
 with start(site) as (url,process):
  def q(path,user='editorA',method='GET',data=None):return req(url,path,tokens[user],method,data,ctx)
  s,proj=q('/api/projects/import-new','editorA','POST',{'name':'QA secure 10k concurrency','bom':text});assert s==201;family=proj['id'];admin('grant','editorB',family,'editor')
  path=lambda id:f'/api/projects/{id}/bom-workspace/'
  original=q(path(family)+'snapshot')[1];key=['number','name','vendor','model','kind','revision','drawing','quantity','unit'];ok(len(original['rows'])==10000,'original HTTPS full 10000 rows')
  def perform(user):
   obj={'expectedStamp':original['stamp'],'reason':'synthetic full 10k concurrent save','rows':[{'id':v['id'],'expectedVersion':v['version'],'fields':{k:v[k] for k in key}} for v in original['rows']]};obj['rows'][-1]['fields']['vendor']='QA '+user;return q(path(family)+'revise',user,'POST',obj)
  t0=time.perf_counter()
  with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:ret=list(pool.map(perform,['editorA','editorB']))
  elapsed=time.perf_counter()-t0;ok(sorted(r[0] for r in ret)==[201,409],'two separate approved editors submit complete 10000-row drafts: one success, one stale');child=next(r[1]['id'] for r in ret if r[0]==201)
  latest=q(path(child)+'snapshot')[1];ok(len(latest['rows'])==10000 and latest['revision']==2,'exactly one new 10000-row revision created')
  diffs=[(i,k,a[k],b[k]) for i,(a,b) in enumerate(zip(original['rows'],latest['rows']),1) for k in key if a[k]!=b[k]];ok(len(diffs)==1 and diffs[0][:3]==(10000,'vendor','QA Factory'),'entire revision differs only one last manufacturer field')
  ok(q(path(family)+'snapshot')[1]['rows']==original['rows'],'R1 exact after competition');admin('backup','backup-10000.sqlite');admin('check-backup','backup-10000.sqlite')
 restore=out/'restored';admin('restore-new','backup-10000.sqlite',str(restore));certs(restore);cr=ssl.create_default_context(cafile=str(restore/'ca.crt'))
 with start(restore) as (url,_):
  ok(req(url,'/api/bom-workspace/session',tokens['editorA'],context=cr)[0]==401,'restored old personal keys revoked')
  new=admin('rotate','editorA',st=restore)['accessKey'];d=req(url,path(child)+'snapshot',new,context=cr)[1];old=req(url,path(family)+'snapshot',new,context=cr)[1]
  ok(d['rows']==latest['rows'] and old['rows']==original['rows'],'restored large R1 and R2 all rows exact')
 print('large concurrency and restore',len(cases),'PASS seconds',elapsed,flush=True)
 (p/'capacity-concurrency-receipt.json').write_text(json.dumps({'candidate':pin['sha'],'rows':10000,'tests':cases,'competitiveSeconds':elapsed,'changed':diffs,'backupBytes':(site/'backup-10000.sqlite').stat().st_size,'scope':'actual synthetic HTTPS service; two separate account keys'},ensure_ascii=False,indent=2),'utf-8')
finally:
 for pr in procs:
  if pr.poll() is None:pr.terminate();pr.wait(10)
