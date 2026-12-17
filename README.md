# BugTrack .NET package

Reports ASP.NET Core exceptions to the AppRadar ingest API (`POST /api/v1/ingest`).

This folder is its own project. It is not part of the frontend or the Go API repo, so it can be pushed to GitHub on its own.

## Requirements

- .NET 8 SDK
- An ASP.NET Core app on .NET 8
- A running AppRadar / BugTrack API (default `https://appradar.colanapps.in`)
- A project API key from the dashboard (the full `btk_<prefix>_<secret>` value)

## Install

NuGet does not have a release yet. Pack this repo and add that folder as a source:

```bash
dotnet pack src/CiplNew.BugTracking/CiplNew.BugTracking.csproj -c Release -o ./nupkg
dotnet add package CiplNew.BugTracking --source ./nupkg
```

Or reference the project while you are developing the package:

```xml
<ProjectReference Include="path/to/bugtrack-dotnet/src/CiplNew.BugTracking/CiplNew.BugTracking.csproj" />
```

## Configure

In `Program.cs`:

```csharp
builder.Services.AddBugTracking(builder.Configuration);
app.UseBugTracking();
```

`AddBugTracking` also inserts the middleware, so an explicit `UseBugTracking()` is optional. Calling both is safe.

Set the ingest URL and the full project API key. A `BugTrack` configuration value wins over the matching environment variable.

```env
BUGTRACK_ENABLED=true
BUGTRACK_URL=https://appradar.colanapps.in/api/v1/ingest
BUGTRACK_KEY=btk_<prefix>_<secret>
BUGTRACK_ENVIRONMENT=production
```

Or in `appsettings.json`:

```json
{
  "BugTrack": {
    "Enabled": true,
    "Url": "https://appradar.colanapps.in/api/v1/ingest",
    "Key": "btk_<prefix>_<secret>",
    "Environment": "production"
  }
}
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
- `platform` `csharp`, `framework` `aspnetcore`
- `stacktrace` frames with `pre_context`, `context_line`, and `post_context` when the PDB can locate the file
- `request` method and URL without the query string
- `user` id and email when the request is authenticated
- `sdk.name` `bugtrack-dotnet`

The same exception instance is sent once. A failed POST does not change the original error.

These are not reported:

- Exceptions whose `StatusCode` or `Status` is an HTTP status below 500
- `OperationCanceledException` when the HTTP request was aborted
- Types listed in `BugTrack:Ignore` or `options.Ignore` (full name or short name)

Caught exceptions can be sent manually:

```csharp
BugTrack.Capture(exception);
```

## Try the sample

From this folder, with the API already running:

```bash
$env:BUGTRACK_KEY="btk_<prefix>_<secret>"
$env:BUGTRACK_URL="https://appradar.colanapps.in/api/v1/ingest"
dotnet run --project samples/SampleWeb
```

Open `http://localhost:5099/boom`. The thrown `InvalidOperationException` is posted to ingest.

## Push this folder

```bash
cd bugtrack-dotnet
git init
git add .
git commit -m "Add the ASP.NET Core AppRadar client package"
git remote add origin https://github.com/cipl-sheik/bugtrack-dotnet.git
git push -u origin main
```

Create the empty GitHub repo first. Until a version is published to NuGet, consumers pack from that repo or add a project reference.
