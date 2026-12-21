using System.Text;
using System.Net;
using System.Text.Json;
using static System.FormattableString;
public static class Exports{
 public static string Save(Session s,string folder){
  Directory.CreateDirectory(folder);
  string name=s.Id;
  for(int i=1;Directory.Exists(Path.Combine(folder,name));i++)name=s.Id+"_"+i;
  string stage=Path.Combine(folder,".tmp-"+Guid.NewGuid());
  Directory.CreateDirectory(stage);
  try{
   using(var f=new StreamWriter(Path.Combine(stage,"Measurements.csv"),false,new UTF8Encoding(true))){
    f.WriteLine("Rows,Mode,Workers,Sample,Batch,Time_ms,Median_ms,MAD_ms,Speedup,Efficiency_pct,MPI_Scatter_ms,MPI_Map_ms,MPI_Reduce_ms,MPI_Communication_ms,Total_PKR,Units,Distinct_products,Verified");
    foreach(var r in s.Reports)foreach(var m in r.Runs){
     int i=0;foreach(var t in m.Samples){
      string mpi=m.Mode=="MPI"?Invariant($"{t.Scatter},{t.Compute},{t.Reduce},{t.Scatter+t.Reduce}"):",,,";
      f.WriteLine(Invariant($"{r.Count},{m.Mode},{m.Workers},{++i},{m.Batch},{t.Ms},{m.Median},{m.Mad},{r.Speed(m)},{100*r.Speed(m)/m.Workers},{mpi},{r.Sales},{r.Units},{r.Products.Length},True"));
     }
    }
   }
   using(var f=new StreamWriter(Path.Combine(stage,"Sales.csv"),false,new UTF8Encoding(true))){
    f.WriteLine("Rows,Metric,Name,Value");
    foreach(var r in s.Reports){
     var labels=r.Cities.Concat(r.Products).ToArray();
     for(int j=0;j<labels.Length;j++){
      string t=labels[j];if("=+-@".Contains(t[0]))t="'"+t;
      f.WriteLine(Invariant($"{r.Count},{(j<r.Cities.Length?"PKR":"Units")},\"{t.Replace("\"","\"\"")}\",{(j<r.Cities.Length?r.Values[j]/100m:r.Values[j])}"));
     }
    }
   }
   File.WriteAllText(Path.Combine(stage,"Report.html"),Html(s));
   File.WriteAllText(Path.Combine(stage,"Session.json"),JsonSerializer.Serialize(s));
   string dest=Path.Combine(folder,name);Directory.Move(stage,dest);return dest;
  }catch{Directory.Delete(stage,true);throw;}
 }
 public static string Html(Session s){
  var h=new StringBuilder("""
<!doctype html><meta charset=utf-8><title>DataFlow | Experimental results</title>
<style>body{font:15px/1.55 'Segoe UI',sans-serif;max-width:960px;margin:4% auto;color:#103b37;padding:0 20px}table{border-collapse:collapse;width:100%;font-variant-numeric:tabular-nums}td,th{text-align:right;padding:7px;border-bottom:1px solid #cbdcd9}td:first-child,th:first-child{text-align:left}th{background:#e5f3ee}section{break-inside:avoid;margin:30px 0}small{color:#45655f}b{color:#00735c}i{display:block;height:5px;background:#00a57c;print-color-adjust:exact}</style>
<h1>DataFlow V2 &nbsp; / &nbsp; Experimental results</h1>
""");
  h.Append($"<p>{s.When:yyyy-MM-dd HH:mm:ss} · {s.Settings.Repeats} measured batches per configuration · median milliseconds per operation. All sales totals verified.</p>");
  foreach(var r in s.Reports){
   h.Append($"<section><h2>{WebUtility.HtmlEncode(r.Name)} · {r.Count:N0} rows</h2><p>PKR {r.Sales:N2} · {r.Units:N0} units · {r.Products.Length:N0} products</p><table><tr><th>Mode · workers<th>Time (ms)<th>MAD (ms)<th>Speedup<th>Efficiency<th>MPI comm. (ms)");
   foreach(var m in r.Runs){
    var comm=m.Mode=="MPI"?Measurement.Mid(m.Samples.Select(t=>t.Scatter+t.Reduce)).ToString("F6"):"—";
    h.Append(Invariant($"<tr><td>{m.Label}<td>{m.Median:F6}<i style='width:{100*m.Median/Math.Max(1e-12,r.Runs.Max(x=>x.Median)):F2}%'></i><td>{m.Mad:F6}<td>{r.Speed(m):F3}×<td>{100*r.Speed(m)/m.Workers:F2}%<td>{comm}"));
   }
   h.Append($"</table><p><b>Lowest observed median: {r.Best.Label}</b> · {r.Best.Batch} operations per batch. Check dispersion before interpreting small differences.</p></section>");
  }
  h.Append("<small>Single host. Speedup = sequential median / mode median. Efficiency = speedup / workers × 100. MAD is the median absolute deviation. MPI communication includes rank-zero scatter and reduction time, including waiting. Three warm-up batches excluded. CSV loading, generation, process startup, diagnostic trace and rendering excluded. Sales.csv contains all product and city totals.</small>");
  return h.ToString();
 }
}
