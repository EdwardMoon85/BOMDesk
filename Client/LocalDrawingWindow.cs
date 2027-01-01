using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using CertDesk.Integration.Client;

namespace CertDesk.Client;
internal static class LocalDrawingWindow {
 internal static bool ExpectedFileError(Exception e) => e is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or NotSupportedException or FormatException or OverflowException or System.Runtime.InteropServices.COMException;
 sealed class LinkConflict:IOException{}
 sealed class LinkChanged:IOException{}
 sealed record Preview(BitmapSource Picture,int Pages,int Selected);
 static Preview Render(LocalDrawingAccess source,int page,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(source.Meta.Kind=="pdf"){
   var r=NativePdfPage.Decode(NativePdfPage.RenderDrawing(source.Content,source.Meta.Bytes,source.Meta.Sha256,page,ct));
   return new(r.Bitmap,r.Pages,r.Selected);
  }
  if(source.Meta.Kind is not ("png" or "jpeg")||page!=0)throw new InvalidDataException("Not a supported image.");
  var dims=source.ImageSize;double scale=Math.Min(1,Math.Min(1600.0/dims.Width,1600.0/dims.Height));
  source.Content.Position=0;
  var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=Math.Max(1,(int)Math.Floor(dims.Width*scale));img.DecodePixelHeight=Math.Max(1,(int)Math.Floor(dims.Height*scale));img.StreamSource=source.Content;img.EndInit();img.Freeze();
  if(img.PixelWidth>1600||img.PixelHeight>1600)throw new InvalidDataException("Image raster limit.");
  ct.ThrowIfCancellationRequested();return new(img,1,0);
 }
 internal static async Task Show(Window owner,string file,string project,int revision,string part,long version,string title,Func<bool> stillCurrent){
  var initial=await Task.Run(()=>LocalDrawingStore.Read(file,project,part));
  if(!stillCurrent())return;
  if(initial==null||initial.RowVersion!=version)throw new IOException("CONFLICT");
  LocalDrawingState state=initial;
  var w=new Window{Owner=owner,Title="BOMDesk · "+UiText.Get("DrawingLinkAction"),Width=780,Height=720,MinWidth=485,MinHeight=470,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,FontFamily=new FontFamily("Segoe UI, Malgun Gothic"),FontSize=13};
  BomTheme.Surface(w);
  TextBlock Text(string text)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,5)};
  Button Button(string key)=>new(){Content=UiText.Get(key),Padding=new Thickness(12,5,12,5),Margin=new Thickness(0,0,6,6),MinHeight=30};
  var root=new DockPanel{Margin=new Thickness(16)};w.Content=root;
  var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
  var item=Text("R"+revision+" · "+title);item.FontSize=18;item.FontWeight=FontWeights.SemiBold;header.Children.Add(DeskStyles.BoundedIdentityHeader(item));
  header.Children.Add(Text(UiText.Get("DrawingLinkInfo")));
  var linkPath=Text("");linkPath.MaxHeight=60;linkPath.TextTrimming=TextTrimming.CharacterEllipsis;header.Children.Add(linkPath);var status=Text("");header.Children.Add(status);
  var actions=new WrapPanel{Margin=new Thickness(0,5,0,0)};header.Children.Add(actions);
  var attach=Button("DrawingLinkSelect");var unlink=Button("DrawingLinkDetach");var preview=Button("DrawingLinkPreview");var external=Button("DrawingLinkExternal");var close=Button("Close");
  foreach(var b in new[]{attach,unlink,preview,external,close})actions.Children.Add(b);
  var pages=new WrapPanel();header.Children.Add(pages);var previous=Button("DrawingLinkPrevious");var next=Button("DrawingLinkNext");var pageLabel=Text("");var scale=Button("DrawingLinkFullPreview");pages.Children.Add(previous);pages.Children.Add(next);pages.Children.Add(pageLabel);pages.Children.Add(scale);
  var image=new Image{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,VerticalAlignment=VerticalAlignment.Stretch,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(4)};
  var viewport=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0),BorderThickness=new Thickness(0),Content=image};
  var body=new Border{BorderThickness=new Thickness(1),Padding=new Thickness(6),Child=viewport};
  body.SetResourceReference(Border.BorderBrushProperty,"tone.Line");root.Children.Add(body);
  bool busy=false,closing=false,invalidated=false,fullPreview=false;CancellationTokenSource? operation=null;Preview? shown=null;
  void ApplyPreviewScale(){
   var mode=fullPreview?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
   viewport.HorizontalScrollBarVisibility=mode;viewport.VerticalScrollBarVisibility=mode;
   image.HorizontalAlignment=fullPreview?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
   image.VerticalAlignment=fullPreview?VerticalAlignment.Center:VerticalAlignment.Stretch;
   // Fit only at display time: keep the decoded bitmap, aspect ratio, and file bytes unchanged.
   double FitExtent(double actual,double margin)=>viewport.IsLoaded&&double.IsFinite(actual)&&actual>0?Math.Max(1,actual-margin):double.PositiveInfinity;
   image.MaxWidth=fullPreview?double.PositiveInfinity:FitExtent(viewport.ActualWidth,image.Margin.Left+image.Margin.Right);
   image.MaxHeight=fullPreview?double.PositiveInfinity:FitExtent(viewport.ActualHeight,image.Margin.Top+image.Margin.Bottom);
   scale.Content=UiText.Get(fullPreview?"DrawingLinkFitPage":"DrawingLinkFullPreview");
  }
  viewport.Loaded+=(_,_)=>ApplyPreviewScale();
  viewport.SizeChanged+=(_,_)=>ApplyPreviewScale();
  scale.Click+=(_,_)=>{if(busy||shown==null)return;fullPreview=!fullPreview;ApplyPreviewScale();viewport.ScrollToHome();};
  void Clear(){shown=null;image.Source=null;pageLabel.Text="";}
  void Controls(){
   bool usable=state.CanUse,has=state.Link!=null,writable=!invalidated&&!state.Archived&&LocalDrawingPolicy.ValidExpectedToken(state.CurrentToken);
   attach.IsEnabled=!busy&&writable;unlink.IsEnabled=!busy&&writable&&has;
   preview.IsEnabled=!busy&&!invalidated&&usable&&LocalDrawingPolicy.IsPreview(state.Link!.File.Kind);
   external.IsEnabled=!busy&&!invalidated&&usable&&!LocalDrawingPolicy.IsPreview(state.Link!.File.Kind);
   previous.IsEnabled=!busy&&shown is {} old&&old.Selected>0;next.IsEnabled=!busy&&shown is {} p&&p.Selected+1<p.Pages;
   scale.IsEnabled=!busy&&shown!=null;
   linkPath.Text=state.Link is {} l?l.File.Path:UiText.Get("DrawingLinkEmpty");
   linkPath.ToolTip=linkPath.Text;
  }
  void ResetStatus()=>status.Text=state.Link==null?UiText.Get("DrawingLinkEmpty"):state.CanUse?UiText.Get("DrawingLinkUnchecked"):UiText.Get(state.Archived?"DrawingLinkStaleArchived":"DrawingLinkStale");
  async Task<LocalDrawingState> ReadState(CancellationToken token){
   var current=await Task.Run(()=>LocalDrawingStore.Read(file,project,part),token);
   if(current==null)throw new LinkConflict();return current;
  }
  async Task VerifyCurrent(LocalDrawingState expected,CancellationToken token){
   if(await ReadState(token)!=expected)throw new LinkConflict();
  }
  async Task Run(Func<CancellationToken,Task> work,string? missingNotice=null){
   if(busy)return;busy=true;using var cts=new CancellationTokenSource();operation=cts;Controls();
   try{await work(cts.Token);}
   catch(OperationCanceledException){Clear();status.Text=UiText.Get("DrawingLinkCancelled");}
   catch(LinkConflict){invalidated=true;Clear();status.Text=UiText.Get("DrawingLinkConflict");}
   catch(LinkChanged){Clear();status.Text=UiText.Get("DrawingLinkChanged");}
   catch(LocalDrawingAccess.InitialPathMissing)when(missingNotice!=null){Clear();status.Text=UiText.Get(missingNotice);}
   catch(Exception e)when(ExpectedFileError(e)){Clear();status.Text=UiText.Get("DrawingLinkFileError");}
   finally{operation=null;busy=false;Controls();if(closing)w.Close();}
  }
  attach.Click+=async(_,_)=>{
   if(busy||invalidated||state.Archived)return;
   var pick=new OpenFileDialog{Title=UiText.Get("DrawingLinkSelect"),Filter=UiText.Get("DrawingLinkFilter"),CheckFileExists=true,Multiselect=false};
   if(pick.ShowDialog(w)!=true)return;
   if(state.Link!=null&&MessageBox.Show(w,UiText.Get("DrawingLinkReplace"),"BOMDesk",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   var expected=state;
   await Run(async token=>{
    Clear();await VerifyCurrent(expected,token);
    using var source=await Task.Run(()=>LocalDrawingAccess.Acquire(pick.FileName,token),token);
    token.ThrowIfCancellationRequested();
    if(!await Task.Run(()=>LocalDrawingStore.Attach(file,project,part,expected.RowVersion,expected.CurrentToken,source.Meta),token))throw new LinkConflict();
    state=await ReadState(CancellationToken.None);ResetStatus();
   },"DrawingLinkSelectedMissing");
  };
  unlink.Click+=async(_,_)=>{
   if(busy||invalidated||state.Archived||state.Link==null||MessageBox.Show(w,UiText.Get("DrawingLinkConfirmDetach"),"BOMDesk",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   var expected=state;
   await Run(async token=>{
    Clear();await VerifyCurrent(expected,token);token.ThrowIfCancellationRequested();
    if(!await Task.Run(()=>LocalDrawingStore.Unlink(file,project,part,expected.RowVersion,expected.CurrentToken),token))throw new LinkConflict();
    state=await ReadState(CancellationToken.None);ResetStatus();
   });
  };
  async Task ShowPage(int requested){
   if(busy||invalidated||!state.CanUse||!LocalDrawingPolicy.IsPreview(state.Link!.File.Kind))return;
   var expected=state;var meta=expected.Link!.File;
   await Run(async token=>{
    Clear();await VerifyCurrent(expected,token);
    using var source=await Task.Run(()=>LocalDrawingAccess.Acquire(meta.Path,token),token);
    if(!source.Matches(meta))throw new LinkChanged();
    var result=await Task.Run(()=>Render(source,requested,token),token);
    await VerifyCurrent(expected,token);token.ThrowIfCancellationRequested();
    shown=result;image.Source=result.Picture;pageLabel.Text=(result.Selected+1)+" / "+result.Pages;
    ApplyPreviewScale();viewport.ScrollToHome();
    status.Text=UiText.Get("DrawingLinkVerifiedPreview");
   },expected.Archived?"DrawingLinkMissingArchived":"DrawingLinkMissingActive");
  }
  preview.Click+=async(_,_)=>await ShowPage(0);
  previous.Click+=async(_,_)=>{if(shown is {} p&&p.Selected>0)await ShowPage(p.Selected-1);};
  next.Click+=async(_,_)=>{if(shown is {} p&&p.Selected+1<p.Pages)await ShowPage(p.Selected+1);};
  external.Click+=async(_,_)=>{
   if(busy||invalidated||!state.CanUse||LocalDrawingPolicy.IsPreview(state.Link!.File.Kind))return;
   var expected=state;var meta=expected.Link!.File;
   if(MessageBox.Show(w,UiText.Get("DrawingLinkExternalNotice")+"\n\n"+meta.Path,"BOMDesk",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   await Run(async token=>{
    Clear();await VerifyCurrent(expected,token);
    using var source=await Task.Run(()=>LocalDrawingAccess.Acquire(meta.Path,token),token);
    if(!source.Matches(meta))throw new LinkChanged();
    await VerifyCurrent(expected,token);token.ThrowIfCancellationRequested();
    // Only this explicit user action invokes the OS chooser; BOMDesk cannot attest the chosen viewer's output.
    int hr=source.OpenWith(new WindowInteropHelper(w).Handle);
    status.Text=UiText.Get(hr==0?"DrawingLinkChooserClosed":"DrawingLinkChooserUnavailable");
   },expected.Archived?"DrawingLinkMissingArchived":"DrawingLinkMissingActive");
  };
  close.Click+=(_,_)=>w.Close();
  w.Closing+=(_,e)=>{if(busy){closing=true;operation?.Cancel();e.Cancel=true;}else Clear();};
  ResetStatus();Controls();if(!stillCurrent())return;w.ShowDialog();
 }
}
