using System.Text.Json;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
if(args.Length==2 && args[0]=="--read"){var old=Sessions.Read(args[1]);Console.WriteLine(string.Join(", ",old.Reports.Select(r=>$"{r.Count} rows / {r.Units} units")));return;}
bool mpi=args.Contains("--mpi");
Orders sample=Orders.Load("Samples/orders.csv");
Check(sample.Rows.SequenceEqual(Orders.Generate(8).Rows),"sample CSV");
string tmp=Path.GetTempFileName();
try{
 string header="Order ID,Product,City,Quantity,Unit Price\n";
 foreach(string invalid in new[]{"",header,header+"1,,Multan,1,5","nothing",header+"1,x,y,0,5",header+"1,x,y,2,-1",header+"1,x,y,1,2.111"}){
  File.WriteAllText(tmp,invalid);
  try{Orders.Load(tmp);throw new Exception("Invalid accepted");}catch(FormatException){Console.WriteLine("PASS bad CSV rejected");}
 }
 File.WriteAllText(tmp,header+"1,\"Mouse, blue\",Multan,2,1.25\n2,\"mouse, BLUE\",multan,3,2\n3,USB,Lahore,1,0");
 var custom=Orders.Load(tmp);
 Check(custom.Products.Length==2&&Bench.Reference(custom).SequenceEqual(new long[]{850,0,5,1}),"CSV quoted name, casing, zero price and exact paisa");
 var cancelled=new CancellationToken(true);
 try{Bench.Run(new(8,0,true,false,20,false),null,_=>{},cancelled);throw new Exception("cancel ignored");}catch(OperationCanceledException){Check(true,"cancellation");}
 Directory.CreateDirectory("Build");
 foreach(var cfg in new Config[]{new(0,0,true,mpi,20,false),new(8,0,true,mpi,25,false),new(10000,2,false,false,30,false),new(8,0,true,mpi,25,true)}){
  var signals=new System.Collections.Concurrent.ConcurrentBag<Signal>();
  Session s=Bench.Run(cfg,custom,signals.Add);
  Check(signals.Any(x=>x.Stage=="Join")&&signals.Any(x=>x.Stage=="Verify"),"worker trace and join");
  Check(s.Reports.Count==(cfg.Lab?3:1),"dataset count");
  foreach(var r in s.Reports){
   Check(r.Runs.Count==1+(cfg.W==0?2:1)*(1+(cfg.Dynamic?1:0)+(cfg.Mpi?1:0)),"configuration count "+r.Count);
   Check(r.Runs.All(x=>x.Samples.Length==cfg.Repeats&&x.Median>0&&x.Counts.Sum()==r.Count),"samples and coverage "+r.Count);
   if(cfg.Mpi)Check(r.Runs.Where(m=>m.Mode=="MPI").All(m=>m.Samples.All(t=>Math.Abs(t.Ms-t.Scatter-t.Compute-t.Reduce)<1e-7)),"MPI phases");
   if(r.Count==8)Check(r.Sales==16500&&r.Units==18&&r.Values.SequenceEqual(new long[]{350000,900000,400000,9,3,6}),"Mouse 9 Keyboard 3 USB 6");
   if(r.Count==1000000)Check(r.Sales==4801440000m&&r.Units==2999446,"million row totals");
   if(r.Count==10000)Check(r.Sales==47990000m&&r.Units==30057,"10k totals");
   if(r.Count==100000)Check(r.Sales==480282500m&&r.Units==300122,"100k totals");
   Check(r.Runs.All(m=>Math.Abs(r.Speed(m)*m.Median-r.Runs[0].Median)<1e-7),"speedup");
  }
  var dir=Exports.Save(s,"Build");
  Check(File.ReadAllLines(Path.Combine(dir,"Measurements.csv")).Length==1+s.Reports.Sum(r=>r.Runs.Count)*cfg.Repeats,"raw export count");
  Check(Sessions.Read(Path.Combine(dir,"Session.json")).Reports.Last().Units==s.Reports.Last().Units,"history");
  Check(File.ReadAllText(Path.Combine(dir,"Report.html")).Contains("Lowest observed"),"printable HTML");
  File.WriteAllText($"Build/ui{cfg.N}{cfg.Lab}.json",JsonSerializer.Serialize(s));
 }
}finally{File.Delete(tmp);}
