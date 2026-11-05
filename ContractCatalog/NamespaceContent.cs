namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

/// <summary>
/// Represents the types of a namespace and the method and property signatures of each type.
/// </summary>
internal sealed class NamespaceContent
{
    /// <summary>
    /// Gets the type names of the namespace, sorted using ordinal comparison.
    /// </summary>
    public ImmutableArray<string> TypeNameList { get; init; } = [];

    /// <summary>
    /// Gets the table that associates each type name with its method signatures, sorted using ordinal comparison.
    /// </summary>
    public IReadOnlyDictionary<string, ImmutableArray<string>> MethodSignatureTable { get; init; } = new Dictionary<string, ImmutableArray<string>>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the table that associates each type name with its property signatures, sorted using ordinal comparison.
    /// </summary>
    public IReadOnlyDictionary<string, ImmutableArray<string>> PropertySignatureTable { get; init; } = new Dictionary<string, ImmutableArray<string>>(StringComparer.Ordinal);
}
