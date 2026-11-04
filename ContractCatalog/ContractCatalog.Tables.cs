namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using CSharpV.Models;

/// <content>
/// Contains the tables built from the contract of an assembly version.
/// </content>
public static partial class ContractCatalog
{
    private static LoadedAssembly CreateLoadedAssembly(AssemblyContract contract)
    {
        Dictionary<string, MethodContract> MethodTable = new(StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, SortedSet<string>>> SignatureSetTable = new(StringComparer.Ordinal);

        foreach (NamespaceContract Namespace in contract.Namespaces)
        {
            Dictionary<string, SortedSet<string>> TypeTable = GetOrAddTypeTable(SignatureSetTable, Namespace.Namespace);

            foreach (TypeContract Type in Namespace.Types)
            {
                AddMethods(MethodTable, Type);

                if (TryGetTypeName(Namespace.Namespace, Type.Signature, out string TypeName))
                    AddMethodSignatures(TypeTable, TypeName, Type);
                else
                    Debug.Assert(TypeName.Length == 0, "The type name is always empty if TryGetTypeName returns false.");
            }
        }

        return new LoadedAssembly
        {
            IsLoaded = true,
            MethodTable = MethodTable,
            NamespaceList = ToSortedList(SignatureSetTable.Keys),
            NamespaceTable = CreateNamespaceTable(SignatureSetTable),
        };
    }

    private static Dictionary<string, SortedSet<string>> GetOrAddTypeTable(Dictionary<string, Dictionary<string, SortedSet<string>>> signatureSetTable, string namespaceQualifiedName)
    {
        if (!signatureSetTable.TryGetValue(namespaceQualifiedName, out Dictionary<string, SortedSet<string>>? TypeTable))
        {
            TypeTable = new(StringComparer.Ordinal);
            signatureSetTable.Add(namespaceQualifiedName, TypeTable);
        }

        return TypeTable;
    }

    private static void AddMethods(Dictionary<string, MethodContract> methodTable, TypeContract type)
    {
        // The packer checks that full method signatures are unique within an assembly, so no entry is replaced.
        foreach (MethodContract Method in type.Methods)
            methodTable[$"{type.Signature}.{Method.Signature}"] = Method;
    }

    // The packer checks that each type signature starts with the namespace that contains it. A type that doesn't is left out of the namespace table.
    private static bool TryGetTypeName(string namespaceQualifiedName, string typeSignature, out string typeName)
    {
        string Prefix = $"{namespaceQualifiedName}.";

        if (typeSignature.Length > Prefix.Length && typeSignature.StartsWith(Prefix, StringComparison.Ordinal))
        {
            typeName = typeSignature[Prefix.Length..];
            return true;
        }

        typeName = string.Empty;
        return false;
    }

    private static void AddMethodSignatures(Dictionary<string, SortedSet<string>> typeTable, string typeName, TypeContract type)
    {
        if (!typeTable.TryGetValue(typeName, out SortedSet<string>? SignatureSet))
        {
            SignatureSet = new(StringComparer.Ordinal);
            typeTable.Add(typeName, SignatureSet);
        }

        foreach (MethodContract Method in type.Methods)
            _ = SignatureSet.Add(Method.Signature);
    }

    private static Dictionary<string, NamespaceContent> CreateNamespaceTable(Dictionary<string, Dictionary<string, SortedSet<string>>> signatureSetTable)
    {
        Dictionary<string, NamespaceContent> Table = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, Dictionary<string, SortedSet<string>>> Entry in signatureSetTable)
            Table.Add(Entry.Key, CreateNamespaceContent(Entry.Value));

        return Table;
    }

    private static NamespaceContent CreateNamespaceContent(Dictionary<string, SortedSet<string>> typeTable)
    {
        Dictionary<string, ImmutableArray<string>> MethodSignatureTable = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, SortedSet<string>> Entry in typeTable)
            MethodSignatureTable.Add(Entry.Key, [.. Entry.Value]);

        return new NamespaceContent
        {
            TypeNameList = ToSortedList(typeTable.Keys),
            MethodSignatureTable = MethodSignatureTable,
        };
    }

    private static ImmutableArray<string> ToSortedList(IEnumerable<string> nameList)
    {
        string[] SortedList = [.. nameList];

        Array.Sort(SortedList, StringComparer.Ordinal);
        return [.. SortedList];
    }
}
