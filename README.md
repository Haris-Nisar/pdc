# DataFlow | E-commerce Sales Benchmark Lab

DataFlow compares how quickly a single computer can analyse the same sales orders using sequential C#, parallel tasks (TPL) and separate MPI processes. It calculates sales by city and units sold per product. Each method must match an independent reference result before the lab reports its performance.

**Parallel and Distributed Computing · Semester Project**  
Muhammad Haris Nisar · 233689 · Individual  
[Source code](https://github.com/Haris-Nisar/pdc) · [Measurement method](Method.md) · [Sample orders](Samples/orders.csv)

## What to look for

- **Data decomposition** — Static TPL divides rows into fixed ranges. Dynamic TPL lets workers claim smaller chunks.
- **Synchronization and aggregation** — Workers keep separate totals. The program waits for them to finish before combining their results.
- **Communication** — MPI uses Scatter to distribute blocks and Reduce to sum the results across processes on one machine.
- **Scalability** — Compare 2 and 4 workers on 10,000, 100,000 and 1,000,000 rows. Speedup is sequential time divided by parallel time. Efficiency is speedup divided by worker count, expressed as a percentage.

## Quick demo

Start with 8 sample orders. Check for PKR 16,500, 18 units and 3 products. Then compare larger datasets. A speedup below 1 means that configuration was slower than the sequential baseline.

## Browser demo

With the same Windows prerequisites as the desktop app, launch **RunWeb.cmd** and open http://localhost:7860 on that computer. Keep the terminal open. The server runs all seven configurations with 25 samples each. Download Session.json and open it in the desktop app for further analysis. The browser supports generated data or a UTF-8 CSV up to 16 MiB. Use synthetic data only. Uploaded data is processed on the server.

For a Linux Docker host, build from the project root with `docker build -t dataflow .` and run `docker run --rm -p 127.0.0.1:7860:7860 dataflow`. The container uses Open MPI. Use an authenticated host with resource limits for online demonstrations. Benchmark times depend on the server CPU and load.

## Code guide

| Folder | Purpose |
| --- | --- |
| Core | CSV import, benchmark algorithms, validation and exports |
| Worker | MPI process logic |
| Desktop | Windows dashboard and saved history |
| Web | ASP.NET Core API and browser interface |
| Tests | Correctness checks and measurement verification |

## Start on Windows x64
Install Git, the .NET 8 SDK (x64) and Microsoft MPI Runtime. Clone the repo once, then open Run.cmd. Run.cmd uses only local restore sources on Windows x64. The three WebView2 SDK libraries from Microsoft.Web.WebView2 1.0.2903.40 are in vendor/WebView2 with the license and notices. These support the legacy view. The new dashboard opens directly in WPF without waiting for WebView2. For Git clones only, close the app and open Update.cmd to fetch committed changes and rebuild. Local edits that conflict with upstream will stop the update. Keep Windows protection enabled and respect any device policy.

Check the 8-order sample (PKR 16,500 and 18 units). Select Include MPI and Dynamic TPL, then Run full lab. Look in Documents/DataFlow V2 for the timestamped reports.

On startup the dashboard tries to open the latest saved session. Use Open Session.json to reopen an older V2 report. Select a row count beside Export to change the displayed results. New run controls configure a fresh comparison. Run full lab always measures 10K, 100K and 1M rows using both 2 and 4 workers.

See Method.md for measurement details. Run local tests with dotnet run --project Tests -c Release.
