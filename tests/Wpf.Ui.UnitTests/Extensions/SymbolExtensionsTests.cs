// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using Wpf.Ui.Controls;
using Wpf.Ui.Extensions;

namespace Wpf.Ui.UnitTests.Extensions;

public class SymbolExtensionsTests
{
    [Fact]
    public void GivenAllRegularSymbols_Swap_ReturnsValidFilledSymbol()
    {
        foreach (SymbolRegular regularSymbol in Enum.GetValues(typeof(SymbolRegular)))
        {
            _ = regularSymbol.Swap();
        }
    }

    [Fact]
    public void GivenAllFilledSymbols_Swap_ReturnsValidRegularSymbol()
    {
        foreach (SymbolFilled filledSymbol in Enum.GetValues(typeof(SymbolFilled)))
        {
            _ = filledSymbol.Swap();
        }
    }

    [Fact]
    public void GetString_EncodesEachSymbolAsOneUnicodeScalar()
    {
        foreach (SymbolRegular icon in Enum.GetValues<SymbolRegular>())
        {
            AssertGlyph((int)icon, icon.GetString());
        }

        foreach (SymbolFilled icon in Enum.GetValues<SymbolFilled>())
        {
            AssertGlyph((int)icon, icon.GetString());
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0xD800)]
    [InlineData(0xDFFF)]
    [InlineData(0x110000)]
    public void GetString_IgnoresInvalidCodePoints(int codePoint)
    {
        Assert.Empty(((SymbolRegular)codePoint).GetString());
        Assert.Empty(((SymbolFilled)codePoint).GetString());
    }

    private static void AssertGlyph(int codePoint, string glyph)
    {
        if (codePoint == 0)
        {
            Assert.Empty(glyph);
            return;
        }

        Assert.Equal(codePoint, char.ConvertToUtf32(glyph, 0));
        Assert.Equal(codePoint > 0xFFFF ? 2 : 1, glyph.Length);
    }
}
