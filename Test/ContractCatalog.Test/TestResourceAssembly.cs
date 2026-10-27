namespace CSharpV.Contracts.Catalog.Test;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

// An assembly whose resources are created in memory, so that the tests control their names and content, and count how often each one is opened.
internal sealed class TestResourceAssembly(IReadOnlyList<(string Name, Func<Stream?> Open)> resourceList) : Assembly
{
    private readonly ConcurrentDictionary<string, int> OpenCountTable = new(StringComparer.Ordinal);

    public override string[] GetManifestResourceNames()
    {
        string[] NameList = new string[resourceList.Count];

        for (int i = 0; i < resourceList.Count; i++)
            NameList[i] = resourceList[i].Name;

        return NameList;
    }

    public override Stream? GetManifestResourceStream(string name)
    {
        foreach ((string Name, Func<Stream?> Open) in resourceList)
            if (string.Equals(Name, name, StringComparison.Ordinal))
            {
                _ = OpenCountTable.AddOrUpdate(name, 1, (p, count) => count + 1);
                return Open();
            }

        return null;
    }

    public int GetOpenCount(string name)
        => OpenCountTable.TryGetValue(name, out int Count) ? Count : 0;

    public void ResetOpenCounts()
        => OpenCountTable.Clear();
}
