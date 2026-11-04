namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;

/// <content>
/// Contains the tables built once from the list of resources.
/// </content>
public static partial class ContractCatalog
{
    private const string ResourceFileName = "contracts.bin";

    // Lazy<T> runs each factory once, even when the first queries are concurrent, and the tables are never modified afterward.
    // The fields are replaced only by ResetResourceList, when no query runs.
    private static Lazy<Dictionary<string, ImmutableArray<Version>>> VersionTable = new(CreateVersionTable);
    private static Lazy<Dictionary<string, string>> ResourceNameTable = new(CreateResourceNameTable);
    private static Lazy<ImmutableArray<string>> LazyAssemblyNameList = new(CreateAssemblyNameList);

    /// <summary>
    /// Discards the tables built from the list of resources, so that the next query reads the list again from <see cref="ResourceAssembly"/>.
    /// The method tables of loaded resources are kept: see <see cref="ResetLoadedResources"/>. No query must run during this call.
    /// </summary>
    internal static void ResetResourceList()
    {
        VersionTable = new(CreateVersionTable);
        ResourceNameTable = new(CreateResourceNameTable);
        LazyAssemblyNameList = new(CreateAssemblyNameList);
    }

    private static Dictionary<string, ImmutableArray<Version>> CreateVersionTable()
    {
        Dictionary<string, SortedSet<Version>> VersionSetTable = new(StringComparer.Ordinal);

        foreach (string ResourceName in ResourceAssembly.GetManifestResourceNames())
        {
            ParseResourceName(ResourceName, out string AssemblyName, out Version Version);

            string Key = ToUpperInvariant(AssemblyName);

            if (!VersionSetTable.TryGetValue(Key, out SortedSet<Version>? VersionSet))
            {
                VersionSet = [];
                VersionSetTable.Add(Key, VersionSet);
            }

            _ = VersionSet.Add(Version);
        }

        Dictionary<string, ImmutableArray<Version>> Table = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, SortedSet<Version>> Entry in VersionSetTable)
            Table.Add(Entry.Key, [.. Entry.Value]);

        return Table;
    }

    private static Dictionary<string, string> CreateResourceNameTable()
    {
        Dictionary<string, string> Table = new(StringComparer.Ordinal);

        foreach (string ResourceName in ResourceAssembly.GetManifestResourceNames())
        {
            ParseResourceName(ResourceName, out string AssemblyName, out Version Version);

            string UniqueId = GetUniqueId(AssemblyName, Version);

            // The packer prevents two resources with the same unique ID. Should it happen, the first one is kept rather than failing.
            if (!Table.ContainsKey(UniqueId))
                Table.Add(UniqueId, ResourceName);
        }

        return Table;
    }

    private static ImmutableArray<string> CreateAssemblyNameList()
    {
        HashSet<string> NameSet = new(StringComparer.OrdinalIgnoreCase);
        List<string> NameList = [];

        foreach (string ResourceName in ResourceAssembly.GetManifestResourceNames())
        {
            ParseResourceName(ResourceName, out string AssemblyName, out _);

            // An ignored resource has the empty name. Of two names that differ only by case, the first one is kept.
            if (AssemblyName.Length > 0 && NameSet.Add(AssemblyName))
                NameList.Add(AssemblyName);
        }

        return ToSortedList(NameList);
    }

    private static void ParseResourceName(string resourceName, out string assemblyName, out Version version)
    {
        string[] PartList = resourceName.Split('\\', '/');

        // An empty assembly name is accepted, but no query can find it, since an empty name is an invalid argument.
        if (PartList.Length == 3 &&
            string.Equals(PartList[2], ResourceFileName, StringComparison.Ordinal) &&
            Version.TryParse(PartList[1], out Version? Parsed) &&
            Parsed.Build >= 0 &&
            Parsed.Revision >= 0)
        {
            assemblyName = PartList[0];
            version = Parsed;
        }
        else
        {
            // Stryker disable once string : an invalid resource name is recorded under the empty assembly name so that no query can find it, since an empty name is an invalid argument. Replacing it with another name only exposes the resource to a query for that exact name, which no client makes.
            assemblyName = string.Empty;
            version = new Version();
        }
    }

    private static string GetUniqueId(string assemblyName, Version version)
        => $"{ToUpperInvariant(assemblyName)}/{version}";

    private static string ToUpperInvariant(string value)
        => value.ToUpper(CultureInfo.InvariantCulture);
}
