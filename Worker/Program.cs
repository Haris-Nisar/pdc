using System.Runtime.InteropServices;
using System.Text.Json;
// Native ABI: MS-MPI uses integer handles on Windows x64. Open MPI uses pointers.
class Program{
 const string Lib="mpi_bridge";
 static nint world,type,sum;
 [DllImport(Lib)]static extern int MPI_Init(nint argc,nint argv);
 [DllImport(Lib)]static extern int MPI_Finalize();
 [DllImport(Lib)]static extern int MPI_Comm_rank(nint c,out int rank);
 [DllImport(Lib)]static extern int MPI_Comm_size(nint c,out int size);
 [DllImport(Lib)]static extern int MPI_Barrier(nint c);
 [DllImport(Lib)]static extern int MPI_Scatter(long[] a,int n,nint t,[Out]long[] b,int k,nint u,int root,nint c);
 [DllImport(Lib)]static extern int MPI_Reduce(long[] a,[Out]long[] b,int n,nint t,nint op,int root,nint c);
 static void Check(int e){if(e!=0)throw new Exception("MPI error "+e);}
 static void Main(string[] args){
  bool win=OperatingSystem.IsWindows();
  var h=NativeLibrary.Load(win?Path.Combine(Environment.SystemDirectory,"msmpi.dll"):"libmpi.so.40");
  NativeLibrary.SetDllImportResolver(typeof(Program).Assembly,(name,_,_)=>name==Lib?h:0);
  nint Handle(int id,string name)=>win?id:NativeLibrary.GetExport(h,"ompi_mpi_"+name);
  world=Handle(0x44000000,"comm_world");type=Handle(0x4c000809,"int64_t");sum=Handle(0x58000003,"op_sum");
  Check(MPI_Init(0,0));
  try{
   Check(MPI_Comm_rank(world,out int rank));Check(MPI_Comm_size(world,out int size));
   using var f=new BinaryReader(File.OpenRead(args[0]));
   int n=f.ReadInt32(),cities=f.ReadInt32(),keys=f.ReadInt32();
   if(n<1||n>1000000||cities<1||keys<=cities||keys>20000||size is not (2 or 4))throw new InvalidDataException();
   int block=(n+size-1)/size;
   var input=new long[rank==0?size*block*4:1];
   int repeats=f.ReadInt32(),batch=Bench.Batch(n);
   if(rank==0)f.BaseStream.ReadExactly(MemoryMarshal.AsBytes(input.AsSpan(0,n*4)));
   var local=new long[block*4];var partial=new long[keys];var output=new long[keys];
   long[] expected=new long[keys];
   if(rank==0)Bench.Map(input,0,n,cities,expected);
   var counts=Enumerable.Range(0,size).Select(i=>Math.Clamp(n-i*block,0,block)).ToArray();
   var samples=new List<Sample>();
   for(int i=-4;i<repeats;i++){
    Check(MPI_Barrier(world));
    long scatter=0,compute=0,reduce=0;
    for(int j=0;j<batch;j++){
     long a=System.Diagnostics.Stopwatch.GetTimestamp();
     Check(MPI_Scatter(input,local.Length,type,local,local.Length,type,0,world));
     long b=System.Diagnostics.Stopwatch.GetTimestamp();
     Array.Clear(partial);Bench.Map(local,0,counts[rank],cities,partial);
     long c=System.Diagnostics.Stopwatch.GetTimestamp();
     if(i==-4&&j==0)File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[1]),"rank"+rank),"ready");
     Check(MPI_Reduce(partial,output,keys,type,sum,0,world));
     long d=System.Diagnostics.Stopwatch.GetTimestamp();
     scatter+=b-a;compute+=c-b;reduce+=d-c;
    }
    if(rank==0){
     if(!expected.SequenceEqual(output))throw new InvalidDataException("MPI reduction mismatch");
     if(i>=0)samples.Add(new(Bench.ToMs(scatter+compute+reduce)/batch,Bench.ToMs(scatter)/batch,Bench.ToMs(compute)/batch,Bench.ToMs(reduce)/batch));
    }
   }
   if(rank==0)File.WriteAllText(args[1],JsonSerializer.Serialize(new Wire(new("MPI",size,batch,samples.ToArray(),counts),output)));
  }finally{MPI_Finalize();}
 }
}
