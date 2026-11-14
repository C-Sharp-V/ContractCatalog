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
    public const string EnumerationName = "Enumeration";
    public const string EmptyName = "empty";
    public const string MismatchedSignature = "Other.Type.Hidden";
    public const string EdgeSignature = "A..Edge";
    public const string OtherMethodSignature = "Ns.Other.Method";
    public const string ParseSignature = "System.Int32.Parse(System.String)";
    public const string ToStringSignature = "System.Int32.ToString";
    public const string NameSignature = "System.Int32.Name";
    public const string ItemSignature = "System.Int32.Item(System.Int32)";
    public const string Int32Signature = "System.Int32";
    public const string MismatchedPropertySignature = "Other.Type.HiddenProperty";
    public const string FirstDuplicateSignature = "Ns.First.Method";
    public const string SecondDuplicateSignature = "Ns.Second.Method";
    public const string RuntimeResourceName = "System.Runtime/10.0.0.0/contracts.bin";
    public const string CorruptResourceName = "Corrupt/1.0.0.0/contracts.bin";
    public const string MissingResourceName = "Missing/1.0.0.0/contracts.bin";
    public const string EnumerationResourceName = "Enumeration/1.0.0.0/contracts.bin";

    public static readonly Version RuntimeVersion = new(10, 0, 0, 0);
    public static readonly Version OtherVersion = new(1, 0, 0, 0);

    public static readonly MethodContract Parse = new("Parse(System.String)",
                                                      InheritDoc: null,
                                                      new MemberContract([new Precondition("s is not null", new FullTypeName("System", "ArgumentNullException"), "La valeur n'est pas nulle, é.", ConditionSource.Declared)],
                                                                         [new Postcondition("result >= int.MinValue", string.Empty, ConditionSource.Inferred)],
                                                                         [new FullTypeName("System", "FormatException")],
                                                                         ThrowBehavior.MayThrow));

    // The local contract completes the inherited one, and the catalog returns it as stored.
    public static readonly MethodContract Inherited = new("ToString",
                                                          new FullMemberName("System", "Object", "ToString"),
                                                          new MemberContract([], [], [new FullTypeName("System", "FormatException")], ThrowBehavior.MayThrow));

    public static readonly PropertyContract Name = new("Name",
                                                       InheritDoc: null,
                                                       new MemberContract([], [new Postcondition("result is not null", string.Empty, ConditionSource.Declared)], [], ThrowBehavior.NoThrow),
                                                       new MemberContract([new Precondition("value is not null", new FullTypeName("System", "ArgumentNullException"), "La valeur est nulle, é.", ConditionSource.Inferred)],
                                                                          [],
                                                                          [new FullTypeName("System", "InvalidOperationException")],
                                                                          ThrowBehavior.MayThrow));

    public static readonly Invariant Positive = new("MaxValue > 0", "La valeur maximale coûte 1 €.", ConditionSource.Declared);

    public static readonly Invariant Ordered = new("MinValue < MaxValue", string.Empty, ConditionSource.Manual);

    public static readonly PropertyContract Item = new("Item(System.Int32)", new FullMemberName("System", "Object", "Item(System.Int32)"), MemberContract.Empty, SetterContract: null);

    public static readonly TestResourceAssembly ResourceAssembly = CreateResourceAssembly();

    // An assembly with a single resource, unknown to ResourceAssembly, to check that the list of resources can be read again.
    public static readonly TestResourceAssembly OtherResourceAssembly = CreateOtherResourceAssembly();

    public static T CreateNull<T>()
        where T : class
        => null!;

    private static TestResourceAssembly CreateResourceAssembly()
    {
        byte[] Runtime10 = Serialize(CreateRuntimeContract("10.0.0.0"));
        byte[] Runtime9 = Serialize(CreateRuntimeContract("9.0.0.0"));
        byte[] Runtime8 = Serialize(CreateRuntimeContract("8.0.0.0"));
        byte[] FirstDuplicate = Serialize(CreateSingleMethodContract(DuplicateName, "Ns.First"));
        byte[] SecondDuplicate = Serialize(CreateSingleMethodContract("DUPLICATE", "Ns.Second"));
        byte[] Ignored = Serialize(CreateSingleMethodContract(IgnoredName, "Ns.Ignored"));
        byte[] Enumeration = Serialize(CreateEnumerationContract());
        byte[] Empty = Serialize(AssemblyContract.Empty with { Name = EmptyName, Version = "1.0.0.0" });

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
            (EnumerationResourceName, () => new MemoryStream(Enumeration)),
            ("empty/1.0.0.0/contracts.bin", () => new MemoryStream(Empty)),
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
        => new(string.Empty, RuntimeName, version, [new NamespaceContract("System", [new TypeContract(Int32Signature, [Positive, Ordered], [Parse, Inherited], [Name, Item])])]);

    private static AssemblyContract CreateSingleMethodContract(string assemblyName, string typeSignature)
    {
        MethodContract Method = new("Method", InheritDoc: null, MemberContract.Empty with { ThrowBehavior = ThrowBehavior.NoThrow });
        return new AssemblyContract(string.Empty, assemblyName, "1.0.0.0", [new NamespaceContract("Ns", [new TypeContract(typeSignature, [], [Method], [])])]);
    }

    // Namespaces and types are listed out of order and more than once, so that the lists must be sorted and merged.
    // The type signatures 'Other.Type' and 'A.' are not in their namespace 'A', and are left out of the namespace table.
    // Zeta.Gamma has only properties. Other.Type is the only type with an invariant.
    private static AssemblyContract CreateEnumerationContract()
    {
        NamespaceContract[] NamespaceList =
        [
            new("Zeta", [new TypeContract("Zeta.Beta", [], [CreateMethod("Second"), CreateMethod("First")], [CreateProperty("Size")]), new TypeContract("Zeta.alpha", [], [], [])]),
            new("A.B", [new TypeContract("A.B.C", [], [CreateMethod("FromAB")], [])]),
            new("A", [new TypeContract("A.B.C", [], [CreateMethod("FromA")], [CreateProperty("PropertyFromA")]), new TypeContract("Other.Type", [Positive], [CreateMethod("Hidden")], [CreateProperty("HiddenProperty")]), new TypeContract("A.", [], [CreateMethod("Edge")], [])]),
            new("Zeta", [new TypeContract("Zeta.Beta", [], [CreateMethod("First"), CreateMethod("Third")], [CreateProperty("Count"), CreateProperty("Size")]), new TypeContract("Zeta.Alpha", [], [], []), new TypeContract("Zeta.Gamma", [], [], [CreateProperty("Item(System.Int32)")])]),
            new("Empty.Ns", []),
        ];

        return new AssemblyContract(string.Empty, EnumerationName, "1.0.0.0", [.. NamespaceList]);
    }

    private static MethodContract CreateMethod(string signature)
        => new(signature, InheritDoc: null, MemberContract.Empty with { ThrowBehavior = ThrowBehavior.NoThrow });

    private static PropertyContract CreateProperty(string signature)
        => new(signature, InheritDoc: null, MemberContract.Empty with { ThrowBehavior = ThrowBehavior.NoThrow }, SetterContract: null);

    private static byte[] Serialize(AssemblyContract contract)
    {
        using MemoryStream Output = new();
        ContractSerializer.WriteAssemblyContract(Output, contract, out _);
        return Output.ToArray();
    }
}
