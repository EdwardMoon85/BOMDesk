using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using CertDesk.Client;

internal static class DraftStateQa
{
    static readonly Type W=typeof(BomDeskWindow);
    static readonly BindingFlags B=FakeDesk.B;
    static object? Field(object o,string n)=>o.GetType().GetField(n,B)!.GetValue(o);
    static object? Prop(object o,string n)=>o.GetType().GetProperty(n,B)!.GetValue(o);
    static Button ButtonOf(Window w,string n)=>(Button)w.FindName(n);
    static void Click(Window w,string n)
    {
        ButtonOf(w,n).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ((Task)Prop(w,"Last")!).GetAwaiter().GetResult();
    }
    static bool Dirty(Window w)=>Equals(Prop(w,"HasChanges"),true);
    static bool Clean(Window w)=>!Dirty(w)&&!ButtonOf(w,"SaveBtn").IsEnabled;
    static string Mode(Window w)=>((TextBlock)w.FindName("ModeText")).Text;
    static void Quantity(object row,string value)=>row.GetType().GetProperty("Quantity",B)!.SetValue(row,value);
    internal static void Run(Action<bool,string> check)
    {
        var repoType=W.Assembly.GetType("CertDesk.Client.IDeskRepository",true)!;
        var ui=W.Assembly.GetType("CertDesk.Client.UiText",true)!;
        var staticFlags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        string previous=(string)ui.GetProperty("Code",staticFlags)!.GetValue(null)!;
        try{
            foreach(string language in new[]{"en","ko"}){
                string label="draft revert "+language+": ";
                string cleanCaption=language=="en"?"Editing · no changes":"편집 중 · 변경 없음";
                string dirtyCaption=language=="en"?"Editing · unsaved":"편집 중 · 미저장";
                var proxy=DispatchProxy.Create(repoType,typeof(FakeDesk));
                var repo=(FakeDesk)proxy;repo.RevisionMode=true;
                var w=(Window)W.GetConstructors(B).Single(c=>c.GetParameters() is [{ParameterType:var t},_]&&t==repoType).Invoke([proxy,null]);
                int prompts=0;
                // Any unexpected prompt is recorded and cancelled; no native dialog or write.
                W.GetProperty("QaPrompt",B)!.SetValue(w,new Func<string,string,string?>((_,_)=>{prompts++;return null;}));
                try{
                    ((ComboBox)w.FindName("Lang")).SelectedIndex=language=="en"?1:0;
                    ((Task)W.GetMethod("Open",B)!.Invoke(w,[FakeDesk.Other])!).GetAwaiter().GetResult();
                    var rows=(IList)Field(w,"rows")!;var original=rows[0]!;
                    check(rows.Count==1&&Equals(Prop(original,"Id"),"01")&&Equals(Prop(original,"Quantity"),"1")&&Equals(Prop(Prop(w,"CurrentDoc")!,"Id"),FakeDesk.Other),label+"exact saved R1 source");
                    Click(w,"EditBtn");
                    check(Clean(w),label+"untouched draft Save disabled");
                    check(Mode(w).EndsWith(cleanCaption,StringComparison.Ordinal),label+"untouched clean caption");
                    Quantity(original,"2");
                    check(Dirty(w)&&ButtonOf(w,"SaveBtn").IsEnabled,label+"actual field edit dirty");
                    check(Mode(w).EndsWith(dirtyCaption,StringComparison.Ordinal),label+"actual dirty caption");
                    Quantity(original,"1");
                    check(Clean(w),label+"exact field revert clean");
                    check(Mode(w).EndsWith(cleanCaption,StringComparison.Ordinal),label+"exact restored caption");
                    Click(w,"SaveBtn");
                    check(prompts==0&&repo.Commits==0&&repo.Imports==0,label+"restored no-op cannot prompt or write");
                    Click(w,"AddBtn");
                    check(rows.Count==2&&Dirty(w)&&ButtonOf(w,"SaveBtn").IsEnabled,label+"added blank row dirty");
                    if(rows.Count==2){
                        ((DataGrid)w.FindName("Sheet")).SelectedItem=rows[1];
                        Click(w,"DelBtn");
                    }
                    check(rows.Count==1&&ReferenceEquals(rows[0],original)&&Equals(Prop(original,"Id"),"01")&&Clean(w),label+"add/delete restores exact original identity and clean state");
                    Quantity(original,"1.0");
                    check(Dirty(w)&&ButtonOf(w,"SaveBtn").IsEnabled,label+"raw equivalent text remains conservatively dirty");
                    Quantity(original,"1");
                    check(Clean(w),label+"raw text exact restore clean");
                    check(repo.Snapshots.SequenceEqual([FakeDesk.Other])&&repo.Commits==0&&repo.Imports==0&&Equals(Prop(Prop(w,"CurrentDoc")!,"Id"),FakeDesk.Other)&&!w.IsVisible,label+"saved identity preserved with no repository writes");
                    Click(w,"CancelBtn");
                    check(!Equals(Field(w,"editing"),true)&&!Dirty(w)&&repo.Commits==0,label+"discard clean editor without write");
                }finally{
                    // On an old implementation the reverted draft may still be dirty.
                    // Discard (not Close) first so the RED fixture cannot hang on a modal.
                    if(Equals(Field(w,"editing"),true))Click(w,"CancelBtn");
                    if(!Equals(Field(w,"editing"),true))w.Close();
                }
            }
        }finally{
            ui.GetMethod("Apply",staticFlags)!.Invoke(null,[previous,true]);
        }
    }
}
