using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
namespace CertDesk.Client;
public partial class App : Application {
 protected override async void OnStartup(StartupEventArgs e){
  base.OnStartup(e);UiText.Init();
  if(e.Args.Length==2&&e.Args[0]=="--ui-smoke"){
   try {var w=new MainWindow();var result=await w.RunSmoke();File.WriteAllText(e.Args[1],"PASS\n"+result);Shutdown(0);}
   catch(Exception ex){File.WriteAllText(e.Args[1],"FAIL\n"+ex);Shutdown(1);}return;
  }
  if (e.Args.Length==2 && (e.Args[0]=="--xlsx-test" || e.Args[0]=="--xlsx-api-smoke"))
  {
   try
   {
    var result=e.Args[0]=="--xlsx-test"?XlsxBomTests.Check():await new MainWindow().RunXlsxImportSmoke();
    File.WriteAllText(e.Args[1],"PASS\n"+result);Shutdown(0);
   }
   catch(Exception ex){File.WriteAllText(e.Args[1],"FAIL\n"+ex);Shutdown(1);}
   return;
  }
  if (e.Args.Length==2 && e.Args[0]=="--preview"){
   try {
    var w=new MainWindow(); w.SeedPreview();
    var view=(FrameworkElement)w.Content; w.Content=null;
    var size=new Size(1240,758); view.Width=size.Width; view.Height=size.Height;
    view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
    var bitmap=new RenderTargetBitmap(1240,758,96,96,PixelFormats.Pbgra32);bitmap.Render(view);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
    using(var output=File.Create(e.Args[1])) png.Save(output);
    Shutdown(0);
   } catch(Exception ex){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"preview-error.txt"),ex.ToString());Shutdown(1);} return;
  }
  if(e.Args.Length==3&&e.Args[0]=="--bom-local-backup"){try{EmbeddedDatabase.RestoreCopy(e.Args[1],e.Args[2]);Shutdown(0);}catch{Shutdown(12);}return;}
  if(e.Args.Length==2&&e.Args[0]=="--bom-local-check"){try{EmbeddedDatabase.Check(e.Args[1]);Shutdown(0);}catch{Shutdown(12);}return;}
  if(e.Args.SequenceEqual(["--bom-company"])){var login=CompanyLogin.Open();if(login==null){Shutdown(0);return;}ShutdownMode=ShutdownMode.OnLastWindowClose;MainWindow=new BomDeskWindow(login.Value.Api,login.Value.Session);MainWindow.Show();return;}
  if(e.Args.SequenceEqual(["--legacy-linked-review"])){ShutdownMode=ShutdownMode.OnLastWindowClose;MainWindow=new MainWindow();MainWindow.Show();return;}
  try{string path=e.Args.Length==2&&e.Args[0]=="--bom-local"?e.Args[1]:e.Args.Length==0?EmbeddedPaths.Preferred():throw new ArgumentException("Unsupported mode.");
   EmbeddedPaths.Current=EmbeddedDatabase.CheckPath(path);var db=new EmbeddedDatabase(path);ShutdownMode=ShutdownMode.OnLastWindowClose;MainWindow=new BomDeskWindow(db);MainWindow.Show();
  }catch(Exception ex)when(ex is IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException){MessageBox.Show(UiText.Get("LocalStorageError"),"BOMDesk",MessageBoxButton.OK,MessageBoxImage.Warning);Shutdown(12);}
 }
}
