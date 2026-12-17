# BugTrack .NET package

Reports ASP.NET exceptions to the AppRadar ingest API (`POST /api/v1/ingest`).

## Supported projects

- **Classic ASP.NET on .NET Framework 4.6.2 or newer** (`net462`): Web Site projects (no `.csproj`), Web Forms web applications, MVC 5, and Web API 2 hosted in `System.Web`.
- **ASP.NET Core on .NET 6 or newer** (`net6.0`): MVC, Razor Pages, Web API, Minimal APIs, and other apps using the ASP.NET Core middleware pipeline.

The SDK runs server-side. It does not target older .NET Framework or ASP.NET Core runtimes, or client-side Blazor WebAssembly. Both builds use the same AppRadar API and require a full Project API Key (`btk_<prefix>_<secret>`).

## Install

To build the package locally using the .NET 8 SDK or newer:

```bash
dotnet pack src/CiplNew.BugTracking/CiplNew.BugTracking.csproj -c Release -o ./nupkg
```

### ASP.NET Core

From your app folder, use the local source created above:

```bash
dotnet add package CiplNew.BugTracking --version 1.1.0 --source "C:\path\to\nupkg"
```

In `Program.cs` (or `Startup.ConfigureServices` for apps using `Startup`):

```csharp
using CiplNew.BugTracking;

builder.Services.AddBugTracking(builder.Configuration);
```

`AddBugTracking` inserts the middleware; calling `app.UseBugTracking()` as well is safe. Set the environment variables below, or the corresponding `BugTrack` values in `appsettings.json`. A nonempty configuration value wins over the matching environment variable.

```json
{
  "BugTrack": {
    "Enabled": true,
    "Url": "https://appradar.colanapps.in/api/v1/ingest",
    "Environment": "production"
  }
}
```

### Classic ASP.NET (including Web Site / WebSite2)

In Visual Studio, confirm the site targets .NET Framework 4.6.2 or newer. Select your site as the **Default project** in Package Manager Console:

```powershell
Install-Package CiplNew.BugTracking -Version 1.1.0 -Source "C:\path\to\nupkg"
```

Web Site projects have no `.csproj`, so `dotnet add package` does not apply. If the site is not supported by your NuGet tooling, open `CiplNew.BugTracking.1.1.0.nupkg` as a ZIP and copy `lib/net462/CiplNew.BugTracking.dll` into the site's `Bin` folder. This assembly has no third-party runtime dependencies. Replace any old 1.0.0 assembly.

Add these calls to the existing `Application_Start` and `Application_Error` handlers in `Global.asax` or `Global.asax.cs`. If there is no `Global.asax` yet, this is a complete example for a Web Site:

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

Call capture before any `Server.ClearError()`. If MVC filters or the Web API pipeline handle an exception without passing it to `Application_Error`, report it from that handler (for example, from a Web API 2 `ExceptionLogger`) with `BugTrack.Capture(exception)`.

Classic ASP.NET also supports these non-secret `Web.config` settings under `<configuration>`. Nonempty app settings win over environment variables. `BugTrack:Key` is supported, but keep the real key in the IIS worker process environment or in protected configuration.

```xml
<appSettings>
  <add key="BugTrack:Url" value="https://appradar.colanapps.in/api/v1/ingest" />
  <add key="BugTrack:Environment" value="production" />
</appSettings>
```

### Environment variables (both hosts)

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

A host without `/api/` gets `/api/v1/ingest` appended. An empty URL uses `https://appradar.colanapps.in/api/v1/ingest`.

## What is sent

JSON for the Go ingest contract:

- Header `X-BugTrack-Key` (and `Authorization: Bearer` for older clients)
- `exception.type` and `exception.message` (required)
- `platform` `csharp`, `framework` `aspnetcore` or `aspnet`
- `stacktrace` frames with `pre_context`, `context_line`, and `post_context` when the PDB can locate the file
- `request` method and URL without the query string
- `user` id and email when the request is authenticated
- `sdk.name` `bugtrack-dotnet`

The same exception instance is sent once. A failed POST does not change the original error.

These are not reported:

- Exceptions whose `StatusCode` or `Status` is an HTTP status below 500
- `OperationCanceledException` when the ASP.NET Core request was aborted
- Types listed in `BugTrack:Ignore` or `options.Ignore` (full name or short name). For classic ASP.NET, `BugTrack:Ignore` or `BUGTRACK_IGNORE` takes comma-separated type names.

Caught exceptions can be sent manually:

```csharp
BugTrack.Capture(exception);
```

## Try the samples

From this folder, with the API already running:

```powershell
$env:BUGTRACK_KEY="btk_<prefix>_<secret>"
$env:BUGTRACK_URL="https://appradar.colanapps.in/api/v1/ingest"
dotnet run --project samples/SampleWeb
```

Open `http://localhost:5099/boom`. The thrown `InvalidOperationException` is posted to ingest.

For classic ASP.NET, open `samples/SampleClassicWebSite` using Visual Studio's **Open Web Site**, install the package or copy its `net462` DLL into `Bin`, and run `Boom.aspx`. Set `BUGTRACK_KEY` for the process hosting the sample.

Run both test projects on Windows with `dotnet test`. On other platforms, run the ASP.NET Core test project by itself.
After packing, run `.\tests\Test-NuGetPackage.ps1 -Package .\nupkg\CiplNew.BugTracking.1.1.0.nupkg` from Windows PowerShell to verify the two NuGet targets and precompile the classic Web Site using the packaged DLL.
