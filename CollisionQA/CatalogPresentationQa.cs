// Durable, non-window catalog item-template assertions. No popup, input, database, or network.
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

internal static class CatalogPresentationQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static readonly string[] Properties=["Number","Name","Vendor","Model","Revision","Kind","Drawing"];
    static readonly string[] Keys=["RowNo","Name","Maker","Model","Rev","Kind","Drawing"];
    static IEnumerable<DependencyObject> Walk(DependencyObject node)
    {
        yield return node;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var child in Walk(VisualTreeHelper.GetChild(node,i)))yield return child;
    }
    static string Value(object row,string field)=>(string?)row.GetType().GetProperty(field,F)!.GetValue(row)??"";
    static TextBlock[] Realize(ListBox? list,object item)
    {
        if(list?.ItemTemplate is not DataTemplate shape)return [];
        var root=new ContentPresenter{Content=item,ContentTemplate=shape};
        root.ApplyTemplate();
        root.Measure(new Size(360,double.PositiveInfinity));
        root.Arrange(new Rect(0,0,360,root.DesiredSize.Height));
        Dispatcher.CurrentDispatcher.Invoke(()=>root.UpdateLayout(),DispatcherPriority.DataBind);
        return Walk(root).OfType<TextBlock>().ToArray();
    }
    static TextBlock? Field(TextBlock[] blocks,string property)
    {
        // Inspect the actual independent binding path, never infer identity from concatenated labels.
        var matches=blocks.Where(x=>BindingOperations.GetBinding(x,TextBlock.TextProperty)?.Path?.Path==property).ToArray();
        return matches.Length==1?matches[0]:null;
    }
    static TextBlock? Tooltip(TextBlock? field)=>field?.ToolTip is ToolTip tip && tip.Content is ScrollViewer scroll && scroll.Content is TextBlock text?text:null;
    internal static void Run(Assembly product,string freshRoot,Action<bool,string> check)
    {
        if(!Path.IsPathFullyQualified(freshRoot)||Environment.GetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS")!=freshRoot)
            throw new IOException("Catalog presentation QA requires the explicit generated settings root.");
        Type ui=product.GetType("CertDesk.Client.UiText",true)!;
        Type row=product.GetType("CertDesk.Client.CatalogRow",true)!;
        Type dialogs=product.GetType("CertDesk.Client.DeskDialogs",true)!;
        string Language()=>(string)ui.GetProperty("Code",F)!.GetValue(null)!;
        string Caption(string key)=>(string)ui.GetMethod("Get",F)!.Invoke(null,[key])!;
        bool Apply(string lang)=>(bool)ui.GetMethod("Apply",F)!.Invoke(null,[lang,false])!;
        object Row(params string[] values)=>Activator.CreateInstance(row,F,null,values.Cast<object>().ToArray(),null)!;
        string current=Language();string preference=Path.Combine(freshRoot,"language-v1.json");
        byte[]? original=File.Exists(preference)?File.ReadAllBytes(preference):null;
        var factory=dialogs.GetMethod("CatalogList",F);
        ListBox? Make()=>factory?.Invoke(null,null) as ListBox;
        string[] expected(object item)=>Properties.Select((name,i)=>Caption(Keys[i])+": "+
            (name=="Kind"?Value(item,name) switch{"구매품"=>Caption("Bought"),"제작품"=>Caption("Made"),_=>Value(item,name)}:Value(item,name))).ToArray();
        var sample=Make();
        check(sample?.ItemTemplate!=null&&sample.HorizontalContentAlignment==HorizontalAlignment.Stretch&&
            ScrollViewer.GetHorizontalScrollBarVisibility(sample)==ScrollBarVisibility.Disabled,
            "catalog presentation template stretches independent read-only fields without horizontal scrolling");
        try
        {
            foreach(string lang in new[]{"en","ko"})
            {
                if(!Apply(lang)||Language()!=lang)throw new InvalidOperationException("Synthetic locale switch failed.");
                var list=Make();
                string longDrawing="Fictional-"+new string('D',983)+"-B.pdf";
                var first=Row("P-001","Fictional item","M / N","X","구매품","A",longDrawing);
                var second=Row("P-001","Fictional item","M","N / X","제작품","A","Fictional-A.pdf");
                var blank=Row("P-002","Fictional empty","","","구매품","","");
                var unknown=Row("P-003","Fictional fallback","","","synthetic unknown","","");
                var a=Realize(list,first);var b=Realize(list,second);var c=Realize(list,blank);var d=Realize(list,unknown);
                var entries=Properties.Select(p=>Field(a,p)).ToArray();var exp=expected(first);
                check(entries.All(e=>e!=null)&&entries.Distinct().Count()==7&&
                    entries.Select(e=>e!.Text).SequenceEqual(exp),
                    "catalog "+lang+" seven actual read-only field bindings and labels");
                check(entries.All(e=>e!=null&&BindingOperations.GetBinding(e,TextBlock.TextProperty)?.Mode==BindingMode.OneWay&&
                    AutomationProperties.GetName(e)==e.Text&&e.TextTrimming==TextTrimming.CharacterEllipsis&&e.ActualWidth>0),
                    "catalog "+lang+" explicit one-way identity and bounded separate display");
                check(entries.All(e=>e!=null&&Tooltip(e) is TextBlock tipText&&tipText.Text==e.Text&&tipText.TextWrapping==TextWrapping.Wrap&&
                    e.ToolTip is ToolTip tip&&tip.Content is ScrollViewer scroll&&scroll.MaxWidth<=560&&scroll.MaxHeight<=300),
                    "catalog "+lang+" seven full exact independently bounded wrapped tooltip contents");
                check(Field(a,"Kind")?.Text==Caption("Kind")+": "+Caption("Bought")&&
                    Field(b,"Kind")?.Text==Caption("Kind")+": "+Caption("Made")&&
                    Field(d,"Kind")?.Text==Caption("Kind")+": synthetic unknown"&&Value(first,"Kind")=="구매품"&&Value(second,"Kind")=="제작품",
                    "catalog "+lang+" canonical known type display only, unknown source literal retained");
                check(Field(a,"Vendor")?.Text==Caption("Maker")+": M / N"&&Field(b,"Vendor")?.Text==Caption("Maker")+": M"&&
                    Field(a,"Model")?.Text==Caption("Model")+": X"&&Field(b,"Model")?.Text==Caption("Model")+": N / X",
                    "catalog "+lang+" legal separators do not merge manufacturer and model identity");
                check(longDrawing.Length==999&&Field(a,"Drawing")?.Text==Caption("Drawing")+": "+longDrawing&&
                    Tooltip(Field(a,"Drawing"))?.Text.EndsWith("-B.pdf",StringComparison.Ordinal)==true&&
                    new[]{"Vendor","Model","Revision","Drawing"}.All(p=>Field(c,p)?.Text==Caption(Keys[Array.IndexOf(Properties,p)])+": "),
                    "catalog "+lang+" exact long drawing suffix and empty optional source fields");
                // These are isolated actual DataTemplate inputs, not a claim all control characters were importable CSV values.
                foreach(var br in new[]{("CRLF","\r\n"),("CR","\r"),("LF","\n"),("NEL","\u0085"),("LS","\u2028"),("PS","\u2029"),("VT","\v"),("FF","\f")})
                {
                    string v="first"+br.Item2+"last";
                    var source=Row("P-TEST",v,"Maker","Model","구매품","A",v);
                    var block=Field(Realize(list,source),"Drawing");
                    check(block!=null&&block.Text==Caption("Drawing")+": first ↵ last"&&
                        AutomationProperties.GetName(block)==Caption("Drawing")+": "+v&&
                        Tooltip(block)?.Text==Caption("Drawing")+": "+v&&Value(source,"Drawing")==v,
                        "catalog "+lang+" direct hard-break "+br.Item1+" preview only, raw identity exact");
                }
            }
        }
        finally
        {
            if(!Apply(current))throw new InvalidOperationException("Could not restore original generated locale.");
        }
        check(Language()==current,"catalog presentation QA restores original locale");
        check(original==null?!File.Exists(preference):File.Exists(preference)&&File.ReadAllBytes(preference).SequenceEqual(original),
            "catalog presentation QA leaves generated language preference byte-identical");
    }
}
