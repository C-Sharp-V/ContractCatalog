namespace CSharpV.Contracts.Catalog.Test;

using System;
using System.Collections.Generic;
using System.IO;
using CSharpV.Contracts.Catalog.ReaderWriter;
using CSharpV.Models;

internal static class Sample
{
    public const string RuntimeName = "System.Runtime";
    public const string DuplicateName = "Duplicate";
    public const string CorruptName = "Corrupt";
    public const string UnreadableName = "Unreadable";
    public const string MissingName = "Missing";
    public const string IgnoredName = "Ignored";
    public const string OtherName = "Other";
    public const string OtherMethodSignature = "Ns.Other.Method";
    public const string ParseSignature = "System.Int32.Parse(System.String)";
    public const string ToStringSignature = "System.Int32.ToString";
    public const string FirstDuplicateSignature = "Ns.First.Method";
    public const string SecondDuplicateSignature = "Ns.Second.Method";
    public const string RuntimeResourceName = "System.Runtime/10.0.0.0/contracts.bin";
    public const string CorruptResourceName = "Corrupt/1.0.0.0/contracts.bin";
    public const string MissingResourceName = "Missing/1.0.0.0/contracts.bin";

    public static readonly Version RuntimeVersion = new(10, 0, 0, 0);
    public static readonly Version OtherVersion = new(1, 0, 0, 0);

    public static readonly MethodContract Parse = new("Parse(System.String)",
                                                      InheritDoc: null,
                                                      [new Precondition("s is not null", new FullTypeName("System", "ArgumentNullException"), "La valeur n'est pas nulle, é.", ConditionSource.Declared)],
                                                      [new Postcondition("result >= int.MinValue", string.Empty, ConditionSource.Inferred)],
                                                      [new FullTypeName("System", "FormatException")],
                                                      NoThrow: false);

    public static readonly MethodContract Inherited = new("ToString", new FullMethodName("System", "Object", "ToString"), [], [], [], NoThrow: false);

    public static readonly TestResourceAssembly ResourceAssembly = CreateResourceAssembly();

    // An assembly with a single resource, unknown to ResourceAssembly, to check that the list of resources can be read again.
    public static readonly TestResourceAssembly OtherResourceAssembly = CreateOtherResourceAssembly();

    // A null literal is reported by the analyzers, as dead code or as a null passed to a non-nullable parameter; a null of unknown origin is not.
    public static T CreateNull<T>()
        where T : class
    {
        T[] Holder = new T[1];
        return Holder[0];
    }

    private static TestResourceAssembly CreateResourceAssembly()
    {
        byte[] Runtime10 = Serialize(CreateRuntimeContract("10.0.0.0"));
        byte[] Runtime9 = Serialize(CreateRuntimeContract("9.0.0.0"));
        byte[] Runtime8 = Serialize(CreateRuntimeContract("8.0.0.0"));
        byte[] FirstDuplicate = Serialize(CreateSingleMethodContract(DuplicateName, "Ns.First"));
        byte[] SecondDuplicate = Serialize(CreateSingleMethodContract("DUPLICATE", "Ns.Second"));
        byte[] Ignored = Serialize(CreateSingleMethodContract(IgnoredName, "Ns.Ignored"));

        List<(string Name, Func<Stream?> Open)> ResourceList =
        [
            (RuntimeResourceName, () => new MemoryStream(Runtime10)),
            ("System.Runtime\\8.0.0.0\\contracts.bin", () => new MemoryStream(Runtime8)),
            ("System.Runtime/9.0.0.0/contracts.bin", () => new MemoryStream(Runtime9)),
            ("Duplicate/1.0.0.0/contracts.bin", () => new MemoryStream(FirstDuplicate)),
            ("DUPLICATE/1.0.0.0/contracts.bin", () => new MemoryStream(SecondDuplicate)),
            (CorruptResourceName, () => new MemoryStream([1, 2, 3])),
            ("Unreadable/1.0.0.0/contracts.bin", OpenDisposedStream),
            (MissingResourceName, () => null),
            ("Readme.txt", () => new MemoryStream(Ignored)),
            ("Ignored/contracts.bin", () => new MemoryStream(Ignored)),
            ("Ignored/1.0.0.0/Contracts.bin", () => new MemoryStream(Ignored)),
            ("Ignored/1.0.0.0/other.bin", () => new MemoryStream(Ignored)),
            ("Ignored/1.0.0.0/extra/contracts.bin", () => new MemoryStream(Ignored)),
            ("Ignored/latest/contracts.bin", () => new MemoryStream(Ignored)),
            ("Ignored/1.0/contracts.bin", () => new MemoryStream(Ignored)),
            ("Ignored/1.0.0/contracts.bin", () => new MemoryStream(Ignored)),
            ("/1.0.0.0/contracts.bin", () => new MemoryStream(Ignored)),
        ];

        return new TestResourceAssembly(ResourceList);
    }

    private static TestResourceAssembly CreateOtherResourceAssembly()
    {
        byte[] Other = Serialize(CreateSingleMethodContract(OtherName, "Ns.Other"));

        return new TestResourceAssembly([("Other/1.0.0.0/contracts.bin", () => new MemoryStream(Other))]);
    }

    // Reading a disposed stream throws, as an I/O error would.
    private static MemoryStream OpenDisposedStream()
    {
        MemoryStream Disposed = new();
        Disposed.Dispose();
        return Disposed;
    }

    private static AssemblyContract CreateRuntimeContract(string version)
        => new(string.Empty, RuntimeName, version, [new NamespaceContract("System", [new TypeContract("System.Int32", [Parse, Inherited])])]);

    private static AssemblyContract CreateSingleMethodContract(string assemblyName, string typeSignature)
    {
        MethodContract Method = new("Method", InheritDoc: null, [], [], [], NoThrow: true);
        return new AssemblyContract(string.Empty, assemblyName, "1.0.0.0", [new NamespaceContract("Ns", [new TypeContract(typeSignature, [Method])])]);
    }

    private static byte[] Serialize(AssemblyContract contract)
    {
        using MemoryStream Output = new();
        ContractSerializer.WriteAssemblyContract(Output, contract, out _);
        return Output.ToArray();
    }
}
