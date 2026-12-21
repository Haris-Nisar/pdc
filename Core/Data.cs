using Microsoft.VisualBasic.FileIO;
using System.Globalization;
using System.Text;
public record Orders(string Name,string[] Cities,string[] Products,long[] Rows){
 public int Count=>Rows.Length/4;
 public int Keys=>Cities.Length+Products.Length;
 public static Orders Generate(int n){
  if(n==8)return new("Sample",["Multan","Lahore","Karachi"],["Mouse","Keyboard","USB"],
   [0,0,2,50000,1,1,1,200000,0,0,3,50000,2,2,2,100000,1,1,2,200000,0,2,1,100000,2,0,4,50000,1,2,3,100000]);
  if(n<1||n>1000000)throw new ArgumentOutOfRangeException(nameof(n));
  uint seed=233689;
  int Next(int k){seed=unchecked(seed*1664525+1013904223);return (int)(seed/4294967296.0*k);}
  long[] a=new long[n*4];int[] prices=[500,2000,1000,3000,1500];
  for(int i=0;i<a.Length;i+=4){
   int c=(int)Math.Sqrt(Next(15));if(c==3&&Next(2)==1)c=4;
   a[i]=c;int p=Next(5);a[i+1]=p;a[i+2]=Next(5)+1;a[i+3]=prices[p]*100;
  }
  return new("Generated",["Multan","Lahore","Karachi","Islamabad","Peshawar"],["Mouse","Keyboard","USB","Headphones","Charger"],a);
 }
 public static Orders Load(string path){
  using var f=new TextFieldParser(path,new UTF8Encoding(false,true),true);
  f.SetDelimiters(",");f.HasFieldsEnclosedInQuotes=true;
  string Normal(string s)=>s.ToLowerInvariant().Replace(" ","").Replace("_","");
  var h=f.ReadFields()?.Select(Normal).ToArray()??throw new FormatException("CSV is empty.");
  int Col(params string[] choices){
   var matches=Enumerable.Range(0,h.Length).Where(i=>choices.Contains(h[i])).ToArray();
   if(matches.Length!=1)throw new FormatException("Expected one column for "+choices[0]);
   return matches[0];
  }
  int id=Col("orderid"),p=Col("product","productname"),c=Col("city"),q=Col("quantity","qty"),u=Col("unitprice","price");
  var cities=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  var products=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  int Key(Dictionary<string,int> index,string name){
   if(index.TryGetValue(name,out int k))return k;
   if(index.Count>=10000)throw new FormatException("Maximum 10,000 distinct names per column.");
   return index[name]=index.Count;
  }
  var rows=new List<long>();long total=0;
  while(!f.EndOfData){
   long line=f.LineNumber;var a=f.ReadFields();
   if(a==null)break;
   if(rows.Count>=4000000)throw new FormatException("Limit is 1,000,000 order lines.");
   if(a.Length!=h.Length||new[]{id,p,c}.Any(i=>string.IsNullOrWhiteSpace(a[i])||a[i].Length>150||a[i].Any(char.IsControl))
     ||!int.TryParse(a[q],NumberStyles.None,CultureInfo.InvariantCulture,out int qty)||qty<=0
     ||!decimal.TryParse(a[u],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)||price<0||decimal.Round(price,2)!=price)
    throw new FormatException($"Invalid CSV line {line}. Check names, quantity and price.");
   long paisa=checked((long)(price*100));total=checked(total+qty*paisa);
   rows.Add(Key(cities,a[c]));rows.Add(Key(products,a[p]));rows.Add(qty);rows.Add(paisa);
  }
  if(rows.Count==0)throw new FormatException("No orders found.");
  return new(Path.GetFileName(path),cities.Keys.ToArray(),products.Keys.ToArray(),rows.ToArray());
 }
}
