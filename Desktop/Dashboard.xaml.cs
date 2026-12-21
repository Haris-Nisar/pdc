using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
namespace Flow;

// The main window never waits for a browser. Session files are read-only inputs.
public partial class Dashboard : Window {
 readonly string docs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"DataFlow V2");
 readonly string history=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DataFlowV2","History");
 readonly string[] tabs=["Sales overview","Performance","Scalability","Worker activity","History"];
 readonly List<Signal> trace=new();
 readonly DispatcherTimer meter=new(){Interval=TimeSpan.FromSeconds(1)}, replay=new(){Interval=TimeSpan.FromMilliseconds(370)};
 readonly Process host=Process.GetCurrentProcess();
 Session session;
 CancellationTokenSource job;
 string folder,import;
 int tab,frame=-1;
 bool dark,setting;
 Brush Ink=>dark?Brushes.WhiteSmoke:Brushes.DarkSlateGray;
 Brush Paper=>dark?Brush("#1D3038"):Brushes.White;
 static SolidColorBrush Brush(string color)=>new((Color)ColorConverter.ConvertFromString(color));
 public Dashboard(){
  InitializeComponent();
  Height=Math.Min(Height,SystemParameters.WorkArea.Height); Width=Math.Min(Width,SystemParameters.WorkArea.Width);
  Mpi.IsChecked=File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Microsoft MPI","Bin","mpiexec.exe"));
  Input.SelectionChanged+=(_,_)=>{if(Input.SelectedIndex!=4)import=null;InvalidateRun();};
  Workers.SelectionChanged+=(_,_)=>InvalidateRun();Repeats.SelectionChanged+=(_,_)=>InvalidateRun();
  Mpi.Click+=(_,_)=>InvalidateRun();Dynamic.Click+=(_,_)=>InvalidateRun();
  Picker.SelectionChanged+=(_,_)=>{if(!setting)Render();};
  for(int i=0;i<tabs.Length;i++){
   int index=i;var b=new Button{Content=tabs[i]};
   b.Click+=(_,_)=>{tab=index;replay.Stop();frame=-1;Render();};Nav.Children.Add(b);
  }
  var cpu=host.TotalProcessorTime;var start=Stopwatch.GetTimestamp();
  meter.Tick+=(_,_)=>{
   host.Refresh();var now=Stopwatch.GetTimestamp();var next=host.TotalProcessorTime;
   double pct=100*(next-cpu).TotalMilliseconds/Environment.ProcessorCount/Bench.ToMs(now-start);
   Meter.Text=$"Host CPU {Math.Clamp(pct,0,100):F1}%    RAM {host.WorkingSet64/1048576} MB";
   cpu=next;start=now;
  };
  replay.Tick+=(_,_)=>{if(frame+1<trace.Count){frame++;Render();}else replay.Stop();};
  Closing+=(_,e)=>{if(job!=null){job.Cancel();e.Cancel=true;}else{meter.Stop();replay.Stop();host.Dispose();}};
  Loaded+=(_,_)=>{
   meter.Start();Status.Text="Ready. Full lab runs 10K, 100K and 1M rows with both 2 and 4 workers.";
   Render();
   try{
    var last=Files().FirstOrDefault();
    if(last!=null)Restore(last.FullName);
    else Sample();
   }catch(Exception ex){Status.Text=ex.Message;}
  };
 }
 void Sample(){
  Body.Children.Clear();
  var o=Orders.Generate(8);var v=Bench.Reference(o);
  Sales(new(o.Name,o.Count,o.Cities,o.Products,v,new()));
  Status.Text="Sample preview • 8 orders. Select Run selected to measure performance or open an existing Session.json.";
 }
 IEnumerable<FileInfo> Files(){
  var list=new List<FileInfo>();
  if(Directory.Exists(docs))foreach(var dir in new DirectoryInfo(docs).EnumerateDirectories("DataFlow_*")){
   var f=new FileInfo(Path.Combine(dir.FullName,"Session.json"));if(f.Exists)list.Add(f);
  }
  if(Directory.Exists(history))list.AddRange(new DirectoryInfo(history).GetFiles("DataFlow_*.json"));
  return list.OrderByDescending(f=>f.LastWriteTimeUtc).Take(30);
 }
 void InvalidateRun(){
  if(setting)return;
  session=null;folder=null;Save.IsEnabled=false;Picker.Visibility=Visibility.Collapsed;trace.Clear();frame=-1;replay.Stop();
  Status.Text="Settings changed. Run a new comparison to enable export.";Render();
 }
 void Present(Session value,string origin,bool saved){
  setting=true;session=value;folder=origin;
  Picker.ItemsSource=value.Reports.Select(r=>$"{r.Count:N0} rows").ToArray();
  Picker.SelectedIndex=value.Reports.Count-1;Picker.Visibility=Visibility.Visible;
  Save.IsEnabled=true;setting=false;tab=value.Settings.Lab?1:0;
  Status.Text=$"{(saved?"Saved session":"Totals match")}   •   {value.When:g}   •   {value.Settings.Repeats} samples   •   {value.Reports.Count} dataset(s)   •   Select rows above to inspect results.";
  Render();
 }
 void Restore(string path){
  try{
   var s=Sessions.Read(path);replay.Stop();frame=-1;trace.Clear();
   Present(s,Path.GetDirectoryName(path)==history?null:Path.GetDirectoryName(path),true);
  }catch(Exception ex){Status.Text="Could not open session. "+ex.Message;}
 }
 void Read(object sender,RoutedEventArgs e){
  var d=new OpenFileDialog{Filter="DataFlow session|*.json"};
  if(Directory.Exists(docs))d.InitialDirectory=docs;
  if(d.ShowDialog()==true)Restore(d.FileName);
 }
 void Open(object sender,RoutedEventArgs e){
  try{string path=folder??docs;Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
  catch(Exception ex){Status.Text=ex.Message;}
 }
 void Export(object sender,RoutedEventArgs e){
  if(session==null)return;
  var d=new OpenFolderDialog();
  if(d.ShowDialog()==true)try{folder=Exports.Save(session,d.FolderName);Status.Text="Saved to "+folder;}catch(Exception ex){Status.Text=ex.Message;}
 }
 void Theme(object sender,RoutedEventArgs e){dark=!dark;Toggle.Content=dark?"Light mode":"Dark mode";Render();}
 void Stop(object sender,RoutedEventArgs e)=>job?.Cancel();
 async void Full(object sender,RoutedEventArgs e)=>await Run(true);
 async void Selected(object sender,RoutedEventArgs e)=>await Run(false);
 async void Import(object sender,RoutedEventArgs e){
  var d=new OpenFileDialog{Filter="CSV orders|*.csv"};if(d.ShowDialog()!=true)return;
  if(Input.Items.Count==4)Input.Items.Add(new ComboBoxItem{Content="Imported CSV"});
  Input.SelectedIndex=4;import=d.FileName;await Run(false);
 }
 async Task Run(bool lab){
  if(job!=null)return;
  InvalidateRun();job=new();var token=job.Token;
  Controls.IsEnabled=Load.IsEnabled=false;Cancel.Visibility=Visibility.Visible;tab=3;Render();
  try{
   var config=new Config(new[]{8,10000,100000,1000000,0}[Input.SelectedIndex],lab?0:new[]{0,2,4}[Workers.SelectedIndex],Dynamic.IsChecked==true,Mpi.IsChecked==true,20+5*Repeats.SelectedIndex,lab);
   var watch=Stopwatch.StartNew();
   var result=await Task.Run(()=>Bench.Run(config,config.N==0&&!lab?Orders.Load(import):null,s=>Dispatcher.InvokeAsync(()=>{
    if(token.IsCancellationRequested||job==null)return;
    trace.Add(s);if(watch.ElapsedMilliseconds>120){Status.Text=s.Text;if(tab==3)Render();watch.Restart();}
   }),token));
   token.ThrowIfCancellationRequested();Present(result,null,false);
   try{
    Directory.CreateDirectory(history);
    File.WriteAllText(Path.Combine(history,result.Id+".json"),JsonSerializer.Serialize(result));
    foreach(var old in new DirectoryInfo(history).GetFiles("DataFlow_*.json").OrderByDescending(f=>f.LastWriteTimeUtc).Skip(20))old.Delete();
   }catch(Exception ex){Status.Text+=" History unavailable. "+ex.Message;}
   if(lab)try{folder=Exports.Save(result,docs);Status.Text+=" Saved to "+folder;}catch(Exception ex){Status.Text+=" Auto-export failed. Use Export. "+ex.Message;}
  }catch(Exception ex){Status.Text=ex is OperationCanceledException?"Cancelled.":ex.Message;}
  finally{job.Dispose();job=null;Controls.IsEnabled=Load.IsEnabled=true;Cancel.Visibility=Visibility.Collapsed;if(tab==3)Render();}
 }
 TextBlock Text(string s,double n=14)=>new(){Text=s,FontSize=n,Foreground=Ink,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(3,3,3,5),FontWeight=n>=17?FontWeights.SemiBold:FontWeights.Normal};
 StackPanel Card(string title,Panel parent=null){
  var box=new StackPanel();box.Children.Add(Text(title,18));
  (parent??Body).Children.Add(new Border{Background=Paper,Child=box,CornerRadius=new CornerRadius(10),Padding=new Thickness(14),Margin=new Thickness(4)});
  return box;
 }
 void Bar(StackPanel panel,string label,double value,double max,string caption,string color="#0BA68B"){
  var line=new DockPanel();var amount=Text(caption);DockPanel.SetDock(amount,Dock.Right);line.Children.Add(amount);line.Children.Add(Text(label));panel.Children.Add(line);
  panel.Children.Add(new Border{Height=8,Margin=new Thickness(3,0,3,7),CornerRadius=new CornerRadius(4),Background=Brush(dark?"#314651":"#E8F0EF"),Child=new System.Windows.Shapes.Rectangle{Fill=Brush(color),RadiusX=4,RadiusY=4,RenderTransform=new ScaleTransform(max>0?Math.Clamp(value/max,0,1):0,1)}});
 }
 void Sales(Report r){
  var head=Card($"{r.Name}   •   {r.Count:N0} order lines");
  head.Children.Add(Text($"PKR {r.Sales:N2}     /     {r.Units:N0} units     /     {r.Products.Length} distinct products",19));
  var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};Body.Children.Add(grid);
  void Show(string label,string[] names,long[] vals,bool city){
   var panel=Card(label,grid);long max=vals.Max();
   foreach(var i in Enumerable.Range(0,vals.Length).OrderByDescending(i=>vals[i]).Take(50))
    Bar(panel,names[i],vals[i],max,city?(vals[i]/100m).ToString("N2"):vals[i].ToString("N0"),city?"#0BA68B":"#6385CF");
   if(vals.Length>50)panel.Children.Add(Text("Top 50 shown. Export for the complete list."));
  }
  Show("Products · units sold",r.Products,r.Values.Skip(r.Cities.Length).ToArray(),false);
  Show("Cities · PKR",r.Cities,r.Values.Take(r.Cities.Length).ToArray(),true);
 }
 void Performance(Report r){
  var fastest=r.Runs.OrderBy(m=>m.Median).Take(2).ToArray();
  var top=Card($"{r.Count:N0} rows   /   Lowest median: {r.Best.Label}   •   {r.Best.Median:F6} ms");
  if(fastest.Length==2&&fastest[1].Median-fastest[0].Median<=fastest.Sum(m=>m.Mad))
   top.Children.Add(Text("The two fastest times are close relative to their variation. Repeat before picking a winner."));
  var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};Body.Children.Add(grid);
  var time=Card("Median time · ms",grid);var speed=Card("Speedup and efficiency",grid);
  double max=r.Runs.Max(m=>m.Median),best=r.Runs.Max(r.Speed);
  foreach(var m in r.Runs){
   var c=m.Mode=="MPI"?"#8D76CE":m.Mode=="Sequential"?"#648BD2":m.Mode.Contains("dynamic")?"#D38C44":"#0BA68B";
   Bar(time,m.Label,m.Median,max,$"{m.Median:F6}",c);
   Bar(speed,m.Label,r.Speed(m),best,$"{r.Speed(m):F3}×   /   {100*r.Speed(m)/m.Workers:F2}%",c);
  }
  var stats=Card("Timing details · median absolute deviation and MPI phases");
  foreach(var m in r.Runs){
   string line=$"{m.Label}   •   batch {m.Batch}   •   MAD {m.Mad:F6} ms";
   if(m.Mode=="MPI"){
    double Mid(Func<Sample,double> get)=>Measurement.Mid(m.Samples.Select(get));
    line+=$"   •   Scatter {Mid(t=>t.Scatter):F5}   Map {Mid(t=>t.Compute):F5}   Reduce {Mid(t=>t.Reduce):F5}   Comm. {Mid(t=>t.Scatter+t.Reduce):F5} ms";
   }
   stats.Children.Add(Text(line));
  }
 }
 void Render(){
  Background=Brush(dark?"#102229":"#EDF3F2");Status.Foreground=Ink;Body.Children.Clear();
  for(int i=0;i<Nav.Children.Count;i++){
   var b=(Button)Nav.Children[i];b.Background=Brush(i==tab?"#006958":"#DDEBE8");b.Foreground=i==tab?Brushes.White:Brushes.DarkSlateGray;
  }
  if(tab==4){
   var h=Card("Saved sessions   /   Most recent first");
   try{foreach(var f in Files()){
    var b=new Button{Content=$"{f.LastWriteTime:g}     {((f.Name=="Session.json")?f.Directory.Name:f.Name)}",IsEnabled=job==null,HorizontalContentAlignment=HorizontalAlignment.Left};
    b.Click+=(_,_)=>Restore(f.FullName);h.Children.Add(b);
   }}catch(Exception ex){h.Children.Add(Text(ex.Message));}
   return;
  }
  if(tab==3){
   var panel=Card("Split   →   Map   →   Join   →   Reduce   →   Verify");
   if(trace.Count==0){panel.Children.Add(Text("Run a new comparison for a live diagnostic trace. Saved sessions contain measured results only."));return;}
   int j=frame<0?trace.Count-1:frame;var item=trace[j];panel.Children.Add(Text(item.Stage+"   /   "+item.Text,17));
   if(item.Counts!=null)for(int i=0;i<item.Counts.Length;i++)Bar(panel,"Worker "+(i+1),item.Counts[i],item.Counts.Max(),item.Counts[i].ToString("N0")+" rows");
   var play=new Button{Content="Replay recorded activity",IsEnabled=job==null};play.Click+=(_,_)=>{frame=-1;replay.Start();};panel.Children.Add(play);
   foreach(var s in trace.Take(j+1).Reverse().Take(12))panel.Children.Add(Text(s.Stage+"    "+s.Text,13));
   return;
  }
  if(session==null){Body.Children.Add(Text(job==null?"Choose a dataset or open a saved Session.json.":"Benchmark in progress…"));return;}
  var r=session.Reports[Math.Max(0,Picker.SelectedIndex)];
  if(tab==0)Sales(r);
  if(tab==1)Performance(r);
  if(tab==2){
   var max=session.Reports.SelectMany(x=>x.Runs.Select(x.Speed)).Max();
   foreach(var a in session.Reports){
    var panel=Card($"{a.Count:N0} rows   /   Speedup over sequential");
    foreach(var m in a.Runs)Bar(panel,m.Label,a.Speed(m),max,$"{a.Speed(m):F3}×   •   {m.Median:F6} ms");
   }
  }
 }
}
