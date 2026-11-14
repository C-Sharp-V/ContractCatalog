namespace CSharpV.Contracts.Catalog.ReaderWriter.Test;

using System;
using System.IO;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal class ContractSerializerTest
{
    [Test]
    public void TestRoundTrip()
    {
        AssemblyContract Contract = Sample.CreateAssemblyContract();
        byte[] Data = Sample.Write(Contract, out int Length);
        AssemblyContract Result = ContractSerializer.ReadAssemblyContract(Data);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result, Is.EqualTo(Contract));
        Assert.That(Length, Is.EqualTo(Data.Length));
    }

    [Test]
    public void TestWriteEmpty()
    {
        byte[] Expected = new byte[16];

        byte[] Data = Sample.Write(AssemblyContract.Empty, out int Length);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Data, Is.EqualTo(Expected));
        Assert.That(Length, Is.EqualTo(Expected.Length));
    }

    [TestCase("", 16)]
    [TestCase("a", 20)]
    [TestCase("ab", 20)]
    [TestCase("abc", 20)]
    [TestCase("abcd", 20)]
    [TestCase("abcde", 24)]
    [TestCase("é", 20)]
    [TestCase("€", 20)]
    [TestCase("😀", 20)]
    [TestCase("😀a", 24)]
    public void TestWritePadding(string hash, int expectedLength)
    {
        AssemblyContract Contract = AssemblyContract.Empty with { Hash = hash };
        byte[] Expected = [.. Sample.StringBytes(hash), .. new byte[12]];

        byte[] Data = Sample.Write(Contract, out int Length);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Data, Is.EqualTo(Expected));
        Assert.That(Data, Has.Length.EqualTo(expectedLength));
        Assert.That(Length, Is.EqualTo(expectedLength));
    }

    [Test]
    public void TestWriteMemberOrder()
    {
        Precondition NotNull = new("c1", new FullTypeName("E1", "T1"), "d1", ConditionSource.Inferred);
        Postcondition NotNegative = new("c2", "d2", ConditionSource.Declared);
        MethodContract Method = new("Method", new FullMemberName("I1", "I2", "I3"), new MemberContract([NotNull], [NotNegative], [new FullTypeName("E2", "T2")], ThrowBehavior.MayThrow));
        Invariant Bounded = new("c0", "d0", ConditionSource.Inferred);
        AssemblyContract Contract = new("H", "N", "V", [new NamespaceContract("Ns", [new TypeContract("Ns.Type", [Bounded], [Method], [])])]);
        byte[] Expected = [.. Sample.StringBytes("H"),
                           .. Sample.StringBytes("N"),
                           .. Sample.StringBytes("V"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("Ns"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("Ns.Type"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("c0"),
                           .. Sample.StringBytes("d0"),
                           .. Sample.Int32Bytes(2),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("Method"),
                           0xFF, 0xFF, 0xFF, 0xFF,
                           .. Sample.StringBytes("I1"),
                           .. Sample.StringBytes("I2"),
                           .. Sample.StringBytes("I3"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("c1"),
                           .. Sample.StringBytes("E1"),
                           .. Sample.StringBytes("T1"),
                           .. Sample.StringBytes("d1"),
                           .. Sample.Int32Bytes(2),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("c2"),
                           .. Sample.StringBytes("d2"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("E2"),
                           .. Sample.StringBytes("T2"),
                           .. Sample.Int32Bytes(2),
                           .. Sample.Int32Bytes(0),];

        byte[] Data = Sample.Write(Contract, out int Length);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Data, Is.EqualTo(Expected));
        Assert.That(Length, Is.EqualTo(Expected.Length));
    }

    [Test]
    public void TestWritePropertyMemberOrder()
    {
        Precondition NotNull = new("c1", new FullTypeName("E1", "T1"), "d1", ConditionSource.Inferred);
        Postcondition NotNegative = new("c2", "d2", ConditionSource.Declared);
        MemberContract Getter = new([NotNull], [], [], ThrowBehavior.NoThrow);
        MemberContract Setter = new([], [NotNegative], [new FullTypeName("E2", "T2")], ThrowBehavior.MayThrow);
        PropertyContract Property = new("Property", new FullMemberName("I1", "I2", "I3"), Getter, Setter);
        AssemblyContract Contract = new("H", "N", "V", [new NamespaceContract("Ns", [new TypeContract("Ns.Type", [], [], [Property])])]);
        byte[] Expected = [.. Sample.StringBytes("H"),
                           .. Sample.StringBytes("N"),
                           .. Sample.StringBytes("V"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("Ns"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("Ns.Type"),
                           .. Sample.Int32Bytes(0),
                           .. Sample.Int32Bytes(0),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("Property"),
                           0xFF, 0xFF, 0xFF, 0xFF,
                           .. Sample.StringBytes("I1"),
                           .. Sample.StringBytes("I2"),
                           .. Sample.StringBytes("I3"),
                           0xFF, 0xFF, 0xFF, 0xFF,
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("c1"),
                           .. Sample.StringBytes("E1"),
                           .. Sample.StringBytes("T1"),
                           .. Sample.StringBytes("d1"),
                           .. Sample.Int32Bytes(2),
                           .. Sample.Int32Bytes(0),
                           .. Sample.Int32Bytes(0),
                           .. Sample.Int32Bytes(1),
                           0xFF, 0xFF, 0xFF, 0xFF,
                           .. Sample.Int32Bytes(0),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("c2"),
                           .. Sample.StringBytes("d2"),
                           .. Sample.Int32Bytes(1),
                           .. Sample.Int32Bytes(1),
                           .. Sample.StringBytes("E2"),
                           .. Sample.StringBytes("T2"),
                           .. Sample.Int32Bytes(2),];

        byte[] Data = Sample.Write(Contract, out int Length);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Data, Is.EqualTo(Expected));
        Assert.That(Length, Is.EqualTo(Expected.Length));
    }

    [Test]
    public void TestWriteNullInheritDoc()
    {
        MethodContract Method = new("Method", InheritDoc: null, MemberContract.Empty);
        AssemblyContract Contract = new(string.Empty, string.Empty, string.Empty, [new NamespaceContract("Ns", [new TypeContract("Ns.Type", [], [Method], [])])]);
        byte[] Expected = [.. Sample.MethodPrefixBytes(), .. new byte[24]];

        byte[] Data = Sample.Write(Contract, out _);

        Assert.That(Data, Is.EqualTo(Expected));
    }

    [Test]
    public void TestWriteNullPropertyMembers()
    {
        PropertyContract Property = new("Property", InheritDoc: null, GetterContract: null, SetterContract: null);
        AssemblyContract Contract = new(string.Empty, string.Empty, string.Empty, [new NamespaceContract("Ns", [new TypeContract("Ns.Type", [], [], [Property])])]);
        byte[] Expected = [.. Sample.PropertyPrefixBytes(), .. new byte[12]];

        byte[] Data = Sample.Write(Contract, out _);
        AssemblyContract Result = ContractSerializer.ReadAssemblyContract(Data);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Data, Is.EqualTo(Expected));
        Assert.That(Result, Is.EqualTo(Contract));
    }

    [Test]
    public void TestWriteLoneSurrogate()
    {
        AssemblyContract Contract = AssemblyContract.Empty with { Hash = "\uD800" };

        byte[] Data = Sample.Write(Contract, out _);
        AssemblyContract Result = ContractSerializer.ReadAssemblyContract(Data);

        Assert.That(Result.Hash, Is.EqualTo("�"));
    }

    [Test]
    public void TestWriteNullArguments()
    {
        using Stream NullStream = Sample.CreateNull<Stream>();
        AssemblyContract NullContract = Sample.CreateNull<AssemblyContract>();
        using MemoryStream Output = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractSerializer.WriteAssemblyContract(NullStream, AssemblyContract.Empty, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("stream"));
        Assert.That(() => ContractSerializer.WriteAssemblyContract(Output, NullContract, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyContract"));
    }

    [Test]
    public void TestReadNull()
    {
        byte[] NullData = Sample.CreateNull<byte[]>();

        Assert.That(() => ContractSerializer.ReadAssemblyContract(NullData),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("data"));
    }

    [Test]
    public void TestReadIgnoresPaddingContent()
    {
        const string Hash = "a";

        byte[] Data = [.. Sample.Int32Bytes(1), (byte)Hash[0], 9, 9, 9, .. new byte[12]];

        AssemblyContract Result = ContractSerializer.ReadAssemblyContract(Data);

        Assert.That(Result, Is.EqualTo(AssemblyContract.Empty with { Hash = Hash }));
    }

    [Test]
    public void TestStrictEncodingHasNoByteOrderMark()
        => Assert.That(ContractSerializer.StrictEncoding.GetPreamble(), Is.Empty);

    [Test]
    public void TestReadEmptyData()
        => AssertReadThrows([], "AssemblyContract.Hash: Data length exceeded.");

    [Test]
    public void TestReadTruncatedInt32()
        => AssertReadThrows([0, 0], "AssemblyContract.Hash: Data length exceeded.");

    [Test]
    public void TestReadNegativeStringSize()
        => AssertReadThrows(Sample.Int32Bytes(-1), "AssemblyContract.Hash: Negative string size (-1).");

    [Test]
    public void TestReadTruncatedString()
        => AssertReadThrows([.. Sample.Int32Bytes(5), (byte)'a'], "AssemblyContract.Hash: Data length exceeded.");

    [Test]
    public void TestReadMissingPadding()
        => AssertReadThrows([.. Sample.Int32Bytes(1), (byte)'a'], "AssemblyContract.Hash: Data length exceeded.");

    [Test]
    public void TestReadHugeStringSize()
        => AssertReadThrows([.. Sample.Int32Bytes(int.MaxValue), 0, 0, 0, 0], "AssemblyContract.Hash: Data length exceeded.");

    [Test]
    public void TestReadInvalidString()
        => AssertReadThrows([.. Sample.Int32Bytes(1), 0xFF, 0, 0, 0], "AssemblyContract.Hash: Invalid string format.");

    [Test]
    public void TestReadNegativeCount()
    {
        byte[] Data = [.. new byte[12], .. Sample.Int32Bytes(-1)];

        AssertReadThrows(Data, "AssemblyContract.Namespaces: Negative count of items (-1).");
    }

    [Test]
    public void TestReadCountExceedsData()
    {
        byte[] Data = [.. new byte[12], .. Sample.Int32Bytes(2), .. Sample.StringBytes("Ns"), .. Sample.Int32Bytes(0)];

        AssertReadThrows(Data, "NamespaceContract.Namespace: Data length exceeded.");
    }

    [TestCase(1)]
    [TestCase(-2)]
    public void TestReadInvalidNullableReference(int marker)
    {
        byte[] Data = [.. Sample.MethodPrefixBytes(), .. Sample.Int32Bytes(marker), .. new byte[16]];

        AssertReadThrows(Data, "MethodContract.InheritDoc: Invalid nullable reference.");
    }

    [TestCase(0, "PropertyContract.InheritDoc: Invalid nullable reference.")]
    [TestCase(1, "PropertyContract.GetterContract: Invalid nullable reference.")]
    [TestCase(2, "PropertyContract.SetterContract: Invalid nullable reference.")]
    public void TestReadInvalidPropertyNullableReference(int index, string expectedMessage)
    {
        byte[] Data = [.. Sample.PropertyPrefixBytes(), .. new byte[index * 4], .. Sample.Int32Bytes(1), .. new byte[8]];

        AssertReadThrows(Data, expectedMessage);
    }

    [Test]
    public void TestReadNegativeInvariantCount()
    {
        byte[] Data = [.. Sample.TypePrefixBytes(), .. Sample.Int32Bytes(-1)];

        AssertReadThrows(Data, "TypeContract.Invariants: Negative count of items (-1).");
    }

    [TestCase(3, "Invariant.Source: Invalid enum value '3'.")]
    [TestCase(-1, "Invariant.Source: Invalid enum value '-1'.")]
    public void TestReadInvalidInvariantSource(int value, string expectedMessage)
    {
        byte[] Data = [.. Sample.TypePrefixBytes(),
                       .. Sample.Int32Bytes(1),
                       .. Sample.StringBytes("c"),
                       .. Sample.StringBytes("d"),
                       .. Sample.Int32Bytes(value),
                       .. new byte[8],];

        AssertReadThrows(Data, expectedMessage);
    }

    [Test]
    public void TestReadNegativePropertyCount()
    {
        byte[] Data = [.. Sample.MethodPrefixBytes(), .. new byte[20], .. Sample.Int32Bytes(-1)];

        AssertReadThrows(Data, "TypeContract.Properties: Negative count of items (-1).");
    }

    [TestCase(3, "MemberContract.ThrowBehavior: Invalid enum value '3'.")]
    [TestCase(-1, "MemberContract.ThrowBehavior: Invalid enum value '-1'.")]
    public void TestReadInvalidThrowBehavior(int value, string expectedMessage)
    {
        byte[] Data = [.. Sample.MethodPrefixBytes(), .. new byte[16], .. Sample.Int32Bytes(value)];

        AssertReadThrows(Data, expectedMessage);
    }

    [TestCase(3, "Precondition.Source: Invalid enum value '3'.")]
    [TestCase(-1, "Precondition.Source: Invalid enum value '-1'.")]
    public void TestReadInvalidPreconditionSource(int value, string expectedMessage)
    {
        byte[] Data = [.. Sample.MethodPrefixBytes(),
                       .. Sample.Int32Bytes(0),
                       .. Sample.Int32Bytes(1),
                       .. Sample.StringBytes("c"),
                       .. Sample.StringBytes("System"),
                       .. Sample.StringBytes("ArgumentException"),
                       .. Sample.StringBytes("d"),
                       .. Sample.Int32Bytes(value),
                       .. new byte[12],];

        AssertReadThrows(Data, expectedMessage);
    }

    [TestCase(3, "Postcondition.Source: Invalid enum value '3'.")]
    [TestCase(-1, "Postcondition.Source: Invalid enum value '-1'.")]
    public void TestReadInvalidPostconditionSource(int value, string expectedMessage)
    {
        byte[] Data = [.. Sample.MethodPrefixBytes(),
                       .. Sample.Int32Bytes(0),
                       .. Sample.Int32Bytes(0),
                       .. Sample.Int32Bytes(1),
                       .. Sample.StringBytes("c"),
                       .. Sample.StringBytes("d"),
                       .. Sample.Int32Bytes(value),
                       .. new byte[8],];

        AssertReadThrows(Data, expectedMessage);
    }

    [TestCase(1, "1 unread trailing byte(s).")]
    [TestCase(5, "5 unread trailing byte(s).")]
    public void TestReadTrailingBytes(int count, string expectedMessage)
    {
        byte[] Data = [.. new byte[16], .. new byte[count]];

        AssertReadThrows(Data, expectedMessage);
    }

    private static void AssertReadThrows(byte[] data, string expectedMessage)
        => Assert.That(() => ContractSerializer.ReadAssemblyContract(data),
                       Throws.TypeOf<InvalidDataException>().With.Message.EqualTo(expectedMessage));
}
