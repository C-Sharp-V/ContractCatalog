namespace CSharpV.Contracts.Catalog.ReaderWriter.Test;

using System.IO;
using System.Text;
using CSharpV.Models;

internal static class Sample
{
    public static T CreateNull<T>()
        where T : class
        => null!;

    public static byte[] Int32Bytes(int value)
        => [(byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24)];

    public static byte[] StringBytes(string value)
    {
        byte[] Bytes = Encoding.UTF8.GetBytes(value);
        int PaddingLength = (4 - (Bytes.Length % 4)) % 4;

        return [.. Int32Bytes(Bytes.Length), .. Bytes, .. new byte[PaddingLength]];
    }

    // The bytes of an assembly contract up to the signature of its only type, in its only namespace.
    public static byte[] TypePrefixBytes()
        => [.. StringBytes(string.Empty),
            .. StringBytes(string.Empty),
            .. StringBytes(string.Empty),
            .. Int32Bytes(1),
            .. StringBytes("Ns"),
            .. Int32Bytes(1),
            .. StringBytes("Ns.Type"),];

    // The bytes of an assembly contract up to the signature of its only method, in its only type and namespace, which has no invariant.
    public static byte[] MethodPrefixBytes()
        => [.. TypePrefixBytes(),
            .. Int32Bytes(0),
            .. Int32Bytes(1),
            .. StringBytes("Method"),];

    // The bytes of an assembly contract up to the signature of its only property, in its only type and namespace, which has no invariant and no method.
    public static byte[] PropertyPrefixBytes()
        => [.. TypePrefixBytes(),
            .. Int32Bytes(0),
            .. Int32Bytes(0),
            .. Int32Bytes(1),
            .. StringBytes("Property"),];

    public static byte[] Write(AssemblyContract assemblyContract, out int length)
    {
        using MemoryStream Output = new();
        ContractSerializer.WriteAssemblyContract(Output, assemblyContract, out length);
        return Output.ToArray();
    }

    public static AssemblyContract CreateAssemblyContract()
    {
        Precondition NotNull = new("value is not null", new FullTypeName("System", "ArgumentNullException"), "La valeur n'est pas nulle, é.", ConditionSource.Declared);
        Precondition NotEmpty = new("value.Length > 0", new FullTypeName("System", "ArgumentException"), string.Empty, ConditionSource.Inferred);
        Postcondition NotNegative = new("result >= 0", "Le résultat coûte 0 €.", ConditionSource.Manual);
        MemberContract ParseContract = new([NotNull, NotEmpty],
                                           [NotNegative],
                                           [new FullTypeName("System", "FormatException"), new FullTypeName("System", "OverflowException")],
                                           ThrowBehavior.MayThrow);
        MethodContract Parse = new("Parse(System.String)", InheritDoc: null, ParseContract);
        MethodContract Inherited = new("ToString", new FullMemberName("System", "Object", "ToString"), MemberContract.Empty with { ThrowBehavior = ThrowBehavior.NoThrow });
        PropertyContract Indexer = new("Item(System.Int32)", InheritDoc: null, new MemberContract([NotNull], [], [], ThrowBehavior.NoThrow), SetterContract: null);
        PropertyContract Name = new("Name", new FullMemberName("System", "Object", "Name"), GetterContract: null, MemberContract.Empty);
        Invariant Positive = new("MaxValue > 0", "La valeur maximale coûte 1 €.", ConditionSource.Declared);
        Invariant Ordered = new("MinValue < MaxValue", string.Empty, ConditionSource.Inferred);
        TypeContract IntType = new("System.Int32", [Positive, Ordered], [Parse, Inherited], [Indexer, Name]);
        TypeContract SmileType = new("System.Smile😀", [], [], []);

        return new AssemblyContract("0123456789ABCDEF",
                                    "System.Runtime",
                                    "10.0.0.0",
                                    [new NamespaceContract("System", [IntType, SmileType]), new NamespaceContract("System.Empty", [])]);
    }
}
