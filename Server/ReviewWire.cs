namespace CertDesk.Integration;
public sealed record ReviewItem(string Id,string Number,string Vendor,string Model,long Version,int Covered,int Required,int Historical){public bool Missing=>Required==0||Covered<Required;}
public sealed record ReviewList(List<ReviewItem> Rows,bool MayEdit);
public sealed record EditIdentity(long Version,string Vendor,string Model);
public sealed record ChooseEvidence(long Version,string TypeId);
public sealed record ArchivedLink(long Version,string TypeId,string Sha);