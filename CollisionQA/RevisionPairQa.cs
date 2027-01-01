using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using CertDesk.Client;

// The repository boundary is deliberately synthetic, while the real WPF view,
// its actual Review button, comparison result and metrics are exercised.
public class RevisionPairFixture : DispatchProxy
{
    public const string R1 = "11111111111111111111111111111111";
    public const string R2 = "22222222222222222222222222222222";
    public const string R3 = "33333333333333333333333333333333";
    public const string Other = "44444444444444444444444444444444";
    public string Scenario = "";
    public List<string> Reads = [];
    public int Writes;
    public const BindingFlags B = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Type T(string name) => typeof(BomDeskWindow).Assembly.GetType("CertDesk.Client." + name, true)!;
    static object C(string name, params object[] args) => Activator.CreateInstance(T(name), B, null, args, null)!;
    static Array A(string name, params object[] items)
    {
        var result = Array.CreateInstance(T(name), items.Length);
        for(int i=0;i<items.Length;i++) result.SetValue(items[i],i);
        return result;
    }
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if(method==null||method.Name=="Dispose")return null;
        if(method.Name is "Commit" or "Import")Writes++;
        if(method.Name!="Snapshot")throw new InvalidOperationException("Unexpected read-only revision fixture repository call: "+method.Name);
        string requested=(string)args![0]!;
        Reads.Add(requested);
        int rev=requested==R1?1:requested==R2?2:requested==R3?3:throw new InvalidOperationException("Unexpected revision ID");
        string id=requested, family=R1;
        var h1=C("DeskHistory",R1,"Fictional fixture BOM",1,"","","2001-01-01");
        var h2=C("DeskHistory",R2,"Fictional fixture BOM",2,R1,"R2 fixture","2001-01-02");
        var h3=C("DeskHistory",R3,"Fictional fixture BOM",3,Scenario=="wrong-parent"?R1:R2,"R3 fixture","2001-01-03");
        Array history=A("DeskHistory",h2,h3,h1); // Intentionally not chronological.
        if(requested==R3&&Scenario=="duplicate-predecessor")history=A("DeskHistory",h2,h3,h1,C("DeskHistory",Other,"Fictional fixture BOM",2,R1,"Ambiguous","2001-01-02"));
        if(requested==R2){
            if(Scenario=="wrong-family")family=Other;
            if(Scenario=="wrong-prior-parent")history=A("DeskHistory",h1,C("DeskHistory",R2,"Fictional fixture BOM",2,Other,"R2 fixture","2001-01-02"),h3);
            if(Scenario=="missing-prior-history")history=A("DeskHistory",h1,h3);
        }
        var row=C("DeskRow","fixture-row","QA-001","Fictional bracket","","","구매품","","",rev.ToString(System.Globalization.CultureInfo.InvariantCulture),"EA","",1L);
        var value=C("DeskSnapshot",id,"Fictional fixture BOM",family,rev,1L,rev<3,history,A("DeskRow",row));
        return typeof(Task).GetMethod("FromResult")!.MakeGenericMethod(method.ReturnType.GenericTypeArguments[0]).Invoke(null,[value]);
    }
}

internal static class RevisionPairQa
{
    static Type W=typeof(BomDeskWindow);
    static BindingFlags B=RevisionPairFixture.B;
    static object? Field(object obj,string name)=>obj.GetType().GetField(name,B)!.GetValue(obj);
    static object? Prop(object obj,string name)=>obj.GetType().GetProperty(name,B)!.GetValue(obj);
    static string? DocId(Window w)=>Prop(w,"CurrentDoc") is object doc?(string?)Prop(doc,"Id"):null;
    static bool ReviewVisible(Window w)=>((FrameworkElement)w.FindName("RevisionReviewHost")).Visibility==Visibility.Visible;
    internal static void Run(Action<bool,string> check)
    {
        var iface=W.Assembly.GetType("CertDesk.Client.IDeskRepository",true)!;
        foreach(string scenario in new[]{"archived-r1","unsorted-valid","wrong-parent","duplicate-predecessor","wrong-family","wrong-prior-parent","missing-prior-history"}){
            var proxy=DispatchProxy.Create(iface,typeof(RevisionPairFixture));var repo=(RevisionPairFixture)proxy;repo.Scenario=scenario;
            var w=(Window)W.GetConstructors(B).Single(c=>c.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([proxy,null]);
            string current=scenario=="archived-r1"?RevisionPairFixture.R1:RevisionPairFixture.R3;
            ((Task)W.GetMethod("Open",B)!.Invoke(w,[current])!).GetAwaiter().GetResult();
            var review=(Button)w.FindName("ReviewBtn");var compare=(Button)w.FindName("CompareBtn");
            check(DocId(w)==current,"revision pair "+scenario+": current snapshot identity");
            bool expected=scenario is not ("archived-r1" or "wrong-parent" or "duplicate-predecessor");
            check(review.IsEnabled==expected&&compare.IsEnabled==expected,"revision pair "+scenario+": both action enable states agree with immediate parent");
            // WPF Button.RaiseEvent would bypass the disabled UI. Use the actual
            // enabled action only, and assert no predecessor read for disabled cases.
            if(review.IsEnabled){
                review.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));((Task)Prop(w,"Last")!).GetAwaiter().GetResult();
            }
            check(expected?repo.Reads.SequenceEqual(new[]{current,RevisionPairFixture.R2}):repo.Reads.SequenceEqual(new[]{current}),"revision pair "+scenario+": exact allowed read sequence");
            if(scenario=="unsorted-valid"){
                var state=Field(w,"reviewState");
                check(ReviewVisible(w)&&state!=null,"revision pair unsorted-valid: actual embedded comparison shown");
                check(state!=null&&Equals(Prop(Prop(state,"Before")!,"Id"),RevisionPairFixture.R2)&&Equals(Prop(Prop(state,"After")!,"Id"),RevisionPairFixture.R3),"revision pair unsorted-valid: exact two revision identities");
                check(Equals(Field(w,"comparedBeforeRevision"),2)&&Equals(Field(w,"comparedAfterRevision"),3)&&Equals(Field(w,"comparedChangeCount"),1),"revision pair unsorted-valid: actual comparison metric");
            }else{
                check(!ReviewVisible(w)&&Field(w,"reviewState")==null&&Field(w,"comparedDocId")==null,"revision pair "+scenario+": no invalid comparison or metric published");
            }
            check(repo.Writes==0&&DocId(w)==current&&!w.IsVisible,"revision pair "+scenario+": no writes or unintended selection");
            w.Close();
        }
    }
}
