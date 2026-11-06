namespace CSharpV.Contracts.Catalog.Packer;

using System;
using System.Collections.Generic;
using System.IO;
using CSharpV.Models;

/// <content>
/// Contains the checks made on a code contract before it is written.
/// </content>
internal static partial class Program
{
    /// <summary>
    /// The largest value of each part of an assembly version, stored as a 16-bit value in assembly metadata.
    /// </summary>
    internal const int MaxVersionPart = 65535;

    /// <summary>
    /// Checks whether a directory name is a valid assembly version, with four parts, in canonical form.
    /// </summary>
    /// <param name="name">The directory name to check.</param>
    /// <returns><see langword="true"/> if <paramref name="name"/> is identical to the string that <see cref="Version.ToString()"/> returns for the version it represents, with each of the four parts at most <see cref="MaxVersionPart"/>; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    internal static bool IsCanonicalVersion(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return Version.TryParse(name, out Version? Parsed) &&
               Parsed.Build >= 0 &&
               Parsed.Revision >= 0 &&
               Parsed.Major <= MaxVersionPart &&
               Parsed.Minor <= MaxVersionPart &&
               Parsed.Build <= MaxVersionPart &&
               Parsed.Revision <= MaxVersionPart &&
               string.Equals(Parsed.ToString(), name, StringComparison.Ordinal);
    }

    private static bool TryCheckContract(string path, string versionPath, string assemblyName, string versionName, AssemblyContract contract, TextWriter error)
    {
        if (!TryCheckConditionSources(path, contract, error))
            return false;

        if (!IsCanonicalVersion(versionName))
        {
            error.WriteLine($"Version directory '{versionPath}' is not a valid version in canonical form.");
            return false;
        }

        return TryCheckNameAndVersion(path, assemblyName, versionName, contract, error) &&
               TryCheckUniqueNamespaces(path, contract, error) &&
               TryCheckTypeSignatures(path, contract, error) &&
               TryCheckUniqueSignatures(path, contract, error);
    }

    // Version 3.0 of the data model, which the invariant-free format version follows, has no Invariants member.
    private static bool TryCheckInvariantsSupported(string path, string formatVersion, AssemblyContract contract, TextWriter error)
    {
        if (!string.Equals(formatVersion, ContractEnvelope.InvariantFreeFormatVersion, StringComparison.Ordinal))
            return true;

        foreach (TypeContract Type in GetTypes(contract))
            if (Type.Invariants.Length > 0)
            {
                error.WriteLine($"File '{path}' has format version '{formatVersion}', which doesn't support the invariants of the type '{Type.Signature}'.");
                return false;
            }

        return true;
    }

    private static bool TryCheckConditionSources(string path, AssemblyContract contract, TextWriter error)
    {
        foreach (ConditionSource Source in GetConditionSources(contract))
            if (!Enum.IsDefined(Source))
            {
                error.WriteLine($"File '{path}' contains the invalid condition source '{(int)Source}'.");
                return false;
            }

        return true;
    }

    private static bool TryCheckNameAndVersion(string path, string assemblyName, string versionName, AssemblyContract contract, TextWriter error)
    {
        if (!string.Equals(contract.Name, assemblyName, StringComparison.Ordinal))
        {
            error.WriteLine($"File '{path}' has the assembly name '{contract.Name}', which doesn't match its directory '{assemblyName}'.");
            return false;
        }

        if (!string.Equals(contract.Version, versionName, StringComparison.Ordinal))
        {
            error.WriteLine($"File '{path}' has the assembly version '{contract.Version}', which doesn't match its directory '{versionName}'.");
            return false;
        }

        return true;
    }

    private static bool TryCheckUniqueNamespaces(string path, AssemblyContract contract, TextWriter error)
    {
        HashSet<string> NamespaceSet = new(StringComparer.Ordinal);

        foreach (NamespaceContract Namespace in contract.Namespaces)
            if (!NamespaceSet.Add(Namespace.Namespace))
            {
                error.WriteLine($"File '{path}' contains the namespace '{Namespace.Namespace}' more than once.");
                return false;
            }

        return true;
    }

    private static bool TryCheckTypeSignatures(string path, AssemblyContract contract, TextWriter error)
    {
        HashSet<string> SignatureSet = new(StringComparer.Ordinal);

        foreach (NamespaceContract Namespace in contract.Namespaces)
            foreach (TypeContract Type in Namespace.Types)
            {
                if (!IsInNamespace(Type.Signature, Namespace.Namespace))
                {
                    error.WriteLine($"File '{path}' contains the type '{Type.Signature}', which is not in its namespace '{Namespace.Namespace}'.");
                    return false;
                }

                if (!SignatureSet.Add(Type.Signature))
                {
                    error.WriteLine($"File '{path}' contains the type '{Type.Signature}' more than once.");
                    return false;
                }
            }

        return true;
    }

    private static bool IsInNamespace(string typeSignature, string namespaceQualifiedName)
    {
        string Prefix = $"{namespaceQualifiedName}.";

        return typeSignature.Length > Prefix.Length && typeSignature.StartsWith(Prefix, StringComparison.Ordinal);
    }

    private static bool TryCheckUniqueSignatures(string path, AssemblyContract contract, TextWriter error)
    {
        HashSet<string> SignatureSet = new(StringComparer.Ordinal);

        // Methods and properties share the set, since a full member name doesn't tell them apart.
        foreach (string Signature in GetFullMemberSignatures(contract))
            if (!SignatureSet.Add(Signature))
            {
                error.WriteLine($"File '{path}' contains the member '{Signature}' more than once.");
                return false;
            }

        return true;
    }

    private static IEnumerable<TypeContract> GetTypes(AssemblyContract contract)
    {
        foreach (NamespaceContract Namespace in contract.Namespaces)
            foreach (TypeContract Type in Namespace.Types)
                yield return Type;
    }

    private static IEnumerable<string> GetFullMemberSignatures(AssemblyContract contract)
    {
        foreach (TypeContract Type in GetTypes(contract))
        {
            foreach (MethodContract Method in Type.Methods)
                yield return $"{Type.Signature}.{Method.Signature}";

            foreach (PropertyContract Property in Type.Properties)
                yield return $"{Type.Signature}.{Property.Signature}";
        }
    }

    private static IEnumerable<MemberContract> GetMemberContracts(AssemblyContract contract)
    {
        foreach (TypeContract Type in GetTypes(contract))
        {
            foreach (MethodContract Method in Type.Methods)
                yield return Method.Contract;

            foreach (PropertyContract Property in Type.Properties)
            {
                if (Property.GetterContract is MemberContract GetterContract)
                    yield return GetterContract;

                if (Property.SetterContract is MemberContract SetterContract)
                    yield return SetterContract;
            }
        }
    }

    private static IEnumerable<ConditionSource> GetConditionSources(AssemblyContract contract)
    {
        foreach (TypeContract Type in GetTypes(contract))
            foreach (Invariant Item in Type.Invariants)
                yield return Item.Source;

        foreach (MemberContract Member in GetMemberContracts(contract))
        {
            foreach (Precondition Item in Member.Preconditions)
                yield return Item.Source;

            foreach (Postcondition Item in Member.Postconditions)
                yield return Item.Source;
        }
    }
}
