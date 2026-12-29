# BugTrack .NET package

Reports exceptions, messages, breadcrumbs, and request traces to the AppRadar ingest API.

## Supported projects

Install version **1.5.0** or newer. Versions 1.0.0 and 1.1.0 do not contain these builds. A .NET Core 3.1 app that restored 1.1.0 received the classic assembly, which has no ASP.NET Core middleware.

| Project | What you add | Starts reporting |
| --- | --- | --- |
| ASP.NET Core 3.1, .NET 5, and .NET 6 or newer | Package reference | On its own. Set `BUGTRACK_KEY`. `AddBugTracking` is optional and replaces the automatic registration. |
| ASP.NET Core 2.1 and 2.2 | Package reference | On its own. The package starts before the app entry point and registers reporting. |
| Classic ASP.NET on .NET Framework 4.5 or newer | `lib/net45/CiplNew.BugTracking.dll` in `Bin` | On its own, through an HTTP module. `Global.asax` calls are optional. |
| Console, worker, or class library on .NET Core 3 or newer | Package reference on the app, or on a library the app references | On its own. Unhandled exceptions are reported. No `Capture` call. |
| Blazor WebAssembly | Package reference | On its own, including component errors Blazor writes to the browser console. |
| Console or class library on .NET Framework | Package reference on the executable, or on a library the executable references | On its own for an SDK-style executable. The package runs before `Main`. |

Every build uses the same AppRadar API and a full Project API Key (`btk_<prefix>_<secret>`).

## Install

To build the package locally using the .NET 8 SDK or newer:

```bash
dotnet pack src/CiplNew.BugTracking/CiplNew.BugTracking.csproj -c Release -o ./nupkg
```

If `dotnet` reports that no SDK was found, run that command with the SDK you installed for your user:

```bat
"%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" pack src\CiplNew.BugTracking\CiplNew.BugTracking.csproj -c Release -o .\nupkg
```

### ASP.NET Core 3.1 or newer

```bash
dotnet add package CiplNew.BugTracking --version 1.5.0 --source "C:\path\to\nupkg"
```

Set the environment variables below. The package loads before `Main` and registers the middleware. You do not have to edit `Program.cs` or `Startup.cs`.

Calling the methods yourself still works, and that registration replaces the automatic one:

```csharp
using CiplNew.BugTracking;

builder.Services.AddBugTracking(builder.Configuration);
app.UseBugTracking();
```

`AddBugTracking` also inserts the middleware, so `UseBugTracking()` is optional on the generic host. Calling both is safe. A nonempty `BugTrack` configuration value wins over the matching environment variable.

```json
{
  "BugTrack": {
    "Enabled": true,
    "Url": "https://appradar.colanapps.in/api/v1/ingest",
    "Environment": "production",
    "TracesSampleRate": 1.0
  }
}
```

`TracesSampleRate` is `0` by default. Set it above `0` to post request duration and child HTTP spans to `/api/v1/performance/transactions`.

### ASP.NET Core 2.1 and 2.2

Install the same package and set `BUGTRACK_KEY`. The package runs before the app entry point and registers reporting. No `Startup.cs` edit is required.

### Console, worker, and class library (.NET Core 3 or newer)

Install the package into the executable project, or into a class library that the executable references. Set `BUGTRACK_KEY`. An unhandled exception, including one from a worker or from a library, is posted without calling `BugTrack.Capture`.

Caught exceptions can still be sent with `BugTrack.Capture(exception)`. Messages, breadcrumbs, tags, and users can be recorded with `CaptureMessage`, `AddBreadcrumb`, `SetTag`, and `SetUser`.

### Blazor WebAssembly

Install the package in the client project. Unhandled .NET exceptions are reported without a `Capture` call. The packaged script also reports `window` `error` and `unhandledrejection` events, and component errors Blazor writes with `console.error`.

### Classic ASP.NET (.NET Framework 4.5 or newer)

In Visual Studio, select the site as the **Default project** in Package Manager Console:

```powershell
Install-Package CiplNew.BugTracking -Version 1.5.0 -Source "C:\path\to\nupkg"
```

Web Site projects have no `.csproj`, so `dotnet add package` does not apply. If NuGet cannot install into the site, open `CiplNew.BugTracking.1.5.0.nupkg` as a ZIP and copy `lib/net45/CiplNew.BugTracking.dll` into the site's `Bin` folder. Replace any older assembly. ASP.NET loads that DLL and registers the reporting module. `Global.asax` is optional. This still works if you already report from `Application_Error`:

```aspx
<%@ Application Language="C#" %>
<%@ Import Namespace="CiplNew.BugTracking" %>
<script runat="server">
    void Application_Start()
    {
        BugTrack.Initialize();
    }

    void Application_Error()
    {
        BugTrack.Capture(Server.GetLastError());
    }
</script>
```

Call capture before any `Server.ClearError()`. The same exception is sent once.

Classic ASP.NET also supports these non-secret `Web.config` settings. Nonempty app settings win over environment variables. Keep the real key in the IIS worker process environment or in protected configuration.

```xml
<appSettings>
  <add key="BugTrack:Url" value="https://appradar.colanapps.in/api/v1/ingest" />
  <add key="BugTrack:Environment" value="production" />
</appSettings>
```

### .NET Framework console and class library

Install the package into the executable, or into a library the executable references. An SDK-style executable runs the package before `Main` and reports unhandled exceptions with no `Initialize` call. Set `BUGTRACK_KEY`.

### Environment variables

```env
BUGTRACK_ENABLED=true
BUGTRACK_URL=https://appradar.colanapps.in/api/v1/ingest
BUGTRACK_KEY=btk_<prefix>_<secret>
BUGTRACK_ENVIRONMENT=production
```

A DSN also works. The userinfo is the API key:

```text
BUGTRACK_DSN=http://btk_<prefix>_<secret>@127.0.0.1:8080/1
```

Do not commit the API key. The key prefix alone is not a credential.

ASP.NET Core can turn an exception into an error page before it reaches an outer `catch`. The package also listens for `Microsoft.AspNetCore.Diagnostics.HandledException`, `Microsoft.AspNetCore.Diagnostics.UnhandledException`, and `Microsoft.AspNetCore.Hosting.UnhandledException`. The same exception is sent once.

To see whether startup registered and whether ingest accepted the event, set `BUGTRACK_DIAGNOSTICS=true` and restart. The process writes `bugtrack:` lines to standard error: `startup hook loaded`, `capture registered`, `exception observed`, and `ingest response` with the HTTP status. The API key is never written.

A host without `/api/` gets `/api/v1/ingest` appended. An empty URL uses `https://appradar.colanapps.in/api/v1/ingest`.

## What is sent

JSON for the Go ingest contract:

- Header `X-BugTrack-Key` (and `Authorization: Bearer` for older clients)
- `exception.type` and `exception.message` (required)
- `platform` `csharp`, `framework` `aspnetcore`, `aspnet`, or `dotnet`
- `stacktrace` frames with `pre_context`, `context_line`, and `post_context` when the PDB can locate the file
- `request` method and URL without the query string
- `user` id and email when the request is authenticated
- `breadcrumbs`, `tags`, `trace_id`, query values with secrets redacted, and inner exceptions
- `sdk.name` `bugtrack-dotnet`

Scheduled jobs can call `BugTrackCron.Run(token, job)` to check in at `/api/v1/cron/{token}`.

The same exception instance is sent once. A failed POST does not change the original error.

These are not reported:

- Exceptions whose `StatusCode` or `Status` is an HTTP status below 500
- `OperationCanceledException` when the ASP.NET Core request was aborted
- Types listed in `BugTrack:Ignore` or `options.Ignore` (full name or short name). For classic ASP.NET, `BugTrack:Ignore` or `BUGTRACK_IGNORE` takes comma-separated type names.

## Try the samples

From this folder, with the API already running:

```powershell
$env:BUGTRACK_KEY="btk_<prefix>_<secret>"
$env:BUGTRACK_URL="https://appradar.colanapps.in/api/v1/ingest"
dotnet run --project samples/SampleWeb
```

Open `http://localhost:5099/boom`. The thrown `InvalidOperationException` is posted to ingest.

For classic ASP.NET, open `samples/SampleClassicWebSite` using Visual Studio's **Open Web Site**, install the package or copy its `net45` DLL into `Bin`, and run `Boom.aspx`. Set `BUGTRACK_KEY` for the process hosting the sample.

Run both test projects on Windows with `dotnet test`. On other platforms, run the ASP.NET Core test project by itself.
After packing, run `.\tests\Test-NuGetPackage.ps1 -Package .\nupkg\CiplNew.BugTracking.1.5.0.nupkg` from Windows PowerShell to verify the package layout and precompile the classic Web Site using the packaged DLL.
