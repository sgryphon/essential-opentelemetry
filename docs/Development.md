# Development notes

## Getting the code

This repository uses a git submodule for OpenTelemetry proto files. After cloning the repository, initialize the submodule:

```powershell
git submodule update --init --recursive
```

## Dev Container

A VS Code Dev Container configuration is provided in `.devcontainer/devcontainer.json`. Open the repository in VS Code and run **Dev Containers: Reopen in Container** (requires the Dev Containers extension and Podman or Docker).

The container includes:

- .NET 10 SDK plus .NET 8, 9, and 6.0.36 runtimes (for multi-target tests and `Net60Console`)
- PowerShell (`pwsh`) as the default shell, Node/Prettier, and GitHub CLI (`gh`)
- VS Code extensions for C#, CSharpier, EditorConfig, Prettier, and PowerShell
- Automatic `dotnet tool restore` and solution restore on creation

Notes:

- `runArgs` includes `--userns=keep-id:uid=1000,gid=1000` for rootless Podman on Linux; Docker users may need to remove that flag.
- `.devcontainer/local/` is gitignored if you want a local variant (e.g. with extra bind mounts) alongside the shared config.

## Development tools

Several .NET tools are used; restore them for use during development.

```powershell
dotnet tool restore
```

## Tests

To run tests for the latest framework, use (omit `--framework` to run for all):

```powershell
dotnet test ./test/Essential.OpenTelemetry.Exporter.ColoredConsole.Tests --framework net10.0
```

A simple example application is also available:

```powershell
dotnet run --project examples/SimpleConsole/ --framework net10.0
```

## Code Coverage

To generate a code coverage report locally:

```powershell
# Run tests with coverage collection
dotnet test Essential.OpenTelemetry.slnx --configuration Release --framework net10.0 --collect:"XPlat Code Coverage" --results-directory ./coverage

# Generate an HTML report (requires dotnet tool restore)
dotnet reportgenerator -reports:"./coverage/**/coverage.cobertura.xml" -targetdir:"./coverage-report" -reporttypes:"Html;MarkdownSummary"
```

Then open `./coverage-report/index.html` in a browser to view the results.

## Public API Validation

`Essential.OpenTelemetry.Exporter.OtlpFile` uses [Microsoft.CodeAnalysis.PublicApiAnalyzers](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/PublicApiAnalyzers/PublicApiAnalyzers.Help.md) to track its public API in `.publicApi/PublicAPI.Shipped.txt` and `.publicApi/PublicAPI.Unshipped.txt`. Mismatches (`RS0016`/`RS0017`) warn in `Debug` and fail the build in `Release` and CI (`CI=true`).

To validate locally:

```powershell
dotnet build src/Essential.OpenTelemetry.Exporter.OtlpFile --configuration Release
```

Update `.publicApi/PublicAPI.Unshipped.txt` when changing public APIs, and merge it into `PublicAPI.Shipped.txt` for stable releases.

## Design Notes

### File System Abstraction (`OtlpFile`)

`Essential.OpenTelemetry.Exporter.OtlpFile` uses [TestableIO.System.IO.Abstractions](https://github.com/TestableIO/System.IO.Abstractions) (`IFileSystem` / `FileSystem`) for file output testability instead of maintaining a custom `IFileSystem` wrapper.

Usage is intentionally kept minimal and isolated to the internal file writer (`IFileSystem.Path`, `IFileSystem.Directory.CreateDirectory`, and `IFileSystem.FileStream.New`) so the dependency can be swapped out easily if we ever decide to remove the third-party package.

## Versioning

This project uses [GitVersion](https://gitversion.net/) with **Mainline** mode for semantic versioning automatically calculated from Git history.

### Creating Version Tags

To bump versions, create Git tags on the main branch:

```powershell
# Minor version (1.0.0 → 1.1.0)
git tag v1.1.0

# Push tags
git push origin --tags
```

In mainline mode patch versions are automatically generated.

For more details see:

- [GitVersion Documentation](https://gitversion.net/docs/)
- [Semantic Versioning (SemVer)](https://semver.org/)

## Packaging

Use the `Build-Nuget.ps1` script to create NuGet packages locally:

```powershell
# Build and test all projects (default Release configuration)
.\Build-Nuget.ps1

# Build only the ColoredConsole exporter, with the default GitVersion
.\Build-Nuget.ps1 -Project ColoredConsole

# Build only the OtlpFile exporter
.\Build-Nuget.ps1 -Project OtlpFile

# Build OtlpFile with a specific version override (e.g. alpha release)
.\Build-Nuget.ps1 -Project OtlpFile -PackageVersion 0.1.2
# Build without tests
.\Build-Nuget.ps1 -SkipTests

# Build Debug configuration
.\Build-Nuget.ps1 -Configuration Debug
```

### Publishing to NuGet.org

After building the package locally, publish it to NuGet.org:

```powershell
$nugetKey = "YOUR_API_KEY"
dotnet nuget push pack/Essential.OpenTelemetry.Exporter.ColoredConsole.1.0.0.nupkg --api-key $nugetKey --source https://api.nuget.org/v3/index.json
dotnet nuget push pack/Essential.OpenTelemetry.Exporter.OtlpFile.0.1.2-alpha.1.nupkg --api-key $nugetKey --source https://api.nuget.org/v3/index.json
```

For more details see:

- [NuGet Documentation](https://learn.microsoft.com/en-us/nuget/)
