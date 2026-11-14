namespace CSharpV.Contracts.Catalog.ReaderWriter;

using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using CSharpV.Models;

/// <summary>
/// Serializes assembly contracts to a binary format.
/// </summary>
internal static partial class ContractSerializer
{
    private static readonly byte[] Padding = new byte[Alignment - 1];

    /// <summary>
    /// Writes an assembly contract, and all objects it references, to a stream.
    /// </summary>
    /// <param name="stream">The stream to write to. It must be writable but doesn't have to be seekable.</param>
    /// <param name="assemblyContract">The assembly contract to write.</param>
    /// <param name="length">Upon return, the number of bytes written to the stream.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> or <paramref name="assemblyContract"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException"><paramref name="stream"/> does not support writing.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="stream"/> is closed.</exception>
    /// <exception cref="IOException">An I/O error occurs.</exception>
    public static void WriteAssemblyContract(Stream stream, AssemblyContract assemblyContract, out int length)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(assemblyContract);

        Debug.Assert(Padding.Length == Alignment - 1);

        length = 0;
        WriteString(stream, assemblyContract.Hash, ref length);
        WriteString(stream, assemblyContract.Name, ref length);
        WriteString(stream, assemblyContract.Version, ref length);

        WriteInt32(stream, assemblyContract.Namespaces.Length, ref length);
        foreach (NamespaceContract Item in assemblyContract.Namespaces)
            WriteNamespaceContract(stream, Item, ref length);
    }

    private static void WriteNamespaceContract(Stream stream, NamespaceContract namespaceContract, ref int length)
    {
        WriteString(stream, namespaceContract.Namespace, ref length);

        WriteInt32(stream, namespaceContract.Types.Length, ref length);
        foreach (TypeContract Item in namespaceContract.Types)
            WriteTypeContract(stream, Item, ref length);
    }

    private static void WriteTypeContract(Stream stream, TypeContract typeContract, ref int length)
    {
        WriteString(stream, typeContract.Signature, ref length);

        WriteInt32(stream, typeContract.Invariants.Length, ref length);
        foreach (Invariant Item in typeContract.Invariants)
            WriteInvariant(stream, Item, ref length);

        WriteInt32(stream, typeContract.Methods.Length, ref length);
        foreach (MethodContract Item in typeContract.Methods)
            WriteMethodContract(stream, Item, ref length);

        WriteInt32(stream, typeContract.Properties.Length, ref length);
        foreach (PropertyContract Item in typeContract.Properties)
            WritePropertyContract(stream, Item, ref length);
    }

    private static void WriteInvariant(Stream stream, Invariant invariant, ref int length)
    {
        WriteString(stream, invariant.Condition, ref length);
        WriteString(stream, invariant.Description, ref length);
        WriteConditionSource(stream, invariant.Source, ref length);
    }

    private static void WriteMethodContract(Stream stream, MethodContract methodContract, ref int length)
    {
        WriteString(stream, methodContract.Signature, ref length);
        WriteInheritDoc(stream, methodContract.InheritDoc, ref length);
        WriteMemberContract(stream, methodContract.Contract, ref length);
    }

    private static void WritePropertyContract(Stream stream, PropertyContract propertyContract, ref int length)
    {
        WriteString(stream, propertyContract.Signature, ref length);
        WriteInheritDoc(stream, propertyContract.InheritDoc, ref length);
        WriteAccessorContract(stream, propertyContract.GetterContract, ref length);
        WriteAccessorContract(stream, propertyContract.SetterContract, ref length);
    }

    private static void WriteInheritDoc(Stream stream, FullMemberName? inheritDoc, ref int length)
    {
        if (inheritDoc is FullMemberName InheritDoc)
        {
            WriteInt32(stream, NotNullMarker, ref length);
            WriteFullMemberName(stream, InheritDoc, ref length);
        }
        else
        {
            WriteInt32(stream, NullMarker, ref length);
        }
    }

    private static void WriteAccessorContract(Stream stream, MemberContract? accessorContract, ref int length)
    {
        if (accessorContract is MemberContract AccessorContract)
        {
            WriteInt32(stream, NotNullMarker, ref length);
            WriteMemberContract(stream, AccessorContract, ref length);
        }
        else
        {
            WriteInt32(stream, NullMarker, ref length);
        }
    }

    private static void WriteMemberContract(Stream stream, MemberContract memberContract, ref int length)
    {
        WriteInt32(stream, memberContract.Preconditions.Length, ref length);
        foreach (Precondition Item in memberContract.Preconditions)
            WritePrecondition(stream, Item, ref length);

        WriteInt32(stream, memberContract.Postconditions.Length, ref length);
        foreach (Postcondition Item in memberContract.Postconditions)
            WritePostcondition(stream, Item, ref length);

        WriteInt32(stream, memberContract.Exceptions.Length, ref length);
        foreach (FullTypeName Item in memberContract.Exceptions)
            WriteFullTypeName(stream, Item, ref length);

        WriteThrowBehavior(stream, memberContract.ThrowBehavior, ref length);
    }

    private static void WritePrecondition(Stream stream, Precondition precondition, ref int length)
    {
        WriteString(stream, precondition.Condition, ref length);
        WriteFullTypeName(stream, precondition.Exception, ref length);
        WriteString(stream, precondition.Description, ref length);
        WriteConditionSource(stream, precondition.Source, ref length);
    }

    private static void WritePostcondition(Stream stream, Postcondition postcondition, ref int length)
    {
        WriteString(stream, postcondition.Condition, ref length);
        WriteString(stream, postcondition.Description, ref length);
        WriteConditionSource(stream, postcondition.Source, ref length);
    }

    private static void WriteFullTypeName(Stream stream, FullTypeName fullTypeName, ref int length)
    {
        WriteString(stream, fullTypeName.Namespace, ref length);
        WriteString(stream, fullTypeName.TypeName, ref length);
    }

    private static void WriteFullMemberName(Stream stream, FullMemberName fullMemberName, ref int length)
    {
        WriteString(stream, fullMemberName.Namespace, ref length);
        WriteString(stream, fullMemberName.TypeName, ref length);
        WriteString(stream, fullMemberName.Signature, ref length);
    }

    private static void WriteConditionSource(Stream stream, ConditionSource value, ref int length)
        => WriteInt32(stream, (int)value, ref length);

    private static void WriteThrowBehavior(Stream stream, ThrowBehavior value, ref int length)
        => WriteInt32(stream, (int)value, ref length);

    private static void WriteString(Stream stream, string value, ref int length)
    {
        // Encoding.UTF8 replaces lone surrogates instead of throwing, so that writing always succeeds.
        byte[] Bytes = Encoding.UTF8.GetBytes(value);
        int PaddingLength = GetPaddingLength(Bytes.Length);

        WriteInt32(stream, Bytes.Length, ref length);
        stream.Write(Bytes, 0, Bytes.Length);
        stream.Write(Padding, 0, PaddingLength);
        length += Bytes.Length + PaddingLength;
    }

    private static void WriteInt32(Stream stream, int value, ref int length)
    {
        byte[] Bytes = [Shift(value, 0), Shift(value, 1), Shift(value, 2), Shift(value, 3)];

        stream.Write(Bytes, 0, Bytes.Length);
        length += Bytes.Length;
    }

    // Stryker disable once bitwise : replacing >> with >>> creates an equivalent mutant. The two operators differ only in the bits shifted into the top of a negative value, and the cast to byte keeps only the low 8 bits, which are the same with either operator.
    private static byte Shift(int value, int shift)
        => (byte)(value >> (shift * 8));
}
