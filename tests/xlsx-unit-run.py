from pathlib import Path
import subprocess
p=Path(__file__).parent;target=p/'xlsx-unit14.txt';cp=subprocess.run([str(p/'XlsxGate/Client/CertDesk.Client.exe'),'--xlsx-test',str(target)],capture_output=True,timeout=45,creationflags=subprocess.CREATE_NO_WINDOW);result=target.read_text('utf-8-sig');print(ascii(result),flush=True);assert cp.returncode==0 and result.startswith('PASS') and len(result.strip().splitlines())==15
