namespace CertDesk;

// File-facing aliases only. DB, revision identity and API payload fields keep the existing
// canonical Korean schema. Reject duplicates only after resolving aliases to that schema.
internal static class BomExchange
{
    internal static string[] EnglishHeaders() =>
        ["Part number","Part name","Manufacturer","Model","Type","Revision","Drawing","Quantity","Unit"];

    static readonly Dictionary<string,string> EnglishNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Partnumber"]="부품번호", ["Partno."]="부품번호", ["Partno"]="부품번호",
        ["Partname"]="품명", ["Name"]="품명",
        ["Manufacturer"]="제조사", ["Maker"]="제조사",
        ["Model"]="모델명", ["Modelname"]="모델명",
        ["Type"]="구분", ["Parttype"]="구분",
        ["Revision"]="리비전", ["Partrevision"]="리비전", ["Partrev."]="리비전", ["Partrev"]="리비전",
        ["Drawing"]="도면", ["Drawingref."]="도면", ["Drawingref"]="도면",
        ["Quantity"]="수량", ["Qty"]="수량", ["Unit"]="단위"
    };

    internal static string NormalizeHeader(string value)
    {
        string compact=string.Concat(value.Where(ch=>!char.IsWhiteSpace(ch)));
        return EnglishNames.TryGetValue(compact,out var canonical)?canonical:compact;
    }

    internal static string NormalizeKind(string value)
    {
        if(value is "구매품" or "제작품") return value;
        if(value.Equals("Purchased",StringComparison.OrdinalIgnoreCase) ||
           value.Equals("Buy",StringComparison.OrdinalIgnoreCase) ||
           value.Equals("Bought",StringComparison.OrdinalIgnoreCase)) return "구매품";
        if(value.Equals("Manufactured",StringComparison.OrdinalIgnoreCase) ||
           value.Equals("Fab",StringComparison.OrdinalIgnoreCase) ||
           value.Equals("Mfg",StringComparison.OrdinalIgnoreCase) ||
           value.Equals("Make",StringComparison.OrdinalIgnoreCase) ||
           value.Equals("Made",StringComparison.OrdinalIgnoreCase)) return "제작품";
        return value; // existing validators still reject unsupported or ambiguous values.
    }

    // The 3-character export values keep the worst-case canonical 4M character budget
    // unchanged, including rows at the limit. Buy = purchased; Fab = manufactured.
    internal static string[] EnglishRow(string[] values)
    {
        var result=(string[])values.Clone();
        result[4]=values[4] switch {"구매품"=>"Buy","제작품"=>"Fab",_=>values[4]};
        return result;
    }
}
