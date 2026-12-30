// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Windows.Media;
using Wpf.Ui.Extensions;

namespace Wpf.Ui.UnitTests.Extensions;

public class ColorExtensionsTests
{
    [Theory]
    [InlineData(255, 0, 0, 0)]
    [InlineData(0, 255, 0, 120)]
    [InlineData(0, 0, 255, 240)]
    [InlineData(255, 0, 255, 300)]
    [InlineData(129, 127, 128, 330)]
    [InlineData(255, 128, 128, 0)]
    public void HslAndHsv_RoundTripTheSameHue(byte red, byte green, byte blue, float hue)
    {
        Color color = Color.FromArgb(77, red, green, blue);
        Assert.Equal(hue, color.ToHsl().Hue, 3);
        Assert.Equal(hue, color.ToHsv().Hue, 3);
        Assert.Equal(color, color.UpdateLuminance(0));
        Assert.Equal(color, color.UpdateSaturation(0));
        Assert.Equal(color, color.UpdateBrightness(0));
    }

    [Fact]
    public void PaleRed_UsesLightnessForHslSaturation()
    {
        Color color = Color.FromRgb(255, 128, 128);

        Assert.Equal(100f, color.ToHsl().Saturation);
        Assert.Equal(100f * 127 / 255, color.ToHsv().Saturation, 3);
        Assert.Equal(Color.FromRgb(192, 192, 192), color.UpdateSaturation(-100));
    }

    [Fact]
    public void Hsl_NormalizesGreyPercentagesAndWrapsHue()
    {
        Assert.Equal((128, 128, 128), ColorExtensions.FromHslToRgb(0, 0, 50));
        Assert.Equal((255, 0, 255), ColorExtensions.FromHslToRgb(-420, 100, 50));
        Assert.Equal((255, 0, 255), ColorExtensions.FromHslToRgb(1020, 100, 50));

        for (int level = 0; level <= byte.MaxValue; level++)
        {
            Color grey = Color.FromArgb(41, (byte)level, (byte)level, (byte)level);
            Assert.Equal(grey, grey.UpdateLuminance(0));
            Assert.Equal(grey, grey.UpdateSaturation(0));
        }
    }

    [Fact]
    public void Update_ProducesTheExpectedAccentShades()
    {
        Color accent = Color.FromRgb(0, 120, 215);

        Assert.Equal(Color.FromRgb(77, 176, 255), accent.Update(17, -30));
        Assert.Equal(Color.FromRgb(115, 193, 255), accent.Update(17, -45));
        Assert.Equal(Color.FromRgb(166, 216, 255), accent.Update(17, -65));
        Assert.Equal(Color.FromRgb(0, 106, 190), accent.Update(-10));
        Assert.Equal(Color.FromRgb(0, 84, 151), accent.Update(-25));
        Assert.Equal(Color.FromRgb(0, 63, 113), accent.Update(-40));

        Color red = Color.FromRgb(215, 0, 120);
        Assert.Equal(Color.FromRgb(255, 77, 176), red.Update(17, -30));
        Assert.Equal(Color.FromRgb(255, 115, 193), red.Update(17, -45));
        Assert.Equal(Color.FromRgb(255, 166, 216), red.Update(17, -65));
        Assert.Equal(Color.FromRgb(190, 0, 106), red.Update(-10));
        Assert.Equal(Color.FromRgb(151, 0, 84), red.Update(-25));
        Assert.Equal(Color.FromRgb(113, 0, 63), red.Update(-40));
    }
}
