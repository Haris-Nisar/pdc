using System.Text.Json;
var builder=WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=16*1024*1024);
var app=builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
// Avoid overlapping benchmark jobs on the same machine.
var gate=new SemaphoreSlim(1);
app.MapPost("/benchmark/{n:int}", async Task<IResult> (int n,HttpContext ctx, CancellationToken ct)=>{
    if(n is not (0 or 8 or 10000 or 100000 or 1000000) || ctx.Request.Headers["X-DataFlow"]!="1")
        return Results.BadRequest("Invalid request.");
    if(!gate.Wait(0))return Results.Text("Another benchmark is running. Try again shortly.",statusCode:429);
    string path=null;
    try{
        Orders input=null;
        if(n==0){
            path=Path.GetTempFileName();
            await using(var f=File.Create(path))await ctx.Request.Body.CopyToAsync(f,ct);
            input=Orders.Load(path);
        }
        var session=await Task.Run(()=>Bench.Run(new(n,0,true,true,25,false),input,_=>{},ct),ct);
        return Results.Text(JsonSerializer.Serialize(session),"application/json");
    }catch(Exception e) when(e is FormatException or OverflowException or BadHttpRequestException){
        return Results.Text("Check CSV columns, quantities and prices. Limit 16 MiB.",statusCode:400);
    }catch(OperationCanceledException){return Results.StatusCode(499);}
    catch(Exception e){
        app.Logger.LogError(e,"Benchmark failed");
        return Results.Text("Run failed. Check the MPI installation and server log.",statusCode:500);
    }finally{
        gate.Release();
        if(path!=null)File.Delete(path);
    }
});
app.Run();
