using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;

namespace CertDesk.Client;
internal static class RevisionComparisonWindow
{
    private static readonly string[] FieldKeys=["RowNo","Name","Maker","Model","Kind","Rev","Drawing","Qty","Unit"];

    private sealed record DisplayRow(Change Data,string State,string Number,string Reason,string Old,string New)
    {
        public Difference Kind=>Data.Kind;
        public bool IsDiff=>Data.Kind!=Difference.Unchanged;
    }
    private static string KindLabel(Difference d)=>UiText.Get("Change"+d);
    private static string Role(Difference d)=>d switch
    {
        Difference.Added=>"Added",Difference.Removed=>"Danger",Difference.Changed=>"Changed",
        Difference.Ambiguous=>"Review",_=>"Same"
    };
    private static TextBlock Text(string value,string role="Ink",double size=13,bool strong=false)
    {
        var t=new TextBlock{Text=value,FontSize=size,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
        t.SetResourceReference(TextBlock.ForegroundProperty,"tone."+role);return t;
    }
    private static Border Box(Thickness margin,Thickness padding,Thickness line,string background="Surface")
    {
        var b=new Border{Margin=margin,Padding=padding,BorderThickness=line,CornerRadius=new CornerRadius(2)};
        b.SetResourceReference(Border.BackgroundProperty,"tone."+background);b.SetResourceReference(Border.BorderBrushProperty,"tone.Line");return b;
    }
    private static Button Button(string key,bool primary=false)
    {
        var b=new Button{Content=UiText.Get(key),MinHeight=32,Padding=new Thickness(13,5,13,5),Margin=new Thickness(4,0,0,0)};
        if(primary){b.SetResourceReference(Control.BackgroundProperty,"tone.Accent");b.SetResourceReference(Control.ForegroundProperty,"tone.AccentInk");b.SetResourceReference(Control.BorderBrushProperty,"tone.AccentBorder");b.FontWeight=FontWeights.SemiBold;}return b;
    }
    private static string Value(Row? r,int i)
    {
        if(r==null)return "—"; // An absent part row is distinct from an omitted column or blank cell.
        var v=Raw(r,i);if(v==null)return UiText.Get("CompareNotProvided");if(v.Length==0)return UiText.Get("CompareBlank");if(i==4)return v switch{"구매품"=>UiText.Get("Bought"),"제작품"=>UiText.Get("Made"),_=>v};return v;
    }
    private static string? Raw(Row? r,int i)=>r!=null&&i<r.Fields.Length?r.Fields[i]:null;
    // The comparison engine uses ordinal equality and distinguishes null from an explicit empty cell.
    private static bool Different(Row? a,Row? b,int i)=>!String.Equals(Raw(a,i),Raw(b,i),StringComparison.Ordinal);
    private static string Reason(Change c)
    {
        if(UiText.Code=="ko")return c.Reason;
        if(c.Kind==Difference.Changed&&c.Left.Length==1&&c.Right.Length==1)
            return string.Join(", ",Enumerable.Range(0,FieldKeys.Length).Where(i=>Different(c.Left[0],c.Right[0],i)).Select(i=>UiText.Get(FieldKeys[i])));
        return KindLabel(c.Kind);
    }
    private static string Describe(Row[] a,Row[] other)
    {
        if(a.Length==0)return "—";if(a.Length>1)return a.Length.ToString(System.Globalization.CultureInfo.CurrentCulture);
        if(other.Length==1)
        {
            var changed=Enumerable.Range(0,FieldKeys.Length).Where(i=>Different(a[0],other[0],i)).Select(i=>Value(a[0],i)).ToArray();
            if(changed.Length>0)return string.Join(" / ",changed);
        }
        return $"{Value(a[0],1)} · {Value(a[0],7)} {Value(a[0],8)}";
    }
    private static FrameworkElement Metric(Change[] changes,Difference d,string name,bool first)
    {
        var border=Box(new Thickness(0),new Thickness(13,6,13,6),first?new Thickness(0):new Thickness(1,0,0,0));
        var stack=new StackPanel();var label=Text(KindLabel(d),"Muted",11,true);
        var value=Text(changes.Count(x=>x.Kind==d).ToString(System.Globalization.CultureInfo.InvariantCulture),Role(d)+"Ink",22,true);value.Name=name;
        stack.Children.Add(label);stack.Children.Add(value);border.Child=stack;return border;
    }
    private static FrameworkElement RevisionBlock(DeskSnapshot snapshot,string key)
    {
        var data=snapshot.History.FirstOrDefault(x=>x.Id==snapshot.Id);var panel=new StackPanel();
        var row=new DockPanel();var rev=Text("R"+snapshot.Revision,"Ink",18,true);rev.Margin=new Thickness(0,0,8,0);DockPanel.SetDock(rev,Dock.Right);row.Children.Add(rev);row.Children.Add(Text(UiText.Get(key),"Muted",11,true));panel.Children.Add(row);
        var reason=Text(data!=null&&!String.IsNullOrWhiteSpace(data.Reason)?data.Reason:snapshot.Revision==1?UiText.Get("First"):"—","Ink",12,true);reason.TextWrapping=TextWrapping.NoWrap;reason.TextTrimming=TextTrimming.CharacterEllipsis;reason.ToolTip=reason.Text;reason.Margin=new Thickness(0,4,0,0);panel.Children.Add(reason);
        if(!String.IsNullOrWhiteSpace(data?.At)){var shownAt=DateTimeOffset.TryParse(data.At,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AllowWhiteSpaces,out var parsed)?parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm zzz",System.Globalization.CultureInfo.InvariantCulture):data.At;var at=Text(shownAt,"Subtle",11);at.TextWrapping=TextWrapping.NoWrap;at.TextTrimming=TextTrimming.CharacterEllipsis;at.ToolTip=data.At;panel.Children.Add(at);}
        return panel;
    }
    private static Style StatusBorderStyle()
    {
        var s=new Style(typeof(Border));
        s.Setters.Add(new Setter(Border.CornerRadiusProperty,new CornerRadius(2)));
        s.Setters.Add(new Setter(Border.PaddingProperty,new Thickness(6,3,6,3)));
        s.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(5,5,5,5)));
        s.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left));
        foreach(var kind in Enum.GetValues<Difference>()){var tr=new DataTrigger{Binding=new Binding("Kind"),Value=kind};tr.Setters.Add(new Setter(Border.BackgroundProperty,new DynamicResourceExtension("tone."+Role(kind)+"Bg")));s.Triggers.Add(tr);}
        return s;
    }
    private static Style StatusTextStyle()
    {
        var s=new Style(typeof(TextBlock));s.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));s.Setters.Add(new Setter(TextBlock.FontSizeProperty,12d));
        foreach(var kind in Enum.GetValues<Difference>()){var tr=new DataTrigger{Binding=new Binding("Kind"),Value=kind};tr.Setters.Add(new Setter(TextBlock.ForegroundProperty,new DynamicResourceExtension("tone."+Role(kind)+"Ink")));s.Triggers.Add(tr);}
        return s;
    }
    private static DataGridTemplateColumn StatusColumn()
    {
        var b=new FrameworkElementFactory(typeof(Border));b.SetValue(FrameworkElement.StyleProperty,StatusBorderStyle());
        var t=new FrameworkElementFactory(typeof(TextBlock));t.SetValue(FrameworkElement.StyleProperty,StatusTextStyle());t.SetBinding(TextBlock.TextProperty,new Binding("State"));b.AppendChild(t);
        return new DataGridTemplateColumn{Header=UiText.Get("Difference"),CellTemplate=new DataTemplate{VisualTree=b},SortMemberPath="State",Width=new DataGridLength(98),MinWidth=80};
    }
    private static DataGridTextColumn Column(string key,string prop,double width,bool star=false)
    {
        var s=DeskStyles.CellText(prop);
        if(prop=="Old"||prop=="New")
        {
            foreach(var kind in new[]{Difference.Changed,prop=="Old"?Difference.Removed:Difference.Added}){
                var tr=new DataTrigger{Binding=new Binding("Kind"),Value=kind};tr.Setters.Add(new Setter(TextBlock.ForegroundProperty,new DynamicResourceExtension("tone."+Role(kind)+"Ink")));tr.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.Medium));s.Triggers.Add(tr);
            }
        }
        return new DataGridTextColumn{Header=UiText.Get(key),Binding=new Binding(prop),ElementStyle=s,MinWidth=80,Width=new DataGridLength(width,star?DataGridLengthUnitType.Star:DataGridLengthUnitType.Pixel)};
    }
    private static void Detail(StackPanel fields,TextBlock heading,DisplayRow? row)
    {
        fields.Children.Clear();
        if(row==null){heading.Text=UiText.Get("CompareDetailTitle");fields.Children.Add(Text(UiText.Get("CompareNoSelection"),"Muted",12));return;}
        var c=row.Data;heading.Text=String.IsNullOrWhiteSpace(c.Num)?KindLabel(c.Kind):c.Num;
        var state=Text(KindLabel(c.Kind),Role(c.Kind)+"Ink",13,true);state.Margin=new Thickness(0,0,0,7);fields.Children.Add(state);
        var label=Text(row.Reason,"Muted",12);label.Margin=new Thickness(0,0,0,10);fields.Children.Add(label);
        if(c.Kind==Difference.Ambiguous)
        {
            fields.Children.Add(Text(UiText.F("CompareReviewDetail",c.Left.Length,c.Right.Length),"Muted",12));
            foreach(var (key,rows) in new[]{("Left",c.Left),("Right",c.Right)}){
                var title=Text(UiText.Get(key),"Ink",12,true);title.Margin=new Thickness(0,12,0,5);fields.Children.Add(title);
                if(rows.Length>10)fields.Children.Add(Text(UiText.F("ComparePreviewRows",10,rows.Length),"Muted",11));
                foreach(var r in rows.Take(10)){var v=Text($"{Value(r,0)} · {Value(r,1)} / {Value(r,2)} / {Value(r,3)}","Ink",12);v.Margin=new Thickness(0,2,0,2);fields.Children.Add(v);}
            }
            return;
        }
        Row? a=c.Left.SingleOrDefault(),b=c.Right.SingleOrDefault();var part=Text(Value(b??a,1),"Ink",13,true);part.Margin=new Thickness(0,0,0,11);fields.Children.Insert(0,part);
        var header=new Grid{Margin=new Thickness(0,0,0,6)};header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition());
        var old=Text(UiText.Get("Left"),"Muted",11,true);var now=Text(UiText.Get("Right"),"Muted",11,true);Grid.SetColumn(now,1);header.Children.Add(old);header.Children.Add(now);fields.Children.Add(header);
        var indexes=Enumerable.Range(0,FieldKeys.Length).Where(i=>c.Kind!=Difference.Changed||Different(a,b,i));
        foreach(int i in indexes)
        {
            var pair=Box(new Thickness(0,0,0,7),new Thickness(8,7,8,7),new Thickness(1));
            var stack=new StackPanel();stack.Children.Add(Text(UiText.Get(FieldKeys[i]),"Muted",11,true));
            var vals=new Grid{Margin=new Thickness(0,5,0,0)};vals.ColumnDefinitions.Add(new ColumnDefinition());vals.ColumnDefinitions.Add(new ColumnDefinition());
            var l=Text(Value(a,i),c.Kind==Difference.Removed?"DangerInk":c.Kind==Difference.Changed?"ChangedInk":"Ink",12);
            var r=Text(Value(b,i),c.Kind==Difference.Added?"AddedInk":c.Kind==Difference.Changed?"ChangedInk":"Ink",12,true);
            l.Margin=new Thickness(0,0,5,0);r.Margin=new Thickness(5,0,0,0);Grid.SetColumn(r,1);vals.Children.Add(l);vals.Children.Add(r);stack.Children.Add(vals);pair.Child=stack;fields.Children.Add(pair);
        }
    }
    // The comparison summary is immutable; export status belongs only to the latest attempted write.
    private static void AddReportFooter(DockPanel root,Window pickerOwner,Change[] changes,Thickness margin,bool primary=false)=>AddReportFooterWithState(root,pickerOwner,changes,margin,primary,null);
    private static Func<string?> AddReportFooterWithState(DockPanel root,Window pickerOwner,Change[] changes,Thickness margin,bool primary,string? priorResult)
    {
        var footer=new DockPanel{Margin=margin};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var export=Button("ExportReport",primary);DockPanel.SetDock(export,Dock.Right);footer.Children.Add(export);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};footer.Children.Add(labels);
        var summary=Text(UiText.F("CompareSummary",new[]{Difference.Added,Difference.Removed,Difference.Changed,Difference.Ambiguous,Difference.Unchanged}.Select(k=>(object)changes.Count(x=>x.Kind==k)).ToArray()),"Muted",11);summary.Name="ComparisonReportSummary";labels.Children.Add(summary);
        var status=Text("","Muted",11);status.Name="ComparisonReportStatus";status.Margin=new Thickness(0,2,0,0);status.Visibility=Visibility.Collapsed;labels.Children.Add(status);
        string? actionKey=null;
        void Result(string key){actionKey=key;status.Text=UiText.Get(key);status.Visibility=Visibility.Visible;}
        if(priorResult is "ComparisonReportSaved" or "ExportFail")Result(priorResult);
        export.Click+=(_,_)=>{bool english=UiText.Code=="en";var f=new SaveFileDialog{Filter=UiText.Get("ExcelKind"),FileName="BOM-comparison.xlsx"};if(f.ShowDialog(pickerOwner)!=true)return;try{DiffResultFile.WriteLocalized(f.FileName,Path.GetExtension(f.FileName).Equals(".xlsx",StringComparison.OrdinalIgnoreCase),changes,english);Result("ComparisonReportSaved");}catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException){Result("ExportFail");}};
        return ()=>actionKey;
    }
    internal sealed record ReviewPresentation(Difference? Filter,string Search,Change? Selected,string? ReportResult);
    internal sealed record EmbeddedReview(FrameworkElement View,Action Focus){internal Func<ReviewPresentation>? CaptureState{get;init;}}
    internal static EmbeddedReview CreateEmbedded(Window owner,Change[] changes,DeskSnapshot before,DeskSnapshot after)=>CreateEmbeddedWithPresentation(owner,changes,before,after,null);
    internal static EmbeddedReview CreateEmbeddedWithPresentation(Window owner,Change[] changes,DeskSnapshot before,DeskSnapshot after,ReviewPresentation? prior)
    {
        var root=new DockPanel{LastChildFill=true};
        var timeline=Box(new Thickness(0,0,0,7),new Thickness(12,8,12,8),new Thickness(1));
        var tl=new Grid();tl.ColumnDefinitions.Add(new ColumnDefinition());tl.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(42)});tl.ColumnDefinitions.Add(new ColumnDefinition());
        var baseCol=RevisionBlock(before,"Before");var nextCol=RevisionBlock(after,"After");
        var arrow=Text("→","Link",20,true);arrow.HorizontalAlignment=HorizontalAlignment.Center;arrow.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(arrow,1);Grid.SetColumn(nextCol,2);
        tl.Children.Add(baseCol);tl.Children.Add(arrow);tl.Children.Add(nextCol);timeline.Child=tl;DockPanel.SetDock(timeline,Dock.Top);root.Children.Add(timeline);
        var filters=new WrapPanel{Margin=new Thickness(0,0,0,5)};DockPanel.SetDock(filters,Dock.Top);root.Children.Add(filters);
        var searchBar=new DockPanel{Margin=new Thickness(0,0,0,7)};DockPanel.SetDock(searchBar,Dock.Top);root.Children.Add(searchBar);
        var count=Text("","Muted",11);count.Name="InlineReviewCount";count.VerticalAlignment=VerticalAlignment.Center;count.Margin=new Thickness(10,0,0,0);DockPanel.SetDock(count,Dock.Right);searchBar.Children.Add(count);
        var searchLabel=Text(UiText.Get("InlineFind"),"Muted",11,true);searchLabel.VerticalAlignment=VerticalAlignment.Center;searchLabel.Margin=new Thickness(0,0,8,0);DockPanel.SetDock(searchLabel,Dock.Left);searchBar.Children.Add(searchLabel);
        var search=new TextBox{Name="InlineReviewSearch",MinHeight=28,ToolTip=UiText.Get("InlineFind")};searchBar.Children.Add(search);
        var reportState=AddReportFooterWithState(root,owner,changes,new Thickness(0,4,0,0),false,prior?.ReportResult);
        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition());body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(265)});root.Children.Add(body);
        var grid=new DataGrid{Name="InlineReviewGrid",IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,AutoGenerateColumns=false,HeadersVisibility=DataGridHeadersVisibility.Column,EnableRowVirtualization=true,EnableColumnVirtualization=true,SelectionMode=DataGridSelectionMode.Single,SelectionUnit=DataGridSelectionUnit.FullRow,RowHeight=32,RowHeaderWidth=0,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,BorderThickness=new Thickness(0)};
        grid.SetResourceReference(Control.BackgroundProperty,"tone.Surface");grid.SetResourceReference(Control.ForegroundProperty,"tone.Ink");grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty,"tone.GridLine");grid.SetResourceReference(DataGrid.RowBackgroundProperty,"tone.Surface");grid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty,"tone.Alt");
        grid.Columns.Add(StatusColumn());grid.Columns.Add(Column("RowNo","Number",106));grid.Columns.Add(Column("Why","Reason",112));grid.Columns.Add(Column("Left","Old",1.1,true));grid.Columns.Add(Column("Right","New",1.1,true));
        var data=changes.OrderBy(x=>x.Kind==Difference.Unchanged?1:0).Select(x=>new DisplayRow(x,KindLabel(x.Kind),x.Num,Reason(x),Describe(x.Left,x.Right),Describe(x.Right,x.Left))).ToArray();
        var empty=Text(UiText.Get("InlineNoMatch"),"Muted",13);empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;empty.TextAlignment=TextAlignment.Center;empty.Margin=new Thickness(20);empty.IsHitTestVisible=false;
        var overlay=new Grid();overlay.Children.Add(grid);overlay.Children.Add(empty);var table=Box(new Thickness(0,0,8,0),new Thickness(0),new Thickness(1));table.Child=overlay;body.Children.Add(table);
        var detail=Box(new Thickness(0),new Thickness(12),new Thickness(1));Grid.SetColumn(detail,1);body.Children.Add(detail);
        var detailDock=new DockPanel();var head=new StackPanel{Margin=new Thickness(0,0,0,10)};head.Children.Add(Text(UiText.Get("CompareDetailTitle"),"Muted",11,true));
        var heading=Text(UiText.Get("CompareNoSelection"),"Ink",17,true);heading.Margin=new Thickness(0,4,0,0);head.Children.Add(heading);DockPanel.SetDock(head,Dock.Top);detailDock.Children.Add(head);
        var fields=new StackPanel{Name="InlineReviewDetailFields"};var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=fields};detailDock.Children.Add(scroll);detail.Child=detailDock;
        Difference? filter=prior?.Filter;var filterButtons=new List<(Button Button,Difference? Kind)>();
        bool Contains(DisplayRow r,string term)=>string.IsNullOrEmpty(term)||new[]{r.Number,r.Reason,r.Old,r.New}.Concat(r.Data.Left.Concat(r.Data.Right).SelectMany(x=>x.Fields)).Any(v=>v!=null&&v.Contains(term,StringComparison.OrdinalIgnoreCase));
        void Refresh(){
            var chosen=grid.SelectedItem as DisplayRow;var term=search.Text.Trim();var shown=data.Where(x=>(filter.HasValue?x.Kind==filter.Value:x.IsDiff)&&Contains(x,term)).ToArray();
            grid.ItemsSource=shown;empty.Visibility=shown.Length==0?Visibility.Visible:Visibility.Collapsed;count.Text=UiText.F("InlineResults",shown.Length,data.Length);
            grid.SelectedItem=chosen!=null&&shown.Contains(chosen)?chosen:shown.FirstOrDefault();Detail(fields,heading,grid.SelectedItem as DisplayRow);
            foreach(var (b,k) in filterButtons){bool active=k==filter;string role=k.HasValue?Role(k.Value):"Same";b.SetResourceReference(Control.BackgroundProperty,active?"tone.Selection":"tone.Surface");b.SetResourceReference(Control.BorderBrushProperty,active?"tone.AccentBorder":"tone.Line");b.SetResourceReference(Control.ForegroundProperty,k.HasValue?"tone."+role+"Ink":"tone.Ink");b.FontWeight=active?FontWeights.Bold:FontWeights.SemiBold;}
        }
        void AddFilter(string name,Difference? kind,string label,int n){
            var b=new Button{Name=name,Content=label+"  "+n.ToString(System.Globalization.CultureInfo.InvariantCulture),MinHeight=29,Padding=new Thickness(8,4,8,4),Margin=new Thickness(0,0,5,3),ToolTip=label};
            b.Click+=(_,_)=>{filter=kind;Refresh();};filterButtons.Add((b,kind));filters.Children.Add(b);
        }
        AddFilter("InlineFilterAll",null,UiText.Get("InlineAllChanges"),data.Count(x=>x.IsDiff));
        foreach(var k in new[]{Difference.Added,Difference.Changed,Difference.Removed,Difference.Ambiguous,Difference.Unchanged})AddFilter("InlineFilter"+k,k,KindLabel(k),data.Count(x=>x.Kind==k));
        if(prior!=null)search.Text=prior.Search;
        grid.SelectionChanged+=(_,_)=>Detail(fields,heading,grid.SelectedItem as DisplayRow);search.TextChanged+=(_,_)=>Refresh();Refresh();
        // New translations can change reason-text matching. Never force a different row when the prior selection no longer matches.
        if(prior!=null)grid.SelectedItem=grid.Items.OfType<DisplayRow>().FirstOrDefault(x=>ReferenceEquals(x.Data,prior.Selected));
        return new EmbeddedReview(root,()=>{search.Focus();search.SelectAll();}){CaptureState=()=>new ReviewPresentation(filter,search.Text,(grid.SelectedItem as DisplayRow)?.Data,reportState())};
    }

    internal static void Show(Window owner,Change[] changes,string pair,DeskSnapshot? before=null,DeskSnapshot? after=null)
    {
        var w=new Window{Owner=owner,Title="BOMDesk · "+UiText.Get("CompareTitle"),Width=1230,Height=720,MinWidth=960,MinHeight=570,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=new FontFamily("Segoe UI, Malgun Gothic"),FontSize=13,ShowInTaskbar=false};
        BomTheme.Surface(w);w.SetResourceReference(Control.BackgroundProperty,"tone.Base");
        var root=new DockPanel{Margin=new Thickness(18,15,18,14)};
        var intro=new DockPanel{Margin=new Thickness(0,0,0,11)};DockPanel.SetDock(intro,Dock.Top);root.Children.Add(intro);
        var close=Button("Close");close.Click+=(_,_)=>w.Close();DockPanel.SetDock(close,Dock.Right);intro.Children.Add(close);
        var titleStack=new StackPanel();titleStack.Children.Add(Text(UiText.Get("OnlyChanges"),"Ink",24,true));titleStack.Children.Add(Text(pair,"Link",12,true));intro.Children.Add(titleStack);

        if(before!=null&&after!=null)
        {
            var timeline=Box(new Thickness(0,0,0,9),new Thickness(13,9,13,9),new Thickness(1));
            var tl=new Grid();tl.ColumnDefinitions.Add(new ColumnDefinition());tl.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(54)});tl.ColumnDefinitions.Add(new ColumnDefinition());
            var baseCol=RevisionBlock(before,"Before");var nextCol=RevisionBlock(after,"After");
            var arrow=Text("→","Link",21,true);arrow.HorizontalAlignment=HorizontalAlignment.Center;arrow.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(arrow,1);Grid.SetColumn(nextCol,2);
            tl.Children.Add(baseCol);tl.Children.Add(arrow);tl.Children.Add(nextCol);timeline.Child=tl;DockPanel.SetDock(timeline,Dock.Top);root.Children.Add(timeline);
        }
        var metrics=Box(new Thickness(0,0,0,9),new Thickness(0,2,0,2),new Thickness(1));var u=new UniformGrid{Columns=4};
        u.Children.Add(Metric(changes,Difference.Added,"MetricAdded",true));u.Children.Add(Metric(changes,Difference.Changed,"MetricChanged",false));u.Children.Add(Metric(changes,Difference.Removed,"MetricRemoved",false));u.Children.Add(Metric(changes,Difference.Ambiguous,"MetricAmbiguous",false));metrics.Child=u;DockPanel.SetDock(metrics,Dock.Top);root.Children.Add(metrics);

        int same=changes.Count(x=>x.Kind==Difference.Unchanged);
        var opts=new DockPanel{Margin=new Thickness(1,0,0,7)};DockPanel.SetDock(opts,Dock.Top);root.Children.Add(opts);
        var note=Text(UiText.Get("CompareChangedFirst"),"Muted",11,true);note.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(note,Dock.Right);opts.Children.Add(note);
        var toggle=new CheckBox{Name="UnchangedToggle",Content=UiText.F("ShowUnchanged",same),IsChecked=false,IsEnabled=same>0,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(4,2,4,2)};toggle.SetResourceReference(Control.ForegroundProperty,"tone.Ink");opts.Children.Add(toggle);
        AddReportFooter(root,w,changes,new Thickness(0,10,0,0),true);

        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition());body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(285)});root.Children.Add(body);
        var grid=new DataGrid{Name="CompareGrid",IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,AutoGenerateColumns=false,HeadersVisibility=DataGridHeadersVisibility.Column,EnableRowVirtualization=true,EnableColumnVirtualization=true,SelectionMode=DataGridSelectionMode.Single,SelectionUnit=DataGridSelectionUnit.FullRow,RowHeight=34,RowHeaderWidth=0,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,BorderThickness=new Thickness(0)};
        grid.SetResourceReference(Control.BackgroundProperty,"tone.Surface");grid.SetResourceReference(Control.ForegroundProperty,"tone.Ink");grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty,"tone.GridLine");grid.SetResourceReference(DataGrid.RowBackgroundProperty,"tone.Surface");grid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty,"tone.Alt");
        grid.Columns.Add(StatusColumn());grid.Columns.Add(Column("RowNo","Number",112));grid.Columns.Add(Column("Why","Reason",136));grid.Columns.Add(Column("Left","Old",1.3,true));grid.Columns.Add(Column("Right","New",1.3,true));
        var data=changes.OrderBy(x=>x.Kind==Difference.Unchanged?1:0).Select(x=>new DisplayRow(x,KindLabel(x.Kind),x.Num,Reason(x),Describe(x.Left,x.Right),Describe(x.Right,x.Left))).ToArray();
        var empty=Text(UiText.Get("NoChangesCompare"),"Muted",13);empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;empty.TextAlignment=TextAlignment.Center;empty.Margin=new Thickness(24);
        var overlay=new Grid();overlay.Children.Add(grid);overlay.Children.Add(empty);var table=Box(new Thickness(0,0,9,0),new Thickness(0),new Thickness(1));table.Child=overlay;body.Children.Add(table);
        var detail=Box(new Thickness(0),new Thickness(13,12,13,11),new Thickness(1));Grid.SetColumn(detail,1);body.Children.Add(detail);
        var detailDock=new DockPanel();var detailIntro=new StackPanel{Margin=new Thickness(0,0,0,12)};detailIntro.Children.Add(Text(UiText.Get("CompareDetailTitle"),"Muted",11,true));
        var heading=Text(UiText.Get("CompareNoSelection"),"Ink",18,true);heading.Margin=new Thickness(0,4,0,0);detailIntro.Children.Add(heading);DockPanel.SetDock(detailIntro,Dock.Top);detailDock.Children.Add(detailIntro);
        var fields=new StackPanel{Name="CompareDetailFields"};var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=fields};detailDock.Children.Add(scroll);detail.Child=detailDock;
        void Refresh(){var all=toggle.IsChecked==true;grid.ItemsSource=all?data:data.Where(x=>x.IsDiff).ToArray();empty.Visibility=grid.Items.Count==0?Visibility.Visible:Visibility.Collapsed;grid.SelectedItem=grid.Items.Count>0?grid.Items[0]:null;Detail(fields,heading,grid.SelectedItem as DisplayRow);}
        grid.SelectionChanged+=(_,_)=>Detail(fields,heading,grid.SelectedItem as DisplayRow);
        toggle.Checked+=(_,_)=>Refresh();toggle.Unchecked+=(_,_)=>Refresh();Refresh();w.Content=root;w.ShowDialog();
    }
}
