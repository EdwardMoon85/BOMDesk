namespace CertDesk.Integration;
public sealed record MaterialOwner(string Project,string Part,string Number,string Manufacturer,string Model);
public sealed record MaterialItem(string Key,string Kind,string Revision,string Name,string Sha,long Bytes,bool Available=true){public string Availability=>Available?"파일 연결됨":"원본 없음";}
public sealed record MaterialList(MaterialOwner Owner,List<MaterialItem> Files);