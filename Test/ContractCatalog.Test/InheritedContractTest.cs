namespace CSharpV.Contracts.Catalog.Test;

using System;
using System.Collections.Immutable;
using CSharpV.Models;
using NUnit.Framework;

// The fake assembly is packed from the Contracts directory and embedded in the catalog, so these tests read the real resources.
[TestFixture]
internal class InheritedContractTest
{
    private const string FakeName = "fake0123456789";
    private const string FakeNamespace = "Fake0123456789";

    private static readonly Version FakeVersion = new(1, 0, 0, 0);
    private static readonly FullMemberName InheritedRun = new(FakeNamespace, "Completed", "Run(System.String)");

    [SetUp]
    public void SetUp()
    {
        ContractCatalog.ResourceAssembly = CatalogSetUp.OriginalResourceAssembly;
        ContractCatalog.ResetResourceList();
    }

    [TearDown]
    public void TearDown()
    {
        ContractCatalog.ResourceAssembly = Sample.ResourceAssembly;
        ContractCatalog.ResetResourceList();
        ContractCatalog.ResetLoadedResources();
        Sample.ResourceAssembly.ResetOpenCounts();
    }

    [Test]
    public void TestInheritedMethodContract()
    {
        MemberContract Expected = new([new Precondition("value is not null", new FullTypeName("System", "ArgumentNullException"), "<paramref name=\"value\" /> is <see langword=\"null\" />.", ConditionSource.Declared)],
                                      [new Postcondition("result >= 0", "The result is not negative.", ConditionSource.Declared)],
                                      [new FullTypeName("System", "InvalidOperationException")],
                                      ThrowBehavior.MayThrow);

        bool IsFound = ContractCatalog.TryGetMethodContract(FakeName, FakeVersion, InheritedRun, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(new MethodContract("Run(System.String)", InheritDoc: null, Expected)));
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    [Test]
    public void TestLocalExceptionAdded()
    {
        MemberContract Expected = MemberContract.Empty with { Exceptions = [new FullTypeName("System", "FormatException")] };

        AssertLocalContract("AddException(System.String)", Expected);
    }

    [Test]
    public void TestLocalNoThrow()
        => AssertLocalContract("RemoveExceptions(System.String)", MemberContract.Empty with { ThrowBehavior = ThrowBehavior.NoThrow });

    [Test]
    public void TestLocalPreconditionsReplaced()
    {
        MemberContract Expected = MemberContract.Empty with { Preconditions = [new Precondition("value.Length > 0", new FullTypeName("System", "ArgumentException"), "<paramref name=\"value\" /> is empty.", ConditionSource.Declared)] };

        AssertLocalContract("ReplacePreconditions(System.String)", Expected);
    }

    [Test]
    public void TestLocalPreconditionsRemoved()
    {
        MemberContract Expected = MemberContract.Empty with { Preconditions = [new Precondition("true", new FullTypeName("System", "ArgumentException"), "Erase all inherited preconditions.", ConditionSource.Declared)] };

        AssertLocalContract("RemovePreconditions(System.String)", Expected);
    }

    [Test]
    public void TestLocalPostconditionAdded()
    {
        MemberContract Expected = MemberContract.Empty with { Postconditions = [new Postcondition("result < 100", "The result is less than 100.", ConditionSource.Declared)] };

        AssertLocalContract("AddPostcondition(System.String)", Expected);
    }

    [Test]
    public void TestInheritedPropertyContract()
    {
        MemberContract ExpectedGetter = MemberContract.Empty with { Exceptions = [new FullTypeName("System", "InvalidOperationException")], ThrowBehavior = ThrowBehavior.MayThrow };
        MemberContract ExpectedSetter = new([new Precondition("value >= 0", new FullTypeName("System", "ArgumentOutOfRangeException"), "<paramref name=\"value\" /> is negative.", ConditionSource.Declared)],
                                            [],
                                            [],
                                            ThrowBehavior.NoThrow);

        bool IsFound = ContractCatalog.TryGetPropertyContract(FakeName, FakeVersion, new FullMemberName(FakeNamespace, "Completed", "Value"), out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(new PropertyContract("Value", InheritDoc: null, ExpectedGetter, ExpectedSetter)));
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    [Test]
    public void TestLocalAccessorContracts()
    {
        MemberContract ExpectedSetter = MemberContract.Empty with { Exceptions = [new FullTypeName("System", "InvalidOperationException")], ThrowBehavior = ThrowBehavior.MayThrow };
        PropertyContract Expected = new("Value", new FullMemberName(FakeNamespace, "Completed", "Value"), GetterContract: null, ExpectedSetter);

        bool IsFound = ContractCatalog.TryGetPropertyContract(FakeName, FakeVersion, $"{FakeNamespace}.Completing.Value", out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Expected));
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    // The fake assembly has a second version, with a contract that the first version doesn't have.
    [Test]
    public void TestSecondFakeVersion()
    {
        const string Signature = $"{FakeNamespace}.Versioned.Run";

        Version SecondVersion = new(2, 0, 0, 0);
        MethodContract Expected = new("Run", null, new MemberContract([], [], [], ThrowBehavior.NoThrow));

        bool IsListFound = ContractCatalog.TryGetAssemblyVersionList(FakeName, out ImmutableArray<Version> VersionList);
        bool IsFirstFound = ContractCatalog.TryGetMethodContract(FakeName, FakeVersion, Signature, out _);
        bool IsSecondFound = ContractCatalog.TryGetMethodContract(FakeName, SecondVersion, Signature, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsListFound, Is.True);
        Assert.That(VersionList, Is.EqualTo([FakeVersion, SecondVersion]));
        Assert.That(IsFirstFound, Is.False);
        Assert.That(IsSecondFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Expected));
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    private static void AssertLocalContract(string signature, MemberContract expected)
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(FakeName, FakeVersion, $"{FakeNamespace}.Completing.{signature}", out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(new MethodContract(signature, InheritedRun, expected)));
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }
}
