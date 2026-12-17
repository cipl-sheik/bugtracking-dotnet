param(
    [Parameter(Mandatory = $true)]
    [string] $Package
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$compiler = Join-Path ([System.Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'aspnet_compiler.exe'
if (-not (Test-Path $compiler)) {
    throw 'Run this test in Windows PowerShell with the .NET Framework ASP.NET compiler installed.'
}

$work = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid()))
try {
    $site = Join-Path $work.FullName 'site'
    Copy-Item (Join-Path $PSScriptRoot '..\samples\SampleClassicWebSite') $site -Recurse
    $bin = New-Item -ItemType Directory -Path (Join-Path $site 'Bin') -Force

    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $Package).Path)
    try {
        $library = 'CiplNew.BugTracking.dll'
        $classic = $archive.GetEntry("lib/net462/$library")
        $core = $archive.GetEntry("lib/net6.0/$library")
        if ($null -eq $classic -or $null -eq $core) {
            throw 'The package must contain both net462 and net6.0 libraries.'
        }

        [IO.Compression.ZipFileExtensions]::ExtractToFile($classic, (Join-Path $bin.FullName $library), $true)
    }
    finally {
        $archive.Dispose()
    }

    & $compiler -v /BugTrackSample -p $site (Join-Path $work.FullName 'precompiled')
    if ($LASTEXITCODE -ne 0) {
        throw "The Web Site could not compile with the classic NuGet assembly (exit $LASTEXITCODE)."
    }
    Write-Output 'Both NuGet targets are present, and the classic Web Site precompiled with the packaged DLL.'
}
finally {
    Remove-Item -LiteralPath $work.FullName -Recurse -Force
}
