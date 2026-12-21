using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.IO;
using Microsoft.Win32;
using System.Diagnostics;
namespace Flow;
// Native controls remain usable without the embedded HTML dashboard.
public class Basic : ScrollViewer {
 readonly string folder;
 readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6)};
 readonly TextBox result=new(){IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=14,Margin=new Thickness(6),Padding=new Thickness(12),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
 readonly WrapPanel controls=new();
 readonly CheckBox mpi=new(){Content="Include MPI",Margin=new Thickness(10),VerticalAlignment=VerticalAlignment.Center};
 readonly CheckBox dyn=new(){Content="Dynamic TPL",IsChecked=true,Margin=new Thickness(10),VerticalAlignment=VerticalAlignment.Center};
 readonly ComboBox size=new(){ItemsSource=new[]{"8 sample orders","10,000 orders","100,000 orders","1,000,000 orders"},SelectedIndex=0,Margin=new Thickness(6),Padding=new Thickness(8)};
 readonly ComboBox repeats=new(){ItemsSource=new[]{"20 samples","25 samples","30 samples"},SelectedIndex=1,Margin=new Thickness(6),Padding=new Thickness(8)};
 readonly Button open=new(){Content="Open results",IsEnabled=false},stop=new(){Content="Cancel",IsEnabled=false};
 CancellationTokenSource job;
 string dest;
 public Basic(string reason,string docs){
  folder=docs;Background=Brushes.WhiteSmoke;FontSize=15;
  var box=new StackPanel{Margin=new Thickness(22)};Content=box;
  box.Children.Add(new TextBlock{Text="DataFlow   /   Benchmark Lab",FontSize=26,Foreground=Brushes.DarkSlateGray,FontWeight=FontWeights.Bold});
  box.Children.Add(new TextBlock{Text=reason+"  This view uses the same C# engine. All runs use 2 and 4 workers plus the sequential baseline.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6,12,6,10)});
  mpi.IsChecked=File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Microsoft MPI","Bin","mpiexec.exe"));
  box.Children.Add(controls);controls.Children.Add(size);controls.Children.Add(repeats);controls.Children.Add(mpi);controls.Children.Add(dyn);
  var actions=new WrapPanel();box.Children.Add(actions);
  void Add(Button b,RoutedEventHandler handler){b.Padding=new Thickness(13,7,13,7);b.Margin=new Thickness(5);b.Click+=handler;actions.Children.Add(b);}
  Add(new Button{Content="Run selected"},async(_,_)=>await Run(false));
  Add(new Button{Content="Run full lab",Background=Brushes.Teal,Foreground=Brushes.White},async(_,_)=>await Run(true));
  Add(new Button{Content="Import CSV"},async(_,_)=>{if(job!=null)return;var dialog=new OpenFileDialog{Filter="CSV files|*.csv"};if(dialog.ShowDialog()==true)await Run(false,dialog.FileName);});
  Add(stop,(_,_)=>job?.Cancel());
  Add(open,(_,_)=>{try{Process.Start(new ProcessStartInfo(dest){UseShellExecute=true});}catch(Exception ex){status.Text=ex.Message;}});
  box.Children.Add(status);box.Children.Add(result);
  status.Text="Select Run selected for a sample check, or Run full lab for 10K, 100K and 1M rows.";
  Loaded+=(_,_)=>Window.GetWindow(this).Closing+=(_,e)=>{if(job!=null){job.Cancel();e.Cancel=true;}};
 }
 async Task Run(bool lab,string file=null){
  if(job!=null)return;
  job=new();var token=job.Token;controls.IsEnabled=open.IsEnabled=false;stop.IsEnabled=true;
  var cfg=new Config(file!=null?0:new[]{8,10000,100000,1000000}[size.SelectedIndex],0,dyn.IsChecked==true,mpi.IsChecked==true,20+5*repeats.SelectedIndex,lab);
  status.Text="Preparing orders…";result.Text="";
  try{
   var session=await Task.Run(()=>Bench.Run(cfg,file==null?null:Orders.Load(file),s=>Dispatcher.InvokeAsync(()=>{if(job!=null)status.Text=s.Text;}),token));
   token.ThrowIfCancellationRequested();
   var text=new System.Text.StringBuilder();
   foreach(var r in session.Reports){
    text.AppendLine($"{r.Name}   |   {r.Count:N0} rows   |   PKR {r.Sales:N2}   |   {r.Units:N0} units   |   {r.Products.Length} products");
    text.AppendLine("Mode / workers         Median ms    Speedup    Efficiency    MPI comm. ms");
    foreach(var m in r.Runs){
     string comm=m.Mode=="MPI"?Measurement.Mid(m.Samples.Select(t=>t.Scatter+t.Reduce)).ToString("F6"):"-";
     text.AppendLine($"{m.Label,-21} {m.Median,10:F6}   {r.Speed(m),6:F3}x   {100*r.Speed(m)/m.Workers,8:F2}%   {comm,12}");
    }
    text.AppendLine($"Lowest median: {r.Best.Label}");
    text.AppendLine(string.Join("   |   ",r.Products.Take(30).Select((v,i)=>v+" "+r.Values[r.Cities.Length+i])));
    text.AppendLine(string.Join("   |   ",r.Cities.Take(30).Select((v,i)=>v+" PKR "+r.Values[i]/100m)));text.AppendLine();
   }
   result.Text=text.ToString();
   dest=Exports.Save(session,folder);open.IsEnabled=true;
   status.Text="Totals match. Saved to "+dest;
  }catch(OperationCanceledException){status.Text="Run cancelled.";}
  catch(Exception ex){status.Text=ex.Message;}
  finally{job.Dispose();job=null;controls.IsEnabled=true;stop.IsEnabled=false;}
 }
}
