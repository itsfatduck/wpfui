// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace Wpf.Ui.UnitTests.Controls;

public class ThemesDictionaryTests
{
    [Fact]
    public Task SettingTheSameTheme_PreservesLocalResourcesUntilTheThemeChanges() =>
        ControlTestWindow.RunAsync(_ =>
        {
            var key = new object();
            var dictionary = new ThemesDictionary { [key] = key, Theme = ApplicationTheme.Light };
            Assert.Same(key, dictionary[key]);
            dictionary.Theme = ApplicationTheme.Dark;
            Assert.False(dictionary.Contains(key));
            return Task.CompletedTask;
        });
}
