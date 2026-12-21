using System.Diagnostics;
using static System.Diagnostics.Stopwatch;

public record Config(int N,int W,bool Dynamic,bool Mpi,int Repeats,bool Lab);
public record Signal(string Stage,string Text,int[] Counts=null);
public record Sample(double Ms,double Scatter,double Compute,double Reduce);
public record Measurement(string Mode,int Workers,int Batch,Sample[] Samples,int[] Counts){
 public static double Mid(IEnumerable<double> values){
  var a=values.Order().ToArray();return (a[(a.Length-1)/2]+a[a.Length/2])/2;
 }
 public double Median=>Mid(Samples.Select(x=>x.Ms));
 public double Mad=>Mid(Samples.Select(x=>Math.Abs(x.Ms-Median)));
 public string Label=>Mode+" · "+Workers;
}
public record Report(string Name,int Count,string[] Cities,string[] Products,long[] Values,List<Measurement> Runs){
 public decimal Sales=>Values.Take(Cities.Length).Sum()/100m;
 public long Units=>Values.Skip(Cities.Length).Sum();
 public Measurement Best=>Runs.MinBy(m=>m.Median);
 public double Speed(Measurement m)=>m.Median>0?Runs[0].Median/m.Median:0;
}
public record Session(DateTime When,Config Settings,List<Report> Reports){
 public string Id=>"DataFlow_"+(Settings.Lab?"Lab":Reports[0].Count.ToString())+"_"+When.ToString("yyyyMMdd_HHmmss_fff");
}
public static class Bench{
 // Each worker owns its key bins. Mapping and local combining share one pass.
 public static void Map(long[] rows,int lo,int hi,int cities,long[] bins){
  for(int i=lo*4;i<hi*4;i+=4){
   bins[rows[i]]+=rows[i+2]*rows[i+3];bins[cities+rows[i+1]]+=rows[i+2];
  }
 }
 public static long[] Reference(Orders o){
  // Independent scalar oracle uses a separate loop with checked arithmetic.
  var r=new long[o.Keys];
  checked{for(int j=0;j<o.Count;j++){
   int i=j*4;long units=o.Rows[i+2];r[o.Cities.Length+o.Rows[i+1]]+=units;
   r[o.Rows[i]]+=o.Rows[i+3]*units;
  }}
  return r;
 }
 public static int Batch(int n)=>Math.Clamp(400000/n,1,128);
 public static double ToMs(long t)=>t*1000d/Frequency;
 public static Measurement Local(Orders o,int w,bool dynamicMode,int repetitions,long[] expected,Action<Signal> notify,CancellationToken ct){
  int batch=Batch(o.Count),cursor=0,chunk=Math.Max(1,(o.Count+w*16-1)/(w*16));
  string mode=w==1?"Sequential":dynamicMode?"TPL dynamic":"TPL static";
  var bins=Enumerable.Range(0,w).Select(_=>new long[o.Keys]).ToArray();
  long[] final=w==1?bins[0]:new long[o.Keys];
  int[] counts=new int[w],snapshot=null;
  var options=new ParallelOptions{MaxDegreeOfParallelism=w};
  bool trace=true;
  var gate=new object();
  void Worker(int i){
   var local=bins[i];Array.Clear(local);int done=0;
   void Part(int a,int b){
    Map(o.Rows,a,b,o.Cities.Length,local);done+=b-a;
    if(trace)lock(gate){
     counts[i]=done;
     notify(new("Map",mode+" • partition "+(i+1),(int[])counts.Clone()));
    }
   }
   if(!dynamicMode)Part(i*o.Count/w,(i+1)*o.Count/w);
   else while(true){
    int start=Interlocked.Add(ref cursor,chunk)-chunk;
    if(start>=o.Count)break;
    Part(start,Math.Min(o.Count,start+chunk));
   }
  }
  Action<int> action=Worker;
  void Job(){
   cursor=0;
   if(w==1){Worker(0);return;}
   Parallel.For(0,w,options,action);
   // All workers have joined. No writes to local bins during reduction.
   if(trace)notify(new("Join","All partitions complete",(int[])counts.Clone()));
   Array.Clear(final);
   foreach(var local in bins)for(int j=0;j<final.Length;j++)final[j]+=local[j];
  }
  void Verify(){if(!expected.AsSpan().SequenceEqual(final))throw new InvalidDataException(mode+" result mismatch");}
  notify(new("Split",mode+" • "+w+" worker(s)",new int[w]));
  Job();Verify();trace=false;snapshot=(int[])counts.Clone();
  if(snapshot.Sum()!=o.Count)throw new InvalidDataException("Incomplete partition");
  notify(new("Reduce",mode+" • warm-up",snapshot));
  var samples=new List<Sample>();
  for(int i=-3;i<repetitions;i++){
   ct.ThrowIfCancellationRequested();
   long t=GetTimestamp();
   for(int j=0;j<batch;j++)Job();
   double ms=ToMs(GetTimestamp()-t)/batch;
   Verify();
   if(i>=0)samples.Add(new(ms,0,ms,0));
   if(i>=0&&(i%5==4||i==repetitions-1))notify(new("Verify",$"{mode} · {w} | {i+1}/{repetitions} samples",snapshot));
  }
  return new(mode,w,batch,samples.ToArray(),snapshot);
 }
 public static Session Run(Config config,Orders input,Action<Signal> log,CancellationToken token=default){
  if(config.Repeats is not(20 or 25 or 30)||config.W is not(0 or 2 or 4))throw new ArgumentException("Invalid worker or sample count");
  var session=new Session(DateTime.Now,config,new());
  foreach(int n in config.Lab?new[]{10000,100000,1000000}:new[]{config.N}){
   token.ThrowIfCancellationRequested();
   Orders o=n==0?input??throw new ArgumentException("Import a CSV first"):Orders.Generate(n);
   log(new("Input",$"{o.Count:N0} rows • {o.Name}"));
   var expected=Reference(o);
   var runs=new List<Measurement>{Local(o,1,false,config.Repeats,expected,log,token)};
   foreach(var w in config.Lab||config.W==0?new[]{2,4}:new[]{config.W}){
    runs.Add(Local(o,w,false,config.Repeats,expected,log,token));
    if(config.Dynamic)runs.Add(Local(o,w,true,config.Repeats,expected,log,token));
    if(config.Mpi){
     var (m,answer)=Launcher.Run(o,w,config.Repeats,log,token);
     if(m.Workers!=w||m.Samples.Length!=config.Repeats||!answer.SequenceEqual(expected))throw new InvalidDataException("MPI validation failed");
     runs.Add(m);
    }
   }
   session.Reports.Add(new(o.Name,o.Count,o.Cities,o.Products,expected,runs));
   log(new("Verify",$"{o.Count:N0} rows • all totals match"));
  }
  return session;
 }
}
public record Wire(Measurement Run,long[] Values);
