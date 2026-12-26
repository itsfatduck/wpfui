# Contributing to the fork

Target the `optimizerduck` branch for changes used by [optimizerDuck](https://github.com/itsfatduck/optimizerDuck). Include steps to reproduce a bug and a regression test when possible. For a visual change, show the same state before and after in light and dark themes.

Build from a recursive checkout of optimizerDuck with the Windows .NET 10 SDK. See the [integration guide](https://github.com/itsfatduck/optimizerDuck/blob/master/upstream/README.md) for the checkout layout and how to test a particular revision. Changes to the submodule need a separate app commit to advance the pin.

Keep library changes under MIT. Preserve original copyright and license notices, and record the origin of any additional code, design resources or assets. Keep optimizerDuck application code in its own repository.

For a fix that also applies to [WPF UI](https://github.com/lepoco/wpfui), use a separate branch based on the upstream target. Follow its [contribution guidelines](https://github.com/lepoco/wpfui/blob/main/CONTRIBUTING.md).
