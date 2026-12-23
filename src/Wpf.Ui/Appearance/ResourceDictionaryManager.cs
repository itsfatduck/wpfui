// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;

namespace Wpf.Ui.Appearance;

/// <summary>
/// Allows managing application dictionaries.
/// </summary>
internal class ResourceDictionaryManager
{
    /// <summary>
    /// Gets the namespace, e.g. the library the resource is being searched for.
    /// </summary>
    public string SearchNamespace { get; }

    public ResourceDictionaryManager(string searchNamespace)
    {
        SearchNamespace = searchNamespace;
    }

    /// <summary>
    /// Shows whether the application contains the <see cref="ResourceDictionary"/>.
    /// </summary>
    /// <param name="resourceLookup">Any part of the resource name.</param>
    /// <returns><see langword="false"/> if it doesn't exist.</returns>
    public bool HasDictionary(string resourceLookup)
    {
        return GetDictionary(resourceLookup) != null;
    }

    /// <summary>
    /// Gets the <see cref="ResourceDictionary"/> if exists.
    /// </summary>
    /// <param name="resourceLookup">Any part of the resource name.</param>
    /// <returns><see cref="ResourceDictionary"/>, <see langword="null"/> if it doesn't exist.</returns>
    public ResourceDictionary? GetDictionary(string resourceLookup)
    {
        return FindDictionary(resourceLookup) is { } match ? match.Dictionaries[match.Index] : null;
    }

    /// <summary>
    /// Replaces the first matching dictionary if its URI changed.
    /// </summary>
    /// <returns>Whether a matching dictionary now uses the requested URI.</returns>
    public bool UpdateDictionary(string resourceLookup, Uri? newResourceUri)
    {
        if (newResourceUri is null || FindDictionary(resourceLookup) is not { } match)
        {
            return false;
        }

        if (match.Dictionaries[match.Index].Source != newResourceUri)
        {
            match.Dictionaries[match.Index] = new ResourceDictionary { Source = newResourceUri };
        }

        return true;
    }

    private (Collection<ResourceDictionary> Dictionaries, int Index)? FindDictionary(string resourceLookup)
    {
        Collection<ResourceDictionary> roots = UiApplication.Current.Resources.MergedDictionaries;
        for (var i = 0; i < roots.Count; i++)
        {
            if (Matches(roots[i], resourceLookup))
            {
                return (roots, i);
            }

            Collection<ResourceDictionary> nested = roots[i].MergedDictionaries;
            for (var j = 0; j < nested.Count; j++)
            {
                if (Matches(nested[j], resourceLookup))
                {
                    return (nested, j);
                }
            }
        }

        return null;
    }

    private bool Matches(ResourceDictionary dictionary, string resourceLookup)
    {
        string? uri = dictionary.Source?.ToString();
        return uri is not null
            && uri.Contains(SearchNamespace, StringComparison.OrdinalIgnoreCase)
            && uri.Contains(resourceLookup, StringComparison.OrdinalIgnoreCase);
    }
}
