using System.Diagnostics;
using System.Text.Json;
public static class Launcher{
 public static Wire Run(Orders o,int w,int repeats,Action<Signal> log,CancellationToken token){
  bool win=OperatingSystem.IsWindows();
  string exe=win?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Microsoft MPI","Bin","mpiexec.exe"):"mpirun";
  if(win&&!File.Exists(exe))throw new FileNotFoundException("Install Microsoft MPI Runtime in Program Files or uncheck MPI.");
  string dir=Directory.CreateTempSubdirectory("DataFlow").FullName;
  try{
   string source=Path.Combine(dir,"input.bin"),result=Path.Combine(dir,"result.json");
   using(var f=new BinaryWriter(File.Create(source))){
    f.Write(o.Count);f.Write(o.Cities.Length);f.Write(o.Keys);f.Write(repeats);f.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(o.Rows.AsSpan()));
   }
   log(new("Split",$"MPI • launching {w} ranks",new int[w]));
   var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
   if(!win)start.ArgumentList.Add("--oversubscribe");
   foreach(string a in new[]{"-n",w.ToString(),Path.Combine(AppContext.BaseDirectory,"MPI",win?"Worker.exe":"Worker"),source,result})start.ArgumentList.Add(a);
   using var process=Process.Start(start);var error=process.StandardError.ReadToEndAsync();
   var clock=Stopwatch.StartNew();int[] counts=new int[w];string last="";
   while(!process.WaitForExit(30)){
    if(token.IsCancellationRequested||clock.Elapsed.TotalMinutes>4){
     process.Kill(true);process.WaitForExit();token.ThrowIfCancellationRequested();throw new TimeoutException("MPI timed out.");
    }
    for(int i=0;i<w;i++){
     if(File.Exists(Path.Combine(dir,"rank"+i)))counts[i]=Math.Clamp(o.Count-i*((o.Count+w-1)/w),0,(o.Count+w-1)/w);
    }
    string state=string.Join(",",counts);
    if(state!=last){log(new("Map","MPI diagnostic • rows mapped per rank",(int[])counts.Clone()));last=state;}
   }
   if(process.ExitCode!=0||!File.Exists(result))throw new Exception("MPI failed. "+error.Result);
   var value=JsonSerializer.Deserialize<Wire>(File.ReadAllText(result));
   log(new("Reduce","MPI • collective reduction complete",value.Run.Counts));return value;
  }finally{Directory.Delete(dir,true);}
 }
}
