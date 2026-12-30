from pathlib import Path
import acceptance as a,zipfile,tempfile,subprocess,sys,json,csv,uuid,os
from openpyxl import load_workbook
p=Path(__file__).parent;pin=json.loads((p/'current-candidate.json').read_text('utf-8'));pkg=Path(pin['zip']);assert a.digest(pkg)==pin['sha']
out=Path(tempfile.mkdtemp(prefix='BdUi-',dir=Path.home()));print('BOMDesk-UI-evidence='+str(out),flush=True);install=out/'app';install.mkdir()
with zipfile.ZipFile(pkg) as z:z.extractall(install)
head=['부품번호','품명','제조사','모델명','구분','리비전','도면','수량','단위'];rows=[['0001','원본, "센서"','한글','00A-07','구매품','R1','QA-1.dxf','2.50','EA'],['0002','部品Δ','日本','X-02','제작품','A','QA-2.step','5','EA'],['0003','Pièce É','maker','Z003','구매품','1','','1','EA'],['0004','four','m','Q004','구매품','1','','4','EA']]
with (out/'source.csv').open('w',encoding='utf-8-sig',newline='') as f:w=csv.writer(f);w.writerow(head);w.writerows(rows)
exe=p/'UiQA/bin/Release/net10.0-windows/UiQA.exe'
with a.serve(install/'Server/Server.exe',out/'data/test.sqlite',str(uuid.uuid4()),out,'ui') as (port,env):
 env['BOMDESK_REVIEW_SETTINGS']=str(out/'prefs')
 for lang,expect,theme,previous,after in [('ko','en','light','light','dark'),('en','en','dark','dark','dark'),('ko','ko','dark','dark','light'),('en','en','light','light','light'),('check','ko','light','light','light')]:
  cp=a.cli(exe,env,install/'Client/CertDesk.Client.dll','http://127.0.0.1:'+str(port)+'/',out,lang,expect,theme,previous,after,timeout=90);(out/(lang+'-'+theme+'.log')).write_bytes(cp.stdout+cp.stderr)
  if cp.returncode!=0:raise RuntimeError((lang,ascii((cp.stdout+cp.stderr)[-1300:])))
 for lang in ['ko-light','en-dark','ko-dark','en-light']:
  with (out/(lang+'-saved.csv')).open('r',encoding='utf-8-sig',newline='') as f:vals=list(csv.reader(f))
  book=load_workbook(out/(lang+'-saved.xlsx'),read_only=True,data_only=False);xls=[['' if x is None else x for x in row] for row in book.active.values];book.close()
  expectedHead=['Part number','Part name','Manufacturer','Model','Type','Revision','Drawing','Quantity','Unit'] if lang.startswith('en-') else head
  expectedKinds=['Buy','Fab','Buy'] if lang.startswith('en-') else ['구매품','제작품','구매품']
  assert vals==xls and len(vals)==4 and vals[0]==expectedHead and [r[4] for r in vals[1:]]==expectedKinds and vals[1][:4]==['0001','수정, "센서" / Δ','한글','00A-07-R2'] and vals[1][7:]==['3.75','SET'] and vals[3][1]=='Pièce, 新規'
  print(lang,len(json.loads((out/(lang+'-receipt.json')).read_text('utf-8'))['tests']),'UI PASS, independent CSV/XLSX bidirectional data equality',flush=True)
 print('restart selection KO->EN->KO PASS',flush=True)
(p/'last-ui.txt').write_text(str(out),'utf-8')

