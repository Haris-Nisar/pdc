# DataFlow 2.2
A Windows sales analytics lab for comparing sequential C#, static and dynamic TPL, and Microsoft MPI on a single machine.

## Start on Windows x64
Install Git, the .NET 8 SDK (x64) and Microsoft MPI Runtime. Clone the repo once, then open Run.cmd. Run.cmd uses only local restore sources on Windows x64. The three WebView2 SDK libraries from Microsoft.Web.WebView2 1.0.2903.40 are in vendor/WebView2 with the license and notices. These support the legacy view. The new dashboard opens directly in WPF without waiting for WebView2. Later, close the app and open Update.cmd to fetch committed changes and rebuild. Local edits that conflict with upstream will stop the update. Keep Windows protection enabled and respect any device policy.

Check the 8-order sample (PKR 16,500 and 18 units). Select Include MPI and Dynamic TPL, then Run full lab. Look in Documents/DataFlow V2 for the timestamped reports.

On startup the dashboard tries to open the latest saved session. Use Open Session.json to reopen an older V2 report. Select a row count beside Export to change the displayed results. New run controls configure a fresh comparison. Run full lab always measures 10K, 100K and 1M rows using both 2 and 4 workers.

See Method.md for measurement details. Run local tests with dotnet run --project Tests -c Release.
