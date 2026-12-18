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
        $helper = 'CiplNew.BugTracking.AspNetCore.dll'
        $required = @(
            "lib/net45/$library",
            "lib/netstandard2.0/$library",
            'build/CiplNew.BugTracking.targets',
            'buildTransitive/CiplNew.BugTracking.targets',
            'build/CiplNew.BugTracking.lib.module.js',
            'build/BugTrackWasmInitializer.cs',
            "build/lib/netcoreapp2.1/$helper",
            "build/lib/netcoreapp3.1/$helper",
            "build/lib/net6.0/$helper"
        )
        foreach ($entry in $required) {
            if ($null -eq $archive.GetEntry($entry)) {
                throw "The package is missing $entry."
            }
        }

        $classic = $archive.GetEntry("lib/net45/$library")

        [IO.Compression.ZipFileExtensions]::ExtractToFile($classic, (Join-Path $bin.FullName $library), $true)
    }
    finally {
        $archive.Dispose()
    }

    & $compiler -v /BugTrackSample -p $site (Join-Path $work.FullName 'precompiled')
    if ($LASTEXITCODE -ne 0) {
        throw "The Web Site could not compile with the classic NuGet assembly (exit $LASTEXITCODE)."
    }
    Write-Output 'NuGet package contains net45, netstandard2.0, and the ASP.NET Core helper assemblies. The classic Web Site precompiled with the packaged DLL.'
}
finally {
    Remove-Item -LiteralPath $work.FullName -Recurse -Force
}
