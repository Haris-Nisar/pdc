using System.Windows;
using System.IO;
using System.Text.Json;
using System.Diagnostics;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace Flow;
public partial class App:Application{}
public partial class Lab:Window{
 readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DataFlowV2");
 readonly string docs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"DataFlow V2");
 WebView2 view;
 CancellationTokenSource running;
 Orders imported;
 Session current;
 string output;
 bool closed,ready,basic;
 const string Page="https://dataflow.invalid/lab.html";
 void Log(string text){
  try{Directory.CreateDirectory(root);File.AppendAllText(Path.Combine(root,"startup.log"),$"{DateTime.Now:s} {text}\n");}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void Manual(object sender,RoutedEventArgs e)=>Fallback("Basic mode selected.");
 void Fallback(string reason){
  if(closed||basic||running!=null)return;
  basic=true;timer.Stop();Log(reason);Status.Text="DataFlow 2.1   /   Basic mode";Switch.Visibility=Visibility.Collapsed;
  Host.Children.Clear();view?.Dispose();view=null;
  Host.Children.Add(new Basic(reason,docs));
 }
 async Task Watch(){
  await Task.Delay(15000);
  if(!ready)Fallback("Dashboard did not respond within 15 seconds.");
 }
 readonly System.Windows.Threading.DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(800)};
 readonly Process host=Process.GetCurrentProcess();
 TimeSpan lastCpu;long last;
 void Send(string kind,object data){
  if(closed||basic||!ready)return;
  try{view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{kind,data}));}
  catch(Exception ex){Log(ex.Message);Status.Text="Dashboard connection failed. Select Basic mode."; }
 }
 public Lab(){
  InitializeComponent();
  Closing+=(_,e)=>{if(running!=null){running.Cancel();e.Cancel=true;return;}closed=true;timer.Stop();view?.Dispose();};
  Loaded+=Boot;
 }
 async void Boot(object sender,RoutedEventArgs e){
  _=Watch();
  try{
   Directory.CreateDirectory(root);
   view=new WebView2();Host.Children.Add(view);
   var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"WebView21"));
   if(closed||basic)return;
   await view.EnsureCoreWebView2Async(env);
   if(closed||basic)return;
   var web=view.CoreWebView2;
   web.Settings.AreDefaultContextMenusEnabled=false;web.Settings.AreDevToolsEnabled=false;
   web.Settings.AreBrowserAcceleratorKeysEnabled=false;
   web.NewWindowRequested+=(_,a)=>a.Handled=true;
   using var html=new StreamReader(typeof(Lab).Assembly.GetManifestResourceStream("Lab.html"));
   bool mpiAvailable=File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Microsoft MPI","Bin","mpiexec.exe"));
   var bytes=System.Text.Encoding.UTF8.GetBytes(html.ReadToEnd().Replace("/*AUTOMPI*/false",mpiAvailable?"true":"false"));
   // Serve only the in-memory document. No HTTP server or remote page.
   web.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
   web.WebResourceRequested+=(_,a)=>{
    bool local=a.Request.Uri==Page;
    a.Response=env.CreateWebResourceResponse(new MemoryStream(local?bytes:Array.Empty<byte>()),local?200:404,local?"OK":"Not Found","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
   };
   web.NavigationStarting+=(_,a)=>{if(a.Uri!=Page)a.Cancel=true;};
   web.NavigationCompleted+=(_,a)=>{
    Log("Navigation "+a.IsSuccess+" "+a.WebErrorStatus);
    if(!a.IsSuccess)Dispatcher.InvokeAsync(()=>Fallback("Navigation failed: "+a.WebErrorStatus));
   };
   web.ProcessFailed+=(_,a)=>Dispatcher.InvokeAsync(()=>{Status.Text="Dashboard process stopped. Select Basic mode.";Fallback("WebView process stopped.");});
   web.WebMessageReceived+=(_,a)=>{if(a.Source==Page&&!basic&&!closed)Receive(a.WebMessageAsJson);};
   web.Navigate(Page);
   lastCpu=host.TotalProcessorTime;last=Stopwatch.GetTimestamp();
   timer.Tick+=(_,_)=>{
    host.Refresh();var cpu=host.TotalProcessorTime;long now=Stopwatch.GetTimestamp();
    var pct=100*(cpu-lastCpu).TotalMilliseconds/(Environment.ProcessorCount*Bench.ToMs(now-last));
    lastCpu=cpu;last=now;
    Send("meter",new{cpu=Math.Clamp(pct,0,100),ram=host.WorkingSet64/1048576});
   };timer.Start();
  }catch(Exception ex){Fallback("Dashboard initialization failed. "+ex.Message);}
 }
 string HistoryDir=>Path.Combine(root,"History");
 FileInfo[] Files()=>Directory.CreateDirectory(HistoryDir).GetFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();
 void History()=>Send("history",Files().Take(20).Select(f=>new{file=f.Name,date=f.LastWriteTime.ToString("g")}).ToArray());
 async void Receive(string raw){bool owns=false;
  try{
   var msg=JsonSerializer.Deserialize<JsonElement>(raw);
   string cmd=msg.GetProperty("cmd").GetString();
   if(cmd=="stop"){running?.Cancel();return;}
   if(running!=null)return;
   switch(cmd){
    case "hello":ready=true;Status.Text="DataFlow 2.1   /   Dashboard connected";Log("Connected");History();break;
    case "invalidate":current=null;output=null;break;
    case "open":
     if(output!=null&&Directory.Exists(output))Process.Start(new ProcessStartInfo(output){UseShellExecute=true});break;
    case "import":{
     var box=new OpenFileDialog{Filter="Order files|*.csv"};
     if(box.ShowDialog()!=true){Send("dismiss",false);break;}
     current=null;output=null;owns=true;Switch.IsEnabled=false;running=new();
     var loaded=await Task.Run(()=>Orders.Load(box.FileName));
     running.Token.ThrowIfCancellationRequested();imported=loaded;
     Send("imported",new{loaded.Name,loaded.Count});break;
    }
    case "recall":{
     var file=Files().Single(f=>f.Name==msg.GetProperty("file").GetString());
     current=JsonSerializer.Deserialize<Session>(File.ReadAllText(file.FullName));output=null;
     Send("done",new{session=current,path=output,history=true});break;
    }
    case "export":{
     if(current==null)throw new Exception("Run a comparison first.");
     var picker=new OpenFolderDialog{Title="Choose a folder for a new results directory"};
     if(picker.ShowDialog()==true){output=Exports.Save(current,picker.FolderName);Send("saved",output);}
     break;
    }
    case "run":{
     var cfg=msg.GetProperty("settings").Deserialize<Config>();
     current=null;output=null;owns=true;Switch.IsEnabled=false;running=new();var token=running.Token;
     var r=await Task.Run(()=>Bench.Run(cfg,imported,sig=>Dispatcher.InvokeAsync(()=>Send("progress",sig)),token));
     token.ThrowIfCancellationRequested();current=r;
     string warning="";
     try{
      Directory.CreateDirectory(HistoryDir);
      File.WriteAllText(Path.Combine(HistoryDir,r.Id+".json"),JsonSerializer.Serialize(r));
      foreach(var file in Files().Skip(20))file.Delete();
      History();
     }catch(Exception ex){warning="History unavailable. "+ex.Message;}
     if(cfg.Lab)try{output=Exports.Save(r,docs);}catch(Exception ex){warning+=" Auto-export failed. Use Export. "+ex.Message;}
     Send("done",new{session=r,path=output,history=false,warning});break;
    }
   }
  }catch(Exception ex){Send("error",ex is OperationCanceledException?"Cancelled. No incomplete results saved.":ex.Message);}
  finally{if(owns){Switch.IsEnabled=true;running.Dispose();running=null;}}
 }
}
