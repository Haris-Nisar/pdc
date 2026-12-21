"""Independent checks on the raw CSVs from the latest full experiment."""
from pathlib import Path
from statistics import median
from math import isclose
import csv
base=sorted(Path("Build").glob("DataFlow_Lab_*"))[-1]
def read(name):
 with (base/name).open(encoding='utf-8-sig') as f:return list(csv.DictReader(f))
a=read('Measurements.csv')
s=read('Sales.csv')
assert len(a)==525
for n,sales,units in [(10000,47990000,30057),(100000,480282500,300122),(1000000,4801440000,2999446)]:
 rows=[r for r in a if int(r['Rows'])==n]
 groups={(r['Mode'],r['Workers']) for r in rows}
 assert len(groups)==7
 seq=median(float(r['Time_ms']) for r in rows if r['Mode']=='Sequential')
 for mode,w in groups:
  g=[r for r in rows if (r['Mode'],r['Workers'])==(mode,w)]
  assert len(g)==25
  values=[float(r['Time_ms']) for r in g]
  m=median(values)
  mad=median(abs(v-m) for v in values)
  for r in g:
   assert isclose(float(r['Median_ms']),m)
   assert isclose(float(r['MAD_ms']),mad)
   assert isclose(float(r['Speedup']),seq/m)
   assert isclose(float(r['Efficiency_pct']),100*seq/m/int(w))
   assert int(r['Units'])==units and float(r['Total_PKR'])==sales
   if mode=='MPI':
    assert isclose(float(r['MPI_Communication_ms'])+float(r['MPI_Map_ms']),float(r['Time_ms']))
 for label,target in [('PKR',sales),('Units',units)]:
  assert sum(float(r['Value']) for r in s if r['Metric']==label and int(r['Rows'])==n)==target
 print('PASS independently verified raw samples, totals, median, MAD, speedup, efficiency and MPI breakdown for',n)
