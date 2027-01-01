using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using CertDesk.Client;

// Actual DraftPart model API only. Realized DataGrid cell/row interaction is a
// separate native WPF suite; this fixture opens no window or repository.
internal static class DraftRowTransactionQa
{
    static readonly Assembly Product=typeof(BomDeskWindow).Assembly;
    static readonly BindingFlags B=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly string[] Props=["Number","Name","Vendor","Model","Kind","Revision","Drawing","Quantity","Unit"];
    static readonly string[] Original=["001","Fictional, bracket","Example vendor","M-01","구매품","R1","D-01.pdf","1.00","EA"];
    static readonly string[] Edited=["0002","  Edited name  ","Another vendor","M-02","제작품","R2","D-02.step","2.500","SET"];
    static Type T(string n)=>Product.GetType("CertDesk.Client."+n,true)!;
    static object? Read(object part,string field)=>part.GetType().GetProperty(field,B)!.GetValue(part);
    static void Set(object part,string field,string value)=>part.GetType().GetProperty(field,B)!.SetValue(part,value);
    static string[] Values(object part)=>Props.Select(k=>(string)Read(part,k)!).ToArray();
    static object Make(string id="fictional-row-one",long version=7,string[]? values=null)
    {
        var fields=Activator.CreateInstance(T("DeskFields"),B,null,(values??Original).Cast<object>().ToArray(),null)!;
        return Activator.CreateInstance(T("DraftPart"),B,null,[id,version,fields],null)!;
    }
    sealed class Events
    {
        internal readonly List<string> Properties=[];
        internal int Modified;
        internal Events(object part)
        {
            ((INotifyPropertyChanged)part).PropertyChanged+=(_,e)=>Properties.Add(e.PropertyName??"");
            part.GetType().GetEvent("Modified",B)!.GetAddMethod(true)!.Invoke(part,[new Action(()=>Modified++)]);
        }
        internal void Clear(){Properties.Clear();Modified=0;}
    }
    internal static void Run(Action<bool,string> check)
    {
        var row=Make();var tx=row as IEditableObject;var events=new Events(row);
        check(tx!=null,"draft row transaction: actual product model supports row editing interface");
        check(Values(row).SequenceEqual(Original)&&Equals(Read(row,"Id"),"fictional-row-one")&&Equals(Read(row,"Version"),7L),"draft row transaction: exact nine original fields and identity");
        tx?.BeginEdit();
        Set(row,Props[0],Edited[0]);
        tx?.BeginEdit(); // must not replace the row transaction's first snapshot
        for(int i=1;i<Props.Length;i++)Set(row,Props[i],Edited[i]);
        check(Values(row).SequenceEqual(Edited),"draft row transaction: actual raw field writes");
        events.Clear();tx?.CancelEdit();
        check(Values(row).SequenceEqual(Original),"draft row transaction: repeated begin and cancel restores all nine raw strings");
        check(events.Properties.SequenceEqual(Props)&&events.Modified==1,"draft row transaction: changed properties notified and one final modified event");
        check(Equals(Read(row,"Id"),"fictional-row-one")&&Equals(Read(row,"Version"),7L),"draft row transaction: row identity/version immutable");
        var beforeRepeat=Values(row);events.Clear();tx?.CancelEdit();
        check(Values(row).SequenceEqual(beforeRepeat)&&events.Properties.Count==0&&events.Modified==0,"draft row transaction: repeated cancel has no further mutation or notification");

        var accepted=Make();var acceptedTx=accepted as IEditableObject;var acceptedEvents=new Events(accepted);
        acceptedTx?.BeginEdit();Set(accepted,"Quantity","2.0");acceptedTx?.EndEdit();
        check(Equals(Read(accepted,"Quantity"),"2.0"),"draft row transaction: end keeps exact raw committed draft value");
        acceptedEvents.Clear();acceptedTx?.CancelEdit();
        check(Equals(Read(accepted,"Quantity"),"2.0")&&acceptedEvents.Properties.Count==0&&acceptedEvents.Modified==0,"draft row transaction: cancel after end cannot undo accepted draft");
        acceptedTx?.BeginEdit();Set(accepted,"Quantity","3.0");Set(accepted,"Name","Later edit");acceptedEvents.Clear();acceptedTx?.CancelEdit();
        check(Equals(Read(accepted,"Quantity"),"2.0")&&Equals(Read(accepted,"Name"),Original[1]),"draft row transaction: later row cancel restores prior accepted draft not persisted source");
        check(acceptedEvents.Properties.SequenceEqual(["Name","Quantity"])&&acceptedEvents.Modified==1,"draft row transaction: partial rollback notifies changed fields only");

        var one=Make("fictional-row-one",7);var two=Make("fictional-row-two",8);
        var oneTx=one as IEditableObject;var twoTx=two as IEditableObject;
        oneTx?.BeginEdit();twoTx?.BeginEdit();Set(one,"Vendor","Other vendor");Set(two,"Model","M-KEEP");
        oneTx?.CancelEdit();twoTx?.EndEdit();
        check(Equals(Read(one,"Vendor"),Original[2])&&Equals(Read(two,"Model"),"M-KEEP"),"draft row transaction: cancel one row preserves other accepted row");
        check(Equals(Read(one,"Id"),"fictional-row-one")&&Equals(Read(two,"Id"),"fictional-row-two")&&Equals(Read(one,"Version"),7L)&&Equals(Read(two,"Version"),8L),"draft row transaction: independent row identities unchanged");

        var clean=Make();var cleanTx=clean as IEditableObject;var cleanEvents=new Events(clean);
        cleanTx?.BeginEdit();cleanTx?.CancelEdit();
        check(Values(clean).SequenceEqual(Original)&&cleanEvents.Properties.Count==0&&cleanEvents.Modified==0,"draft row transaction: untouched cancel does not generate notifications");

        string[] blank=["","","","","구매품","","","",""];
        var newRow=Make("",0,blank);var newTx=newRow as IEditableObject;
        newTx?.BeginEdit();Set(newRow,"Number","NEW-1");Set(newRow,"Name","New part");newTx?.CancelEdit();
        check(Values(newRow).SequenceEqual(blank)&&Equals(Read(newRow,"Id"),"")&&Equals(Read(newRow,"Version"),0L),"draft row transaction: new-row exact blank state and identity restored");
    }
}
