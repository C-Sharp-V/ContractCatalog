namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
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
    // Tables are never modified once added, so that concurrent queries can read them without locking.
    // A resource that is not found or failed to load has the empty tables, so that it is not read again.
    private static readonly ConcurrentDictionary<string, LoadedAssembly> LoadedTable = new(StringComparer.Ordinal);

    private static bool TryFindMethodContract(string uniqueId, string fullMethodSignature, out MethodContract methodContract)
    {
        if (GetLoadedAssembly(uniqueId).MethodTable.TryGetValue(fullMethodSignature, out MethodContract? Found))
        {
            methodContract = Found;
            return true;
        }

        methodContract = MethodContract.Empty;
        return false;
    }

    private static bool TryFindPropertyContract(string uniqueId, string fullPropertySignature, out PropertyContract propertyContract)
    {
        if (GetLoadedAssembly(uniqueId).PropertyTable.TryGetValue(fullPropertySignature, out PropertyContract? Found))
        {
            propertyContract = Found;
            return true;
        }

        propertyContract = PropertyContract.Empty;
        return false;
    }

    private static bool TryFindTypeInvariants(string uniqueId, string fullTypeSignature, out ImmutableArray<Invariant> invariantList)
    {
        if (GetLoadedAssembly(uniqueId).InvariantTable.TryGetValue(fullTypeSignature, out ImmutableArray<Invariant> Found))
        {
            invariantList = Found;
            return true;
        }

        invariantList = [];
        return false;
    }

    // If several threads load the same resource at the same time, the first tables added are kept and the others are discarded.
    private static LoadedAssembly GetLoadedAssembly(string uniqueId)
        => LoadedTable.GetOrAdd(uniqueId, LoadAssembly);

    private static LoadedAssembly LoadAssembly(string uniqueId)
        => ResourceNameTable.Value.TryGetValue(uniqueId, out string? ResourceName) &&
           TryReadResource(ResourceName, out byte[] Data) &&
           TryReadContract(Data, out AssemblyContract Contract)
            ? CreateLoadedAssembly(Contract)
            : LoadedAssembly.Empty;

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
}
