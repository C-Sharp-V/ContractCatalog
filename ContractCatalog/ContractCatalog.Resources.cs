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
    private static readonly Lazy<Dictionary<string, ImmutableArray<Version>>> VersionTable = new(CreateVersionTable);
    private static readonly Lazy<Dictionary<string, string>> ResourceNameTable = new(CreateResourceNameTable);

    private static Dictionary<string, ImmutableArray<Version>> CreateVersionTable()
    {
        Dictionary<string, SortedSet<Version>> VersionSetTable = new(StringComparer.Ordinal);

        foreach (string ResourceName in ResourceAssembly.GetManifestResourceNames())
            if (TryParseResourceName(ResourceName, out string AssemblyName, out Version Version))
            {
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
            if (TryParseResourceName(ResourceName, out string AssemblyName, out Version Version))
            {
                string UniqueId = GetUniqueId(AssemblyName, Version);

                // The packer prevents two resources with the same unique ID. Should it happen, the first one is kept rather than failing.
                if (!Table.ContainsKey(UniqueId))
                    Table.Add(UniqueId, ResourceName);
            }

        return Table;
    }

    private static bool TryParseResourceName(string resourceName, out string assemblyName, out Version version)
    {
        string[] PartList = resourceName.Split('\\', '/');

        if (PartList.Length == 3 &&
            PartList[0].Length > 0 &&
            string.Equals(PartList[2], ResourceFileName, StringComparison.Ordinal) &&
            Version.TryParse(PartList[1], out Version? Parsed) &&
            Parsed.Build >= 0 &&
            Parsed.Revision >= 0)
        {
            assemblyName = PartList[0];
            version = Parsed;
            return true;
        }

        assemblyName = string.Empty;
        version = new Version();
        return false;
    }

    private static string GetUniqueId(string assemblyName, Version version)
        => $"{ToUpperInvariant(assemblyName)}/{version}";

    private static string ToUpperInvariant(string value)
        => value.ToUpper(CultureInfo.InvariantCulture);
}
