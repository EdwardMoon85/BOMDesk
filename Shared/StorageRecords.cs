record Import(string? Name,string? Bom);
record Update(long Version,string? Evidence,string? Drawing,string? State);
record Project(string Id,string Name);
record BomPart(string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Drawing);
record Part(string Id,string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Evidence,string Drawing,string State,long Version);

