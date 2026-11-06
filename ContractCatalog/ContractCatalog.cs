namespace CSharpV.Contracts.Catalog;

using System;
using System.Collections.Immutable;
using System.Reflection;
using System.Threading;
using CSharpV.Models;

/// <summary>
/// Provides the code contracts of the types, methods and properties of the assemblies the catalog supports.
/// </summary>
public static partial class ContractCatalog
{
    /// <summary>
    /// The largest value of each part of an assembly version, stored as a 16-bit value in assembly metadata.
    /// </summary>
    internal const int MaxVersionPart = 65535;

    private static Exception? RecordedException;
    private static Exception? RecordedReadException;

    /// <summary>
    /// Gets the first exception caught during a query, other than those thrown when deserializing a contract, or <see langword="null"/> if there is none.
    /// </summary>
    public static Exception? LastException => Volatile.Read(ref RecordedException);

    /// <summary>
    /// Gets the first exception thrown when deserializing a contract during a query, or <see langword="null"/> if there is none.
    /// </summary>
    public static Exception? LastReadException => Volatile.Read(ref RecordedReadException);

    /// <summary>
    /// Gets or sets the assembly whose embedded resources hold the contracts. The default is the catalog assembly.
    /// The list of resources is read from it once, at the first query or at the first query after <see cref="ResetResourceList"/>.
    /// </summary>
    internal static Assembly ResourceAssembly { get; set; } = typeof(ContractCatalog).Assembly;

    /// <summary>
    /// Gets the versions of an assembly for which the catalog has contracts.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="assemblyVersionList">Upon return, the versions of the assembly, sorted in ascending order and without duplicates, or an empty list if the assembly is unknown.</param>
    /// <returns><see langword="true"/> if the catalog has contracts for at least one version of the assembly; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> is empty.</exception>
    public static bool TryGetAssemblyVersionList(string assemblyName, out ImmutableArray<Version> assemblyVersionList)
    {
        ValidateAssemblyName(assemblyName);

        if (VersionTable.Value.TryGetValue(ToUpperInvariant(assemblyName), out ImmutableArray<Version> Found))
        {
            assemblyVersionList = Found;
            return true;
        }

        assemblyVersionList = [];
        return false;
    }

    /// <summary>
    /// Gets the contract of a method in a version of an assembly.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="fullMethodSignature">The documentation comment ID of the method, without its <c>M:</c> prefix.</param>
    /// <param name="methodContract">Upon return, the contract of the method, or <see cref="MethodContract.Empty"/> if it is not found.</param>
    /// <returns><see langword="true"/> if the catalog has a contract for the method; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/> or <paramref name="fullMethodSignature"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> or <paramref name="fullMethodSignature"/> is empty, or <paramref name="version"/> doesn't have four parts each between 0 and 65535.</exception>
    public static bool TryGetMethodContract(string assemblyName, Version version, string fullMethodSignature, out MethodContract methodContract)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);
        ArgumentNullException.ThrowIfNull(fullMethodSignature);

        return fullMethodSignature.Length == 0
            ? throw new ArgumentException("The full method signature is empty.", nameof(fullMethodSignature))
            : TryFindMethodContract(GetUniqueId(assemblyName, version), fullMethodSignature, out methodContract);
    }

    /// <summary>
    /// Gets the contract of a method in a version of an assembly, for example to follow the reference of an inherited contract.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="fullMemberName">The full name of the method.</param>
    /// <param name="methodContract">Upon return, the contract of the method, or <see cref="MethodContract.Empty"/> if it is not found.</param>
    /// <returns><see langword="true"/> if the catalog has a contract for the method; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/> or <paramref name="fullMemberName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> is empty, <paramref name="version"/> doesn't have four parts each between 0 and 65535, or <paramref name="fullMemberName"/> is not valid, as is the case for <see cref="FullMemberName.Empty"/>.</exception>
    public static bool TryGetMethodContract(string assemblyName, Version version, FullMemberName fullMemberName, out MethodContract methodContract)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);

        // This call also validates fullMemberName, with the same parameter name.
        string FullMemberSignature = StringFormatHelper.ToFullMemberSignature(fullMemberName);

        return TryFindMethodContract(GetUniqueId(assemblyName, version), FullMemberSignature, out methodContract);
    }

    /// <summary>
    /// Gets the contract of a property or an indexer in a version of an assembly.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="fullPropertySignature">The documentation comment ID of the property, without its <c>P:</c> prefix.</param>
    /// <param name="propertyContract">Upon return, the contract of the property, or <see cref="PropertyContract.Empty"/> if it is not found.</param>
    /// <returns><see langword="true"/> if the catalog has a contract for the property; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/> or <paramref name="fullPropertySignature"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> or <paramref name="fullPropertySignature"/> is empty, or <paramref name="version"/> doesn't have four parts each between 0 and 65535.</exception>
    public static bool TryGetPropertyContract(string assemblyName, Version version, string fullPropertySignature, out PropertyContract propertyContract)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);
        ArgumentNullException.ThrowIfNull(fullPropertySignature);

        return fullPropertySignature.Length == 0
            ? throw new ArgumentException("The full property signature is empty.", nameof(fullPropertySignature))
            : TryFindPropertyContract(GetUniqueId(assemblyName, version), fullPropertySignature, out propertyContract);
    }

    /// <summary>
    /// Gets the contract of a property or an indexer in a version of an assembly, for example to follow the reference of an inherited contract.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="fullMemberName">The full name of the property.</param>
    /// <param name="propertyContract">Upon return, the contract of the property, or <see cref="PropertyContract.Empty"/> if it is not found.</param>
    /// <returns><see langword="true"/> if the catalog has a contract for the property; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/> or <paramref name="fullMemberName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> is empty, <paramref name="version"/> doesn't have four parts each between 0 and 65535, or <paramref name="fullMemberName"/> is not valid, as is the case for <see cref="FullMemberName.Empty"/>.</exception>
    public static bool TryGetPropertyContract(string assemblyName, Version version, FullMemberName fullMemberName, out PropertyContract propertyContract)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);

        // This call also validates fullMemberName, with the same parameter name.
        string FullMemberSignature = StringFormatHelper.ToFullMemberSignature(fullMemberName);

        return TryFindPropertyContract(GetUniqueId(assemblyName, version), FullMemberSignature, out propertyContract);
    }

    /// <summary>
    /// Gets the invariants of a type in a version of an assembly. Invariants of its base types and of the interfaces it implements are not included.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="fullTypeSignature">The documentation comment ID of the type, without its <c>T:</c> prefix.</param>
    /// <param name="invariantList">Upon return, the invariants of the type, which can be empty, or an empty list if the type is not found.</param>
    /// <returns><see langword="true"/> if the catalog knows the type, even if it has no invariant; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/> or <paramref name="fullTypeSignature"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> or <paramref name="fullTypeSignature"/> is empty, or <paramref name="version"/> doesn't have four parts each between 0 and 65535.</exception>
    public static bool TryGetTypeInvariants(string assemblyName, Version version, string fullTypeSignature, out ImmutableArray<Invariant> invariantList)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);
        ArgumentNullException.ThrowIfNull(fullTypeSignature);

        return fullTypeSignature.Length == 0
            ? throw new ArgumentException("The full type signature is empty.", nameof(fullTypeSignature))
            : TryFindTypeInvariants(GetUniqueId(assemblyName, version), fullTypeSignature, out invariantList);
    }

    /// <summary>
    /// Gets the invariants of a type in a version of an assembly, for example to get those of a base type. Invariants of its base types and of the interfaces it implements are not included.
    /// </summary>
    /// <param name="assemblyName">The name of the assembly, compared without regard to case.</param>
    /// <param name="version">The version of the assembly, with four parts.</param>
    /// <param name="fullTypeName">The full name of the type.</param>
    /// <param name="invariantList">Upon return, the invariants of the type, which can be empty, or an empty list if the type is not found.</param>
    /// <returns><see langword="true"/> if the catalog knows the type, even if it has no invariant; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assemblyName"/>, <paramref name="version"/> or <paramref name="fullTypeName"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="assemblyName"/> is empty, <paramref name="version"/> doesn't have four parts each between 0 and 65535, or <paramref name="fullTypeName"/> is not valid, as is the case for <see cref="FullTypeName.Empty"/>.</exception>
    public static bool TryGetTypeInvariants(string assemblyName, Version version, FullTypeName fullTypeName, out ImmutableArray<Invariant> invariantList)
    {
        ValidateAssemblyName(assemblyName);
        ValidateVersion(version);

        // This call also validates fullTypeName, with the same parameter name.
        string FullTypeSignature = StringFormatHelper.ToFullTypeName(fullTypeName);

        return TryFindTypeInvariants(GetUniqueId(assemblyName, version), FullTypeSignature, out invariantList);
    }

    /// <summary>
    /// Clears the method tables of loaded resources, including those that failed to load, and the recorded exceptions.
    /// The list of resources is kept: see <see cref="ResetResourceList"/>. No query must run during this call.
    /// </summary>
    internal static void ResetLoadedResources()
    {
        LoadedTable.Clear();
        Volatile.Write(ref RecordedException, null);
        Volatile.Write(ref RecordedReadException, null);
    }

    private static void ValidateAssemblyName(string assemblyName)
    {
        ArgumentNullException.ThrowIfNull(assemblyName);

        if (assemblyName.Length == 0)
            throw new ArgumentException("The assembly name is empty.", nameof(assemblyName));
    }

    private static void ValidateVersion(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);

        if (version.Build < 0 ||
            version.Revision < 0 ||
            version.Major > MaxVersionPart ||
            version.Minor > MaxVersionPart ||
            version.Build > MaxVersionPart ||
            version.Revision > MaxVersionPart)
        {
            throw new ArgumentException("The version must have four parts, each between 0 and 65535.", nameof(version));
        }
    }

    private static void RecordException(ref Exception? recorded, Exception exception)
        => _ = Interlocked.CompareExchange(ref recorded, exception, null);
}
