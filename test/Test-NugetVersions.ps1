# Non-publishing smoke test for both version paths in Build-Nuget.ps1.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$packFolder = 'obj/nuget-version-smoke'
$gitVersion = dotnet tool run dotnet-gitversion /output json | ConvertFrom-Json
if ($LASTEXITCODE) { throw 'GitVersion failed' }

function Test-PackageVersions($project, $packageVersion, $assemblyVersion, $fileVersion, $infoVersion) {
    $id = "Essential.OpenTelemetry.Exporter.$project"
    $package = Join-Path $root "$packFolder/$id.$packageVersion.nupkg"
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    $dll = New-TemporaryFile
    try {
        $reader = [IO.StreamReader]::new($archive.GetEntry("$id.nuspec").Open())
        try { $nuspec = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
        if ($nuspec.package.metadata.version -cne $packageVersion) {
            throw "Unexpected nuspec version in $package"
        }

        foreach ($tfm in 'net8.0', 'net9.0', 'net10.0', 'netstandard2.0', 'netstandard2.1') {
            $entry = $archive.GetEntry("lib/$tfm/$id.dll")
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dll.FullName, $true)
            $assembly = [Reflection.AssemblyName]::GetAssemblyName($dll.FullName)
            $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($dll.FullName)
            if ($assembly.Version.ToString() -ne $assemblyVersion -or
                $info.FileVersion -ne $fileVersion -or $info.ProductVersion -cne $infoVersion) {
                throw "Unexpected versions in $($entry.FullName): $($assembly.Version), $($info.FileVersion), $($info.ProductVersion)"
            }
        }
    } finally {
        $archive.Dispose()
        Remove-Item -LiteralPath $dll.FullName
    }
}

& "$root/Build-Nuget.ps1" -SkipTests -PackFolder $packFolder
foreach ($project in 'ColoredConsole', 'OtlpFile') {
    Test-PackageVersions $project $gitVersion.SemVer $gitVersion.AssemblySemVer $gitVersion.AssemblySemFileVer $gitVersion.InformationalVersion
}

$override = '0.2.3-beta.1'
& "$root/Build-Nuget.ps1" -SkipTests -PackFolder $packFolder -PackageVersion $override
foreach ($project in 'ColoredConsole', 'OtlpFile') {
    Test-PackageVersions $project $override '0.2.0.0' '0.2.3.0' "$override+$($gitVersion.ShortSha)"
}
