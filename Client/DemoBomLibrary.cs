using System.Collections.Generic;using System.Linq;
namespace CertDesk.Client;
internal static class DemoBomLibrary{
 internal const string Name="비전 검사 스테이션 · 예시";
 internal static string NameFor(bool english)=>english?"Sample BOM · Assembly station":Name;
 internal static string Csv=>CsvFor(false);
 internal static string CsvFor(bool english){(string n,string name,string maker,string model,string qty,string unit,string kind,string rev,string drawing)[] items=[
 ("FR-1001","베이스 프레임","예시가공","BF-1200","1","SET","제작품","C","FR-1001-C.step"),("MT-1102","X축 리니어 가이드","예시모션","LG-20C","2","EA","구매품","B","MT-1102.dxf"),("MT-1103","Y축 볼스크루","예시모션","BS-1605","1","EA","구매품","A","MT-1103.step"),("MT-1104","서보 모터","예시구동","SV-400W","2","EA","구매품","B","MT-1104.pdf"),("MT-1105","커플링","예시구동","CP-25","2","EA","구매품","A",""),("VS-2101","검사 카메라","예시비전","EX-CAM-001","1","EA","구매품","C","VS-2101.pdf"),("VS-2102","텔레센트릭 렌즈","예시광학","TL-050","1","EA","구매품","B","VS-2102.step"),("VS-2103","동축 조명","예시조명","COX-80","1","EA","구매품","A","VS-2103.pdf"),("VS-2104","카메라 마운트","예시가공","BR-CAM","1","EA","제작품","B","VS-2104-B.step"),("PN-3201","진공 발생기","예시공압","VG-12","1","EA","구매품","A","PN-3201.pdf"),("PN-3202","진공 패드","예시공압","VP-15","4","EA","구매품","A",""),("EL-4101","DC 전원 공급기","예시전기","PS-24-10","1","EA","구매품","B","EL-4101.pdf"),("EL-4102","단자대","예시전기","TB-12","3","EA","구매품","A",""),("CB-4201","산업용 통신 케이블","예시케이블","CB-GE-3M","2","EA","구매품","A",""),("CB-4202","보호 덕트","예시케이블","WD-40","1.5","M","구매품","A",""),("ME-5101","센서 브래킷","예시가공","BR-SEN","2","EA","제작품","B","ME-5101.dxf"),("ME-5102","정렬 플레이트","예시가공","PL-06","1","EA","제작품","C","ME-5102.step"),("FX-6101","육각 볼트 M5","예시체결","HB-M5-16","24","EA","구매품","A","")];
 // All entries below are fictional tutorial descriptions, not imported BOM data.
 string[] enNames=["Base frame","X linear guide","Y ball screw","Servo motor","Coupling","Inspection camera","Telecentric lens","Coaxial light","Camera mount","Vacuum generator","Vacuum pad","DC power supply","Terminal block","Industrial communication cable","Protective conduit","Sensor bracket","Alignment plate","M5 hex bolt"];
 string[] enMakers=["Example Fabrication","Example Motion","Example Motion","Example Drive","Example Drive","Example Vision","Example Optics","Example Lighting","Example Fabrication","Example Pneumatics","Example Pneumatics","Example Electrical","Example Electrical","Example Cable","Example Cable","Example Fabrication","Example Fabrication","Example Fasteners"];
 return DeskFiles.Csv(items.Select((i,k)=>new DeskFields(i.n,english?enNames[k]:i.name,english?enMakers[k]:i.maker,i.model,i.kind,i.rev,i.drawing,i.qty,i.unit)),false);}
}

