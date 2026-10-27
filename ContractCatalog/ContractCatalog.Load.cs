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
    // A resource that failed to load has the empty table, so that it is not read again.
    private static readonly ConcurrentDictionary<string, Dictionary<string, MethodContract>> LoadedTable = new(StringComparer.Ordinal);

    private static bool TryFindMethodContract(string uniqueId, string fullMethodSignature, out MethodContract methodContract)
    {
        if (GetMethodTable(uniqueId).TryGetValue(fullMethodSignature, out MethodContract? Found))
        {
            methodContract = Found;
            return true;
        }

        methodContract = MethodContract.Empty;
        return false;
    }

    // If several threads load the same resource at the same time, the first table added is kept and the others are discarded.
    private static Dictionary<string, MethodContract> GetMethodTable(string uniqueId)
        => LoadedTable.GetOrAdd(uniqueId, LoadMethodTable);

    private static Dictionary<string, MethodContract> LoadMethodTable(string uniqueId)
        => ResourceNameTable.Value.TryGetValue(uniqueId, out string? ResourceName) &&
           TryReadResource(ResourceName, out byte[] Data) &&
           TryReadContract(Data, out AssemblyContract Contract)
            ? CreateMethodTable(Contract)
            : EmptyMethodTable;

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

            // Stryker disable once boolean : returning true creates an empty method table for the empty contract, which finds no method either, as the shared empty table does.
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
