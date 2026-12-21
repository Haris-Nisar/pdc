# DataFlow 2.1
A Windows sales analytics lab for comparing sequential C#, static and dynamic TPL, and Microsoft MPI on a single machine.

## Start on Windows x64
Install Git, the .NET 8 SDK (x64), Microsoft Edge WebView2 Runtime and Microsoft MPI Runtime. Clone the repo once, then open Run.cmd. Run.cmd uses only local restore sources on Windows x64. The three WebView2 SDK libraries from Microsoft.Web.WebView2 1.0.2903.40 are in vendor/WebView2 with the license and notices. The Edge WebView2 Runtime is still required for the dashboard. Later, close the app and open Update.cmd to fetch committed changes and rebuild. Local edits that conflict with upstream will stop the update. Keep Windows protection enabled and respect any device policy.

Check the 8-order sample (PKR 16,500 and 18 units). Select Include MPI and Dynamic TPL, then Run full lab. Look in Documents/DataFlow V2 for the timestamped reports. If the embedded dashboard fails to connect, use Basic mode. Startup diagnostics are in %LOCALAPPDATA%/DataFlowV2/startup.log.

See Method.md for the measurement protocol and limitations. Run local tests with dotnet run --project Tests -c Release. The Windows helper scripts and native WPF UI require Windows testing.
