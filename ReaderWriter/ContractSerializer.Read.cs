namespace CSharpV.Contracts.Catalog.ReaderWriter;

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Text;
using CSharpV.Models;

/// <summary>
/// Deserializes assembly contracts from a binary format.
/// </summary>
internal static partial class ContractSerializer
{
    /// <summary>
    /// The encoding used to read strings. It throws on invalid UTF-8 and has no byte order mark.
    /// </summary>
    internal static readonly UTF8Encoding StrictEncoding = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Reads an assembly contract, and all objects it references, from binary data.
    /// </summary>
    /// <param name="data">The data to read, in the format written by <see cref="WriteAssemblyContract"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException"><paramref name="data"/> is too short, contains an invalid value, or contains bytes after the assembly contract.</exception>
    public static AssemblyContract ReadAssemblyContract(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);

        int Position = 0;
        AssemblyContract Result = ReadAssemblyContract(data, ref Position);

        return Position < data.Length
            ? throw new InvalidDataException($"{(data.Length - Position).ToString(CultureInfo.InvariantCulture)} unread trailing byte(s).")
            : Result;
    }

    private static AssemblyContract ReadAssemblyContract(byte[] data, ref int position)
    {
        string Hash = ReadString(data, ref position, nameof(AssemblyContract), nameof(AssemblyContract.Hash));
        string Name = ReadString(data, ref position, nameof(AssemblyContract), nameof(AssemblyContract.Name));
        string Version = ReadString(data, ref position, nameof(AssemblyContract), nameof(AssemblyContract.Version));

        int Count = ReadCount(data, ref position, nameof(AssemblyContract), nameof(AssemblyContract.Namespaces));
        ImmutableArray<NamespaceContract>.Builder NamespaceList = ImmutableArray.CreateBuilder<NamespaceContract>();
        for (int i = 0; i < Count; i++)
            NamespaceList.Add(ReadNamespaceContract(data, ref position));

        return new AssemblyContract(Hash, Name, Version, NamespaceList.ToImmutable());
    }

    private static NamespaceContract ReadNamespaceContract(byte[] data, ref int position)
    {
        string Namespace = ReadString(data, ref position, nameof(NamespaceContract), nameof(NamespaceContract.Namespace));

        int Count = ReadCount(data, ref position, nameof(NamespaceContract), nameof(NamespaceContract.Types));
        ImmutableArray<TypeContract>.Builder TypeList = ImmutableArray.CreateBuilder<TypeContract>();
        for (int i = 0; i < Count; i++)
            TypeList.Add(ReadTypeContract(data, ref position));

        return new NamespaceContract(Namespace, TypeList.ToImmutable());
    }

    private static TypeContract ReadTypeContract(byte[] data, ref int position)
    {
        string Signature = ReadString(data, ref position, nameof(TypeContract), nameof(TypeContract.Signature));

        int InvariantCount = ReadCount(data, ref position, nameof(TypeContract), nameof(TypeContract.Invariants));
        ImmutableArray<Invariant>.Builder InvariantList = ImmutableArray.CreateBuilder<Invariant>();
        for (int i = 0; i < InvariantCount; i++)
            InvariantList.Add(ReadInvariant(data, ref position));

        int MethodCount = ReadCount(data, ref position, nameof(TypeContract), nameof(TypeContract.Methods));
        ImmutableArray<MethodContract>.Builder MethodList = ImmutableArray.CreateBuilder<MethodContract>();
        for (int i = 0; i < MethodCount; i++)
            MethodList.Add(ReadMethodContract(data, ref position));

        int PropertyCount = ReadCount(data, ref position, nameof(TypeContract), nameof(TypeContract.Properties));
        ImmutableArray<PropertyContract>.Builder PropertyList = ImmutableArray.CreateBuilder<PropertyContract>();
        for (int i = 0; i < PropertyCount; i++)
            PropertyList.Add(ReadPropertyContract(data, ref position));

        return new TypeContract(Signature, InvariantList.ToImmutable(), MethodList.ToImmutable(), PropertyList.ToImmutable());
    }

    private static Invariant ReadInvariant(byte[] data, ref int position)
    {
        string Condition = ReadString(data, ref position, nameof(Invariant), nameof(Invariant.Condition));
        string Description = ReadString(data, ref position, nameof(Invariant), nameof(Invariant.Description));
        ConditionSource Source = ReadConditionSource(data, ref position, nameof(Invariant), nameof(Invariant.Source));

        return new Invariant(Condition, Description, Source);
    }

    private static MethodContract ReadMethodContract(byte[] data, ref int position)
    {
        string Signature = ReadString(data, ref position, nameof(MethodContract), nameof(MethodContract.Signature));
        bool HasInheritDoc = ReadHasValue(data, ref position, nameof(MethodContract), nameof(MethodContract.InheritDoc));
        FullMemberName? InheritDoc = HasInheritDoc ? ReadFullMemberName(data, ref position) : null;
        MemberContract Contract = ReadMemberContract(data, ref position);

        return new MethodContract(Signature, InheritDoc, Contract);
    }

    private static PropertyContract ReadPropertyContract(byte[] data, ref int position)
    {
        string Signature = ReadString(data, ref position, nameof(PropertyContract), nameof(PropertyContract.Signature));
        bool HasInheritDoc = ReadHasValue(data, ref position, nameof(PropertyContract), nameof(PropertyContract.InheritDoc));
        FullMemberName? InheritDoc = HasInheritDoc ? ReadFullMemberName(data, ref position) : null;
        bool HasGetterContract = ReadHasValue(data, ref position, nameof(PropertyContract), nameof(PropertyContract.GetterContract));
        MemberContract? GetterContract = HasGetterContract ? ReadMemberContract(data, ref position) : null;
        bool HasSetterContract = ReadHasValue(data, ref position, nameof(PropertyContract), nameof(PropertyContract.SetterContract));
        MemberContract? SetterContract = HasSetterContract ? ReadMemberContract(data, ref position) : null;

        return new PropertyContract(Signature, InheritDoc, GetterContract, SetterContract);
    }

    private static MemberContract ReadMemberContract(byte[] data, ref int position)
    {
        int PreconditionCount = ReadCount(data, ref position, nameof(MemberContract), nameof(MemberContract.Preconditions));
        ImmutableArray<Precondition>.Builder PreconditionList = ImmutableArray.CreateBuilder<Precondition>();
        for (int i = 0; i < PreconditionCount; i++)
            PreconditionList.Add(ReadPrecondition(data, ref position));

        int PostconditionCount = ReadCount(data, ref position, nameof(MemberContract), nameof(MemberContract.Postconditions));
        ImmutableArray<Postcondition>.Builder PostconditionList = ImmutableArray.CreateBuilder<Postcondition>();
        for (int i = 0; i < PostconditionCount; i++)
            PostconditionList.Add(ReadPostcondition(data, ref position));

        int ExceptionCount = ReadCount(data, ref position, nameof(MemberContract), nameof(MemberContract.Exceptions));
        ImmutableArray<FullTypeName>.Builder ExceptionList = ImmutableArray.CreateBuilder<FullTypeName>();
        for (int i = 0; i < ExceptionCount; i++)
            ExceptionList.Add(ReadFullTypeName(data, ref position));

        ThrowBehavior ThrowBehavior = ReadThrowBehavior(data, ref position, nameof(MemberContract), nameof(MemberContract.ThrowBehavior));

        return new MemberContract(PreconditionList.ToImmutable(),
                                  PostconditionList.ToImmutable(),
                                  ExceptionList.ToImmutable(),
                                  ThrowBehavior);
    }

    private static Precondition ReadPrecondition(byte[] data, ref int position)
    {
        string Condition = ReadString(data, ref position, nameof(Precondition), nameof(Precondition.Condition));
        FullTypeName Exception = ReadFullTypeName(data, ref position);
        string Description = ReadString(data, ref position, nameof(Precondition), nameof(Precondition.Description));
        ConditionSource Source = ReadConditionSource(data, ref position, nameof(Precondition), nameof(Precondition.Source));

        return new Precondition(Condition, Exception, Description, Source);
    }

    private static Postcondition ReadPostcondition(byte[] data, ref int position)
    {
        string Condition = ReadString(data, ref position, nameof(Postcondition), nameof(Postcondition.Condition));
        string Description = ReadString(data, ref position, nameof(Postcondition), nameof(Postcondition.Description));
        ConditionSource Source = ReadConditionSource(data, ref position, nameof(Postcondition), nameof(Postcondition.Source));

        return new Postcondition(Condition, Description, Source);
    }

    private static FullTypeName ReadFullTypeName(byte[] data, ref int position)
    {
        string Namespace = ReadString(data, ref position, nameof(FullTypeName), nameof(FullTypeName.Namespace));
        string TypeName = ReadString(data, ref position, nameof(FullTypeName), nameof(FullTypeName.TypeName));

        return new FullTypeName(Namespace, TypeName);
    }

    private static FullMemberName ReadFullMemberName(byte[] data, ref int position)
    {
        string Namespace = ReadString(data, ref position, nameof(FullMemberName), nameof(FullMemberName.Namespace));
        string TypeName = ReadString(data, ref position, nameof(FullMemberName), nameof(FullMemberName.TypeName));
        string Signature = ReadString(data, ref position, nameof(FullMemberName), nameof(FullMemberName.Signature));

        return new FullMemberName(Namespace, TypeName, Signature);
    }

    private static bool ReadHasValue(byte[] data, ref int position, string typeName, string memberName)
    {
        int Value = ReadInt32(data, ref position, typeName, memberName);

        return Value switch
        {
            NullMarker => false,
            NotNullMarker => true,
            _ => throw CreateException(typeName, memberName, "Invalid nullable reference"),
        };
    }

    private static int ReadCount(byte[] data, ref int position, string typeName, string memberName)
    {
        int Count = ReadInt32(data, ref position, typeName, memberName);

        return Count < 0
            ? throw CreateException(typeName, memberName, $"Negative count of items ({Count.ToString(CultureInfo.InvariantCulture)})")
            : Count;
    }

    private static ConditionSource ReadConditionSource(byte[] data, ref int position, string typeName, string memberName)
    {
        int Value = ReadInt32(data, ref position, typeName, memberName);

        return Enum.IsDefined(typeof(ConditionSource), Value)
            ? (ConditionSource)Value
            : throw CreateException(typeName, memberName, $"Invalid enum value '{Value.ToString(CultureInfo.InvariantCulture)}'");
    }

    private static ThrowBehavior ReadThrowBehavior(byte[] data, ref int position, string typeName, string memberName)
    {
        int Value = ReadInt32(data, ref position, typeName, memberName);

        return Enum.IsDefined(typeof(ThrowBehavior), Value)
            ? (ThrowBehavior)Value
            : throw CreateException(typeName, memberName, $"Invalid enum value '{Value.ToString(CultureInfo.InvariantCulture)}'");
    }

    private static string ReadString(byte[] data, ref int position, string typeName, string memberName)
    {
        int Size = ReadInt32(data, ref position, typeName, memberName);

        if (Size < 0)
            throw CreateException(typeName, memberName, $"Negative string size ({Size.ToString(CultureInfo.InvariantCulture)})");

        // The padding written after the string is part of the read, and the sum can exceed int.MaxValue.
        long PaddedSize = (long)Size + GetPaddingLength(Size);

        if (data.Length - position < PaddedSize)
            throw CreateException(typeName, memberName, "Data length exceeded");

        string Value = DecodeString(data, position, Size, typeName, memberName);
        position += (int)PaddedSize;

        return Value;
    }

    private static string DecodeString(byte[] data, int index, int size, string typeName, string memberName)
    {
        try
        {
            return StrictEncoding.GetString(data, index, size);
        }
        catch (DecoderFallbackException args)
        {
            throw CreateException(typeName, memberName, "Invalid string format", args);
        }
    }

    private static int ReadInt32(byte[] data, ref int position, string typeName, string memberName)
    {
        if (data.Length - position < sizeof(int))
            throw CreateException(typeName, memberName, "Data length exceeded");

        int Value = data[position] | (data[position + 1] << 8) | (data[position + 2] << 16) | (data[position + 3] << 24);
        position += sizeof(int);

        return Value;
    }

    private static InvalidDataException CreateException(string typeName, string memberName, string reason, Exception? innerException = null)
        => new($"{typeName}.{memberName}: {reason}.", innerException);
}
