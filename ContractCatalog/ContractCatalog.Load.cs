namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using CSharpV.Models;

/// <content>
/// Contains the loading of resources and the tables of loaded contracts.
/// </content>
/// <remarks>
/// The specification treats any failure to read a resource as a failed load, whatever its cause.
/// An <see cref="OutOfMemoryException"/> is not a load failure: it propagates.
/// </remarks>
public static partial class ContractCatalog
{
    private static readonly Dictionary<string, MethodContract> EmptyMethodTable = new(StringComparer.Ordinal);

    // A method table is never modified once added, so that concurrent queries can read it without locking.
    private static readonly ConcurrentDictionary<string, Dictionary<string, MethodContract>> LoadedTable = new(StringComparer.Ordinal);

    // Used as a set: only the keys matter.
    private static readonly ConcurrentDictionary<string, bool> FailedTable = new(StringComparer.Ordinal);

    private static bool TryFindMethodContract(string uniqueId, string fullMethodSignature, out MethodContract methodContract)
    {
        if (TryGetMethodTable(uniqueId, out Dictionary<string, MethodContract> MethodTable) &&
            MethodTable.TryGetValue(fullMethodSignature, out MethodContract? Found))
        {
            methodContract = Found;
            return true;
        }

        methodContract = MethodContract.Empty;
        return false;
    }

    private static bool TryGetMethodTable(string uniqueId, out Dictionary<string, MethodContract> methodTable)
    {
        if (FailedTable.ContainsKey(uniqueId))
        {
            methodTable = EmptyMethodTable;
            return false;
        }

        if (LoadedTable.TryGetValue(uniqueId, out Dictionary<string, MethodContract>? Loaded))
        {
            methodTable = Loaded;
            return true;
        }

        if (ResourceNameTable.Value.TryGetValue(uniqueId, out string? ResourceName) &&
            TryReadResource(ResourceName, out byte[] Data) &&
            TryReadContract(Data, out AssemblyContract Contract))
        {
            // If another thread added a table for the same ID in the meantime, that table is kept and this one is discarded.
            methodTable = LoadedTable.GetOrAdd(uniqueId, CreateMethodTable(Contract));
            return true;
        }

        _ = FailedTable.TryAdd(uniqueId, true);
        methodTable = EmptyMethodTable;
        return false;
    }

    private static bool TryReadResource(string resourceName, out byte[] data)
    {
        try
        {
            using Stream Resource = ResourceAssembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException($"The resource '{resourceName}' cannot be opened.");
            using MemoryStream Copy = new();

            Resource.CopyTo(Copy);
            data = Copy.ToArray();
            return true;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            RecordException(ref RecordedException, args);
            data = [];
            return false;
        }
    }

    private static bool TryReadContract(byte[] data, out AssemblyContract contract)
    {
        try
        {
            contract = ReaderWriter.ContractSerializer.ReadAssemblyContract(data);
            return true;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            RecordException(ref RecordedReadException, args);
            contract = AssemblyContract.Empty;
            return false;
        }
    }

    private static Dictionary<string, MethodContract> CreateMethodTable(AssemblyContract contract)
    {
        Dictionary<string, MethodContract> Table = new(StringComparer.Ordinal);

        // The packer checks that full method signatures are unique within an assembly, so no entry is replaced.
        foreach (NamespaceContract Namespace in contract.Namespaces)
            foreach (TypeContract Type in Namespace.Types)
                foreach (MethodContract Method in Type.Methods)
                    Table[$"{Type.Signature}.{Method.Signature}"] = Method;

        return Table;
    }
}
