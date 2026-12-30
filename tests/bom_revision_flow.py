"""Black-box BOM management acceptance. Real server only, user-independent fake parts."""
import sys,csv,io,json,tempfile,uuid,subprocess,threading,hashlib
from pathlib import Path
import acceptance as a
from concurrent.futures import ThreadPoolExecutor
def main():
 pkg=Path(sys.argv[1]);expected=sys.argv[2];root=Path(tempfile.mkdtemp(prefix='CdBom-',dir=Path.home()));s=root/'app';s.mkdir();assert a.digest(pkg)==expected
 import zipfile
 with zipfile.ZipFile(pkg) as z:
  assert {i.filename for i in z.infolist() if not i.is_dir()}==a.paths;z.extractall(s)
 rows=[('0001','가상, "센서"','제조사 A','모델-01','구매품','R1','old.dxf','2.50','EA'),('0002','部品Δ','제조사 B','M-02','제작품','R2','second.step','','')]
 fields=['부품번호','품명','제조사','모델명','구분','리비전','도면','수량','단위'];b=io.StringIO();w=csv.writer(b);w.writerow(fields);w.writerows(rows)
 checks=[];meta={'candidate':expected,'host':a.socket.gethostname(),'utc':a.datetime.now(a.timezone.utc).isoformat()}
 def ok(name,truth):checks.append([name,bool(truth)]);assert truth,name
 print('BOM evidence='+str(root),flush=True)
 try:
  with a.serve(s/'Server/Server.exe',root/'data/fixture.sqlite',str(uuid.uuid4()),root,'bom') as (port,env):
   def http(method,url,data=None):return a.req(port,method,url,data)[:2]
   st,proj=http('POST','/api/projects/import-new',{'name':'장비, BOM "01"','bom':b.getvalue()});assert st==201;pr=proj['id'];base='/api/projects/'+pr+'/bom-workspace';st,d=http('GET',base+'/snapshot');ok('new BOM workspace snapshot available',st==200)
   ok('exact source and unknown values, no invented quantities',d['revision']==1 and len(d['rows'])==2 and d['rows'][0]['number']=='0001' and d['rows'][0]['quantity']=='2.5' and not d['rows'][1]['quantity'])
   first=d['rows'][0];legacy_url=f"/api/projects/{pr}/parts/{first['id']}";st,notes=http('PUT',legacy_url,{'version':first['version'],'evidence':'QA note','drawing':'linked-note-only.pdf','state':'검토 필요'});ok('supporting drawing note can update without rewriting registered BOM drawing',st==200 and notes['drawing']=='linked-note-only.pdf')
   st,d=http('GET',base+'/snapshot');ok('BOM source drawing remains independently frozen',d['rows'][0]['drawing']=='old.dxf' and d['rows'][0]['version']==first['version']+1)
   cat=http('GET','/api/bom-workspace/catalog?term=0001');ok('catalog returns exact source drawing not a linked note',cat[0]==200 and len(cat[1])==1 and cat[1][0]['drawing']=='old.dxf')
   before=json.dumps(d['rows'],ensure_ascii=False);target=d['rows'][0];fields={x:target[x] for x in ['number','name','vendor','model','kind','revision','drawing','quantity','unit']};rev={'targetId':target['id'],'expectedVersion':target['version'],'expectedStamp':d['stamp'],'fields':dict(fields),'reason':'QA 변경'}
   st,_=http('POST',base+'/revise-row',rev);ok('unchanged edit cannot create a revision',st==400)
   rev['fields']['name']='수정, "부품"';rev['fields']['quantity']='3.75';rev['fields']['unit']='세트';rev['fields']['model']='00A-Δ'
   bad={**rev,'fields':{**rev['fields'],'quantity':'3.7bad'}};st,_=http('POST',base+'/revise-row',bad);ok('invalid quantity creates no revision',st==400)
   bad={**rev,'expectedVersion':target['version']+1};st,_=http('POST',base+'/revise-row',bad);ok('stale selected part rejected',st==409)
   bad={**rev,'reason':''};st,_=http('POST',base+'/revise-row',bad);ok('revision needs explicit note',st==400)
   st,ss=http('GET',base+'/snapshot');ok('cancel/no POST and rejected saves preserve original',len(ss['history'])==1 and json.dumps(ss['rows'],ensure_ascii=False)==before)
   barrier=threading.Barrier(2)
   def submit(label):barrier.wait(5);return http('POST',base+'/revise-row',{**rev,'reason':label})
   with ThreadPoolExecutor(max_workers=2) as exe:ret=list(exe.map(submit,['edit A','edit B']))
   ok('simultaneous saves produce one immutable successor',sorted(x[0] for x in ret)==[201,409]);new=next(x[1]['id'] for x in ret if x[0]==201);st,child=http('GET',f'/api/projects/{new}/bom-workspace/snapshot')
   ok('new revision has exact edits and preserves other row',st==200 and child['revision']==2 and child['rows'][0]['name']==rev['fields']['name'] and child['rows'][0]['quantity']=='3.75' and child['rows'][0]['unit']=='세트' and child['rows'][0]['model']=='00A-Δ' and child['rows'][1]['number']=='0002' and child['rows'][1]['name']=='部品Δ')
   ok('original project remains byte-equivalent by row and ledger keeps both',json.dumps(http('GET',base+'/snapshot')[1]['rows'],ensure_ascii=False)==before and [v['revision'] for v in child['history']]==[1,2] and child['history'][1]['reason'] in ['edit A','edit B'])
   st,_=http('POST',base+'/revise-row',rev);ok('cannot fork or overwrite old revision',st==409)
   # The normal part-evidence endpoint must not become a BOM-identity writer or a grant transfer.
   st,p2=http('GET',f'/api/projects/{new}/parts');ok('new item IDs and no inherited approval grants',st==200 and p2[0]['id']!=target['id'] and p2[0]['state']=='미확인' and not p2[0]['evidence'])
   pg=http('GET','/api/bom-workspace/projects')[1];ok('project browser groups revisions under only latest BOM',len(pg)==1 and pg[0]['id']==new and pg[0]['revision']==2 and pg[0]['rowCount']==2)
   st,_=http('PUT',legacy_url,{'version':target['version'],'evidence':'new note on archived row','drawing':'forbidden.dxf','state':'검토 필요'});ok('archived revision disallows legacy updates',st==409 and http('GET',base+'/snapshot')[1]['rows']==d['rows'])
   keep=child['rows'][0];mat={x:keep[x] for x in fields};item={'id':keep['id'],'expectedVersion':keep['version'],'fields':mat};new_fields=dict(mat,number='0003',name='복수, 추가',quantity='0.125',unit='M',model='UNIT-M');newitem={'id':'','expectedVersion':0,'fields':new_fields}
   batch={'expectedStamp':child['stamp'],'reason':'선택 행 삭제 및 등록','rows':[item,newitem]};u=f'/api/projects/{new}/bom-workspace/revise'
   bad=dict(batch,rows=[item,{**item,'id':target['id']}]);ok('cross-project original IDs rejected; source unchanged',http('POST',u,bad)[0]==409)
   bad=dict(batch,rows=[item,item]);ok('same source row cannot be inserted twice by ID',http('POST',u,bad)[0]==409)
   bad=dict(batch,rows=[]);ok('empty BOM cannot be accidentally committed',http('POST',u,bad)[0]==400)
   st,receipt=http('POST',u,batch);ok('batch add/remove and direct edit committed as one R3',st==201 and receipt['revision']==3)
   third=f"/api/projects/{receipt['id']}/bom-workspace/snapshot";r3=http('GET',third)[1];ok('history source order precisely retained with new set',len(r3['history'])==3 and [(x['number'],x['quantity']) for x in r3['rows']]==[('0001','3.75'),('0003','0.125')])
   child=http('GET',f'/api/projects/{new}/bom-workspace/snapshot')[1]
   bak=root/'verified.sqlite';rr=a.cli(s/'Server/Server.exe',env,'--backup',bak);ok('back up full revision tree',rr.returncode==0 and bak.exists())
  with a.serve(s/'Server/Server.exe',bak,str(uuid.uuid4()),root,'restored') as (port,env):
   st,rd=a.req(port,'GET',f'/api/projects/{new}/bom-workspace/snapshot')[:2];ok('reopened backup retains all revisions and actual field data',st==200 and rd==child and a.req(port,'GET',third)[1]==r3)
 finally:meta.update(checks=checks,complete=all(v for _,v in checks) and len(checks)>=13);a.dump(root/'bom-receipt.json',meta)
 print('BOM revision',len(checks),'PASS')
if __name__=='__main__':main()

