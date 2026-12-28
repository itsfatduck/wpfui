// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

/* NOTE: This date time helper assumes it is working in a Gregorian calendar
   If we ever support non-Gregorian calendars this class would need to be redesigned */

namespace Wpf.Ui.Controls;

internal static class DateTimeHelper
{
    public static DateTimeFormatInfo GetCurrentDateFormat()
    {
        return GetDateFormat(CultureInfo.CurrentCulture);
    }

    internal static DateTimeFormatInfo GetDateFormat(CultureInfo culture)
    {
        if (culture.Calendar is GregorianCalendar)
        {
            return culture.DateTimeFormat;
        }

        GregorianCalendar? foundCal = null;
        foreach (System.Globalization.Calendar cal in culture.OptionalCalendars)
        {
            if (cal is GregorianCalendar gregorianCalendar)
            {
                // Return the first Gregorian calendar with CalendarType == Localized
                // Otherwise return the first Gregorian calendar
                foundCal ??= gregorianCalendar;

                if (gregorianCalendar.CalendarType == GregorianCalendarTypes.Localized)
                {
                    foundCal = gregorianCalendar;
                    break;
                }
            }
        }

        DateTimeFormatInfo dtfi;
        if (foundCal == null)
        {
            // if there are no GregorianCalendars in the OptionalCalendars list, use the invariant dtfi
            dtfi = ((CultureInfo)CultureInfo.InvariantCulture.Clone()).DateTimeFormat;
            dtfi.Calendar = new GregorianCalendar();
        }
        else
        {
            dtfi = ((CultureInfo)culture.Clone()).DateTimeFormat;
            dtfi.Calendar = foundCal;
        }

        return dtfi;
    }
}
