using System.Text.Json;
public static class Sessions {
 public static Session Read(string path){
  if(new FileInfo(path).Length>32*1024*1024)throw new InvalidDataException("Session file is too large.");
  using var file=File.OpenRead(path);
  var s=JsonSerializer.Deserialize<Session>(file);
  if(s?.Settings==null||s.Reports==null||s.Reports.Count is <1 or >3||s.Settings.Repeats is not(20 or 25 or 30))throw new InvalidDataException("Select a DataFlow V2 Session.json file.");
  foreach(var r in s.Reports){
   if(r.Count<1||r.Count>1000000||r.Cities.Length==0||r.Products.Length==0||r.Values.Length!=r.Cities.Length+r.Products.Length||
     r.Values.Any(x=>x<0)||r.Products.Concat(r.Cities).Any(string.IsNullOrWhiteSpace)||
     r.Runs.Count is <2 or >7||r.Runs[0].Mode!="Sequential"||r.Runs[0].Workers!=1)throw new InvalidDataException("Invalid dataset or baseline.");
   foreach(var m in r.Runs){
    if(m.Workers is not(1 or 2 or 4)||m.Samples.Length!=s.Settings.Repeats||m.Counts.Length!=m.Workers||m.Counts.Any(x=>x<0)||m.Counts.Sum()!=r.Count||
       m.Mode is not("TPL static" or "TPL dynamic" or "Sequential" or "MPI")||
       m.Samples.Any(t=>t.Ms<0||t.Ms>1e10||t.Scatter<0||t.Reduce<0||t.Compute<0))throw new InvalidDataException("Incomplete timing samples or partition counts.");
   }
   _=r.Units;_=r.Sales;
  }
  return s;
 }
}
