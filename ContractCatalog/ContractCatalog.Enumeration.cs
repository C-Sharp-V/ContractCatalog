namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Immutable;

/// <content>
/// Contains the queries that enumerate the content of the catalog.
/// </content>
public static partial class ContractCatalog
{
    /// <summary>
    /// Gets the names of the assemblies for which the catalog has contracts, in their original casing, sorted using ordinal comparison.
    /// The list is empty if the catalog has no resource. Getting it loads no resource.
    /// </summary>
    public static ImmutableArray<string> AssemblyNameList => LazyAssemblyNameList.Value;

    /// <summary>
    /// Gets the namespaces of a version of an assembly.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="namespaceList">Upon return, the namespaces, sorted using ordinal comparison, or an empty list if the assembly version is not found or failed to load.</param>
    /// <returns><see langword="true"/> if the contracts of the assembly version are loaded; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/> or <paramref name="version"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> is empty, or <paramref name="version"/> doesn't have four parts each between 0 and 65535.</exception>
    public static bool TryGetNamespaceList(string assemblyName, Version version, out ImmutableArray<string> namespaceList)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);

        LoadedAssembly Loaded = GetLoadedAssembly(GetUniqueId(assemblyName, version));

        namespaceList = Loaded.NamespaceList;
        return Loaded.IsLoaded;
    }

    /// <summary>
    /// Gets the type names of a namespace in a version of an assembly.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="namespaceQualifiedName">The namespace, compared using case-sensitive ordinal comparison.</param>
    /// <param name="typeNameList">Upon return, the type names, sorted using ordinal comparison, or an empty list if the namespace is not found.</param>
    /// <returns><see langword="true"/> if the namespace is found; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/> or <paramref name="namespaceQualifiedName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> or <paramref name="namespaceQualifiedName"/> is empty, or <paramref name="version"/> doesn't have four parts each between 0 and 65535.</exception>
    public static bool TryGetTypeNameList(string assemblyName, Version version, string namespaceQualifiedName, out ImmutableArray<string> typeNameList)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);
        ValidateNamespace(namespaceQualifiedName);

        if (GetLoadedAssembly(GetUniqueId(assemblyName, version)).NamespaceTable.TryGetValue(namespaceQualifiedName, out NamespaceContent? Content))
        {
            typeNameList = Content.TypeNameList;
            return true;
        }

        typeNameList = [];
        return false;
    }

    /// <summary>
    /// Gets the method signatures of a type in a version of an assembly.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="namespaceQualifiedName">The namespace of the type, compared using case-sensitive ordinal comparison.</param>
    /// <param name="typeName">The type name, compared using case-sensitive ordinal comparison.</param>
    /// <param name="methodSignatureList">Upon return, the method signatures, sorted using ordinal comparison, or an empty list if the type is not found.</param>
    /// <returns><see langword="true"/> if the type is found in the namespace; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/>, <paramref name="namespaceQualifiedName"/> or <paramref name="typeName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/>, <paramref name="namespaceQualifiedName"/> or <paramref name="typeName"/> is empty, or <paramref name="version"/> doesn't have four parts each between 0 and 65535.</exception>
    public static bool TryGetMethodSignatureList(string assemblyName, Version version, string namespaceQualifiedName, string typeName, out ImmutableArray<string> methodSignatureList)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);
        ValidateNamespace(namespaceQualifiedName);
        ValidateTypeName(typeName);

        // The namespace and the type name are looked up separately, so that a type is found only in its own namespace.
        if (GetLoadedAssembly(GetUniqueId(assemblyName, version)).NamespaceTable.TryGetValue(namespaceQualifiedName, out NamespaceContent? Content) &&
            Content.MethodSignatureTable.TryGetValue(typeName, out ImmutableArray<string> Found))
        {
            methodSignatureList = Found;
            return true;
        }

        methodSignatureList = [];
        return false;
    }

    /// <summary>
    /// Gets the property signatures of a type in a version of an assembly.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="namespaceQualifiedName">The namespace of the type, compared using case-sensitive ordinal comparison.</param>
    /// <param name="typeName">The type name, compared using case-sensitive ordinal comparison.</param>
    /// <param name="propertySignatureList">Upon return, the property signatures, sorted using ordinal comparison, or an empty list if the type is not found.</param>
    /// <returns><see langword="true"/> if the type is found in the namespace; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/>, <paramref name="namespaceQualifiedName"/> or <paramref name="typeName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/>, <paramref name="namespaceQualifiedName"/> or <paramref name="typeName"/> is empty, or <paramref name="version"/> doesn't have four parts each between 0 and 65535.</exception>
    public static bool TryGetPropertySignatureList(string assemblyName, Version version, string namespaceQualifiedName, string typeName, out ImmutableArray<string> propertySignatureList)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);
        ValidateNamespace(namespaceQualifiedName);
        ValidateTypeName(typeName);

        // The namespace and the type name are looked up separately, so that a type is found only in its own namespace.
        if (GetLoadedAssembly(GetUniqueId(assemblyName, version)).NamespaceTable.TryGetValue(namespaceQualifiedName, out NamespaceContent? Content) &&
            Content.PropertySignatureTable.TryGetValue(typeName, out ImmutableArray<string> Found))
        {
            propertySignatureList = Found;
            return true;
        }

        propertySignatureList = [];
        return false;
    }

    private static void ValidateNamespace(string namespaceQualifiedName)
    {
        ArgumentNullException.ThrowIfNull(namespaceQualifiedName);

        if (namespaceQualifiedName.Length == 0)
            throw new ArgumentException("The namespace is empty.", nameof(namespaceQualifiedName));
    }

    private static void ValidateTypeName(string typeName)
    {
        ArgumentNullException.ThrowIfNull(typeName);

        if (typeName.Length == 0)
            throw new ArgumentException("The type name is empty.", nameof(typeName));
    }
}
