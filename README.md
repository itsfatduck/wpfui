# optimizerDuck Controls

[optimizerDuck](https://github.com/itsfatduck/optimizerDuck) uses this independent fork of [WPF UI](https://github.com/lepoco/wpfui), originally created by Leszek Pomianowski and the WPF UI contributors. The fork starts at [WPF UI 4.3.0](https://github.com/lepoco/wpfui/commit/153baadeaf475875a81a4605881ca5c2dbe53972). The maintainer, itsfatduck, works on the `optimizerduck` branch.

The fork changes how controls handle keyboard focus, navigation, dialogs, scrolling and motion. The application pins a specific commit so a library update can be reviewed and tested alongside the app.

## Build and test

On Windows with the .NET 10 SDK, clone the app with its submodule. This builds the exact revision used by the app.

```powershell
git clone --recurse-submodules https://github.com/itsfatduck/optimizerDuck.git
cd optimizerDuck
dotnet build optimizerDuck.slnx -c Release
dotnet run --project upstream/wpfui/tests/Wpf.Ui.UnitTests/Wpf.Ui.UnitTests.csproj -c Release
```

If you cloned this fork on its own, run these commands from the fork root to build and test the .NET 10 targets. An unqualified build also selects the legacy .NET Framework targets, which currently fail to compile on this branch.

```powershell
dotnet build src/Wpf.Ui/Wpf.Ui.csproj -c Release -f net10.0-windows
dotnet build src/Wpf.Ui.DependencyInjection/Wpf.Ui.DependencyInjection.csproj -c Release -f net10.0
dotnet run --project tests/Wpf.Ui.UnitTests/Wpf.Ui.UnitTests.csproj -c Release
```

To try a different revision or contribute a fix, see the [integration guide](https://github.com/itsfatduck/optimizerDuck/blob/master/upstream/README.md) and [contributing notes](CONTRIBUTING.md).

## What ships

The application builds [Wpf.Ui](src/Wpf.Ui), [Wpf.Ui.Abstractions](src/Wpf.Ui.Abstractions) and [Wpf.Ui.DependencyInjection](src/Wpf.Ui.DependencyInjection) from source. Existing assembly names, XAML namespaces and resource keys keep their WPF UI identifiers. File properties identify the product as **optimizerDuck Controls**. Builds from Git include the fork commit in the product version.

This fork publishes no NuGet packages. The original gallery, project templates, website sources and extension remain here as upstream examples. For official packages and documentation, visit [WPF UI](https://github.com/lepoco/wpfui).

## License and credits

The library and its modifications use the [MIT license](LICENSE.md). The original copyright notice remains in that file. Modifications © 2026 itsfatduck and contributors.

See [library credits](ThirdPartyNotices.txt) and [source tree credits](SourceNotices.txt) for third-party code, design resources and assets. WPF UI and Microsoft are independent of this fork.
