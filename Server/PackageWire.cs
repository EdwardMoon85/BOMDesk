record PackRow(string Id,long Version);
record PackAsk(List<PackRow> Rows,string? Expected=null);
record PackLink(string Part,string Number,long Version,long Edition,string Maker,string Model,string Policy,string Type,string Key,string Kind,string Issuer,string Document,string Revision,string Sha,string Pin,DateTimeOffset EffectiveAt,DateTimeOffset? ApprovedAt);
record PackPlan(string Project,string Stamp,List<PackLink> Links,int Rows,int Unique);
record PackReceipt(string Name,string Sha,int Rows,int Links,int Unique);
