namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using CSharpV.Models;

/// <summary>
/// Represents the tables built from the contract of an assembly version. They are never modified once built.
/// </summary>
internal sealed class LoadedAssembly
{
    #region Init
    /// <summary>
    /// Gets the tables of an assembly version that is not found or failed to load.
    /// </summary>
    public static LoadedAssembly Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets a value indicating whether the contract of the assembly version was loaded. The default is <see langword="false"/>.
    /// </summary>
    public bool IsLoaded { get; init; }

    /// <summary>
    /// Gets the table that associates each full method signature with its contract.
    /// </summary>
    public IReadOnlyDictionary<string, MethodContract> MethodTable { get; init; } = new Dictionary<string, MethodContract>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the table that associates each full property signature with its contract.
    /// </summary>
    public IReadOnlyDictionary<string, PropertyContract> PropertyTable { get; init; } = new Dictionary<string, PropertyContract>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the table that associates each type signature with the invariants of the type, which can be empty.
    /// </summary>
    public IReadOnlyDictionary<string, ImmutableArray<Invariant>> InvariantTable { get; init; } = new Dictionary<string, ImmutableArray<Invariant>>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the namespaces of the assembly version, sorted using ordinal comparison.
    /// </summary>
    public ImmutableArray<string> NamespaceList { get; init; } = [];

    /// <summary>
    /// Gets the table that associates each namespace with its content.
    /// </summary>
    public IReadOnlyDictionary<string, NamespaceContent> NamespaceTable { get; init; } = new Dictionary<string, NamespaceContent>(StringComparer.Ordinal);
    #endregion
}
