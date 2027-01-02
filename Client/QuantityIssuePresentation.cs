using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace CertDesk.Client;

public partial class BomDeskWindow
{
    // Presentation-only provenance: the exact saved row array and the actual DraftPart
    // references created by ReplaceRows. Never attach a source reason to an authored row.
    DeskRow[]? quantityPublishedRows;
    Dictionary<DraftPart,string>? quantityIssueKeys;
    QuantityIssueScope? quantityIssueScope;
    readonly HashSet<DataGridCell> quantityIssueAnchors=new(ReferenceEqualityComparer.Instance);
    QuantityIssueToken? quantitySideToken;
    ToolTip? quantitySideTip;

    sealed class QuantityIssueScope(BomDeskWindow owner,Dictionary<DraftPart,string> keys,string language)
    {
        internal readonly BomDeskWindow Owner=owner;
        internal readonly Dictionary<DraftPart,string> Keys=keys;
        internal readonly string Language=language;
        readonly Dictionary<string,string> labels=new(StringComparer.Ordinal)
        {
            ["QtyIssueColumnAbsent"]=UiText.Get("QtyIssueColumnAbsent"),
            ["QtyIssueCellBlank"]=UiText.Get("QtyIssueCellBlank"),
            ["QtyIssueInvalid"]=UiText.Get("QtyIssueInvalid"),
            ["QtyIssueUnitRequired"]=UiText.Get("QtyIssueUnitRequired")
        };
        internal QuantityIssueToken? For(DraftPart? row)=>row!=null&&Keys.TryGetValue(row,out var key)&&labels.TryGetValue(key,out var label)
            ?new(this,row,label):null;
    }
    sealed record QuantityIssueToken(QuantityIssueScope Scope,DraftPart Row,string Text);

    static string? SafeQuantityIssueKey(DeskRow row)=>row.Quantity==""?row.QuantityIssue switch
    {
        "quantity-column-absent"=>"QtyIssueColumnAbsent",
        "quantity-cell-blank"=>"QtyIssueCellBlank",
        "quantity-invalid"=>"QtyIssueInvalid",
        "unit-required"=>"QtyIssueUnitRequired",
        _=>null
    }:null;

    public static readonly DependencyProperty SavedQuantityIssueScopeProperty=DependencyProperty.Register(
        nameof(SavedQuantityIssueScope),typeof(object),typeof(BomDeskWindow),new PropertyMetadata(null));
    public object? SavedQuantityIssueScope=>GetValue(SavedQuantityIssueScopeProperty);

    void PublishQuantityIssueRows(IEnumerable<DeskRow> original,DraftPart[] projected)
    {
        if(doc==null||isNew||!ReferenceEquals(original,doc.Rows)||projected.Length!=doc.Rows.Length)return;
        quantityPublishedRows=doc.Rows;
        var keys=new Dictionary<DraftPart,string>(ReferenceEqualityComparer.Instance);
        for(int i=0;i<projected.Length;i++)
            if(SafeQuantityIssueKey(doc.Rows[i]) is {} key)keys.Add(projected[i],key);
        quantityIssueKeys=keys;
    }

    void UpdateQuantityIssueScope()
    {
        bool allowed=!loading&&!editing&&!isNew&&!blocked&&doc!=null&&savedReceipt==null&&reviewState==null&&
            ReferenceEquals(quantityPublishedRows,doc.Rows)&&quantityIssueKeys is {Count:>0};
        if(!allowed)
        {
            if(quantityIssueScope!=null)SetQuantityIssueScope(null);
            return;
        }
        if(quantityIssueScope!=null&&ReferenceEquals(quantityIssueScope.Keys,quantityIssueKeys)&&quantityIssueScope.Language==UiText.Code)return;
        SetQuantityIssueScope(new(this,quantityIssueKeys!,UiText.Code));
    }
    void SetQuantityIssueScope(QuantityIssueScope? scope)
    {
        // Explicitly deactivate and detach owned realized tooltips before changing binding scope.
        foreach(var cell in quantityIssueAnchors.ToArray())DetachQuantityIssueCell(cell);
        quantityIssueAnchors.Clear();
        SetQuantitySideIssue(null);
        quantityIssueScope=scope;
        SetValue(SavedQuantityIssueScopeProperty,scope);
    }
    void ClearQuantityIssuePresentation()
    {
        SetQuantityIssueScope(null);
        quantityPublishedRows=null;quantityIssueKeys=null;
    }
    static void RetireQuantityIssueTip(ToolTip tip)
    {
        // WPF may animate a closing popup after IsOpen becomes false. Remove owned
        // reason content synchronously, including while its visual is still presented.
        tip.Content=null;tip.Visibility=Visibility.Collapsed;
        tip.IsOpen=false;tip.PlacementTarget=null;
    }
    void CloseQuantityIssueTips()
    {
        // Replace an actively closing owned tip, not its anchor or saved-row token.
        // The still-valid row can open a fresh tip after selection or filtering.
        foreach(var cell in quantityIssueAnchors.ToArray())
            if(cell.GetValue(OwnedQuantityIssueTipProperty) is ToolTip tip&&(tip.IsOpen||tip.IsVisible))
            {
                DetachQuantityIssueCell(cell);
                AttachQuantityIssueCell(cell);
            }
        if(quantitySideTip!=null&&(quantitySideTip.IsOpen||quantitySideTip.IsVisible))
        {
            var item=quantitySideToken?.Row;
            RetireQuantityIssueTip(quantitySideTip);
            quantitySideTip=null;quantitySideToken=null;
            SetQuantitySideIssue(item);
        }
    }

    static readonly DependencyProperty QuantityCellTokenProperty=DependencyProperty.RegisterAttached(
        "QuantityCellToken",typeof(object),typeof(BomDeskWindow),new PropertyMetadata(null,QuantityCellTokenChanged));
    static readonly DependencyProperty OwnedQuantityIssueTipProperty=DependencyProperty.RegisterAttached(
        "OwnedQuantityIssueTip",typeof(ToolTip),typeof(BomDeskWindow),new PropertyMetadata(null));
    static readonly DependencyProperty OwnedQuantityIssueScopeProperty=DependencyProperty.RegisterAttached(
        "OwnedQuantityIssueScope",typeof(object),typeof(BomDeskWindow),new PropertyMetadata(null));

    sealed class QuantityCellTokenConverter:IMultiValueConverter
    {
        public object Convert(object[] values,Type targetType,object parameter,CultureInfo culture)=>
            values.Length==2&&values[0] is DraftPart row&&values[1] is QuantityIssueScope scope?(object?)scope.For(row)??null!:null!;
        public object[] ConvertBack(object value,Type[] targetTypes,object parameter,CultureInfo culture)=>throw new NotSupportedException();
    }
    sealed class QuantityRawTipConverter:IMultiValueConverter
    {
        public object Convert(object[] values,Type targetType,object parameter,CultureInfo culture)=>
            values.Length==2&&values[1] is QuantityIssueToken?null!:values.Length>0&&values[0]!=DependencyProperty.UnsetValue?values[0]:null!;
        public object[] ConvertBack(object value,Type[] targetTypes,object parameter,CultureInfo culture)=>throw new NotSupportedException();
    }

    void ConfigureQtyPresentation(DraftTextColumn column)
    {
        // Preserve implicit selection, keyboard focus and dynamic theme cell style.
        var cellStyle=new Style(typeof(DataGridCell),TryFindResource(typeof(DataGridCell)) as Style);
        var cellBinding=new MultiBinding{Converter=new QuantityCellTokenConverter(),Mode=BindingMode.OneWay};
        cellBinding.Bindings.Add(new Binding());
        cellBinding.Bindings.Add(new Binding(nameof(SavedQuantityIssueScope)){RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(BomDeskWindow),1)});
        cellStyle.Setters.Add(new Setter(QuantityCellTokenProperty,cellBinding));
        column.CellStyle=cellStyle;
        // Preserve ordinary raw-value tooltip when no recognized saved reason exists.
        var textStyle=new Style(typeof(TextBlock),DeskStyles.CellText("Quantity"));
        var rawTip=new MultiBinding{Converter=new QuantityRawTipConverter(),Mode=BindingMode.OneWay};
        rawTip.Bindings.Add(new Binding("Quantity"));
        rawTip.Bindings.Add(new Binding{Path=new PropertyPath("(0)",QuantityCellTokenProperty),RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(DataGridCell),1)});
        textStyle.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,rawTip));
        column.ElementStyle=textStyle;
    }

    static ToolTip CreateQuantityIssueTip(FrameworkElement target,string text)
    {
        var label=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,MaxWidth=320};
        label.SetResourceReference(TextBlock.ForegroundProperty,"tone.Ink");
        var tip=new ToolTip{Content=label,PlacementTarget=target,MaxWidth=360,Padding=new Thickness(8)};
        tip.SetResourceReference(Control.BackgroundProperty,"tone.Surface");
        tip.SetResourceReference(Control.ForegroundProperty,"tone.Ink");
        tip.SetResourceReference(Control.BorderBrushProperty,"tone.Line");
        return tip;
    }
    static void QuantityCellTokenChanged(DependencyObject d,DependencyPropertyChangedEventArgs e)
    {
        if(d is not DataGridCell cell)return;
        DetachQuantityIssueCell(cell);
        cell.Loaded-=QuantityCellLoaded;cell.Unloaded-=QuantityCellUnloaded;
        if(e.NewValue is QuantityIssueToken)
        {
            cell.Loaded+=QuantityCellLoaded;cell.Unloaded+=QuantityCellUnloaded;
            if(cell.IsLoaded)AttachQuantityIssueCell(cell);
        }
    }
    static void QuantityCellLoaded(object sender,RoutedEventArgs e)
    {
        if(sender is DataGridCell cell)AttachQuantityIssueCell(cell);
    }
    static void QuantityCellUnloaded(object sender,RoutedEventArgs e)
    {
        if(sender is DataGridCell cell)DetachQuantityIssueCell(cell);
    }
    static void AttachQuantityIssueCell(DataGridCell cell)
    {
        if(cell.GetValue(QuantityCellTokenProperty) is not QuantityIssueToken token)return;
        var owner=token.Scope.Owner;
        if(!ReferenceEquals(owner.quantityIssueScope,token.Scope)||!ReferenceEquals(cell.DataContext,token.Row)||!cell.IsLoaded)return;
        DetachQuantityIssueCell(cell);
        var tip=CreateQuantityIssueTip(cell,token.Text);
        cell.SetValue(OwnedQuantityIssueTipProperty,tip);
        cell.SetValue(OwnedQuantityIssueScopeProperty,token.Scope);
        cell.ToolTip=tip;
        AutomationProperties.SetHelpText(cell,token.Text);
        owner.quantityIssueAnchors.Add(cell);
    }
    static void DetachQuantityIssueCell(DataGridCell cell)
    {
        if(cell.GetValue(OwnedQuantityIssueScopeProperty) is QuantityIssueScope owner)
            owner.Owner.quantityIssueAnchors.Remove(cell);
        if(cell.GetValue(OwnedQuantityIssueTipProperty) is ToolTip tip)
        {
            RetireQuantityIssueTip(tip);
            if(ReferenceEquals(cell.ToolTip,tip))cell.ClearValue(FrameworkElement.ToolTipProperty);
            cell.ClearValue(AutomationProperties.HelpTextProperty);
        }
        cell.ClearValue(OwnedQuantityIssueTipProperty);
        cell.ClearValue(OwnedQuantityIssueScopeProperty);
    }

    void SetQuantitySideIssue(DraftPart? item)
    {
        if(SelQtyIssue==null)return;
        var token=quantityIssueScope?.For(item);
        if(token!=null&&Equals(token,quantitySideToken)&&quantitySideTip!=null)return;
        if(quantitySideTip!=null)RetireQuantityIssueTip(quantitySideTip);
        quantitySideToken=token;quantitySideTip=null;
        SelQtyIssue.Text="";SelQtyIssue.ToolTip=null;
        AutomationProperties.SetHelpText(SelQtyIssue,"");
        SelQtyIssue.Visibility=Visibility.Collapsed;
        if(token==null)return;
        quantitySideTip=CreateQuantityIssueTip(SelQtyIssue,token.Text);
        SelQtyIssue.Text=token.Text;
        SelQtyIssue.ToolTip=quantitySideTip;
        AutomationProperties.SetHelpText(SelQtyIssue,token.Text);
        SelQtyIssue.Visibility=Visibility.Visible;
    }
}
