namespace CertDesk.Integration;
public sealed record PolicyOption(string Type,string Requirement,string Original,string Revision,string Reason,string Pin="",string Sha="",string Issuer="",string Candidate="",bool MayReview=false){public string Label=>Type+" · "+Original+" · "+Revision;}
public sealed record RequirementInfo(string Type,string Reason,string? Document,string? Revision,string? SourcePin=null);
public sealed record PolicyDetails(string Token,long RowVersion,int Covered,int Required,string? Hold,List<PolicyOption> Options,int Historical,List<RequirementInfo>? Requirements=null,string Maker="",string Model="",bool MayWrite=false);
public sealed record PolicyPick(string Token,long RowVersion,string Type,string Original,string Pin="");
