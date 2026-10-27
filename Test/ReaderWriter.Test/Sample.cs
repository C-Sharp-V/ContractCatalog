namespace CSharpV.Contracts.Catalog.ReaderWriter.Test;

using System.IO;
using System.Text;
using CSharpV.Models;

internal static class Sample
{
    // A null literal is reported by the analyzers, as dead code or as a null passed to a non-nullable parameter; a null of unknown origin is not.
    public static T CreateNull<T>()
        where T : class
    {
        T[] Holder = new T[1];
        return Holder[0];
    }

    public static byte[] Int32Bytes(int value)
        => [(byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24)];

    public static byte[] StringBytes(string value)
    {
        byte[] Bytes = Encoding.UTF8.GetBytes(value);
        int PaddingLength = (4 - (Bytes.Length % 4)) % 4;

        return [.. Int32Bytes(Bytes.Length), .. Bytes, .. new byte[PaddingLength]];
    }

    // The bytes of an assembly contract up to the signature of its only method, in its only type and namespace.
    public static byte[] MethodPrefixBytes()
        => [.. StringBytes(string.Empty),
            .. StringBytes(string.Empty),
            .. StringBytes(string.Empty),
            .. Int32Bytes(1),
            .. StringBytes("Ns"),
            .. Int32Bytes(1),
            .. StringBytes("Ns.Type"),
            .. Int32Bytes(1),
            .. StringBytes("Method"),];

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
        MethodContract Parse = new("Parse(System.String)",
                                   InheritDoc: null,
                                   [NotNull, NotEmpty],
                                   [NotNegative],
                                   [new FullTypeName("System", "FormatException"), new FullTypeName("System", "OverflowException")],
                                   NoThrow: false);
        MethodContract Inherited = new("ToString", new FullMethodName("System", "Object", "ToString"), [], [], [], NoThrow: true);
        TypeContract IntType = new("System.Int32", [Parse, Inherited]);
        TypeContract SmileType = new("System.Smile😀", []);

        return new AssemblyContract("0123456789ABCDEF",
                                    "System.Runtime",
                                    "10.0.0.0",
                                    [new NamespaceContract("System", [IntType, SmileType]), new NamespaceContract("System.Empty", [])]);
    }
}
