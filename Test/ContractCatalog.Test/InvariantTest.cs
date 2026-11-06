namespace CSharpV.Contracts.Catalog.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal class InvariantTest
{
    [SetUp]
    public void SetUp()
        => ContractCatalog.ResetResourceList();

    [TearDown]
    public void TearDown()
    {
        ContractCatalog.ResourceAssembly = Sample.ResourceAssembly;
        ContractCatalog.ResetResourceList();
        ContractCatalog.ResetLoadedResources();
        Sample.ResourceAssembly.ResetOpenCounts();
    }

    [TestCase(Sample.RuntimeName, 10)]
    [TestCase(Sample.RuntimeName, 9)]
    [TestCase(Sample.RuntimeName, 8)]
    [TestCase("system.runtime", 10)]
    public void TestTypeInvariants(string assemblyName, int major)
    {
        bool IsFound = ContractCatalog.TryGetTypeInvariants(assemblyName, new Version(major, 0, 0, 0), Sample.Int32Signature, out ImmutableArray<Invariant> InvariantList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(InvariantList, Is.EqualTo([Sample.Positive, Sample.Ordered]));
    }

    [TestCase("Zeta.Alpha")]
    [TestCase("Zeta.Gamma")]
    [TestCase("A.B.C")]
    public void TestTypeWithoutInvariant(string fullTypeSignature)
    {
        bool IsFound = ContractCatalog.TryGetTypeInvariants(Sample.EnumerationName, Sample.OtherVersion, fullTypeSignature, out ImmutableArray<Invariant> InvariantList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(InvariantList.IsDefault, Is.False);
        Assert.That(InvariantList, Is.Empty);
    }

    [TestCase("System.Int64")]
    [TestCase("system.Int32")]
    [TestCase("T:System.Int32")]
    [TestCase("Int32")]
    [TestCase("System")]
    [TestCase(Sample.ParseSignature)]
    [TestCase(Sample.NameSignature)]
    public void TestTypeInvariantsUnknownSignature(string fullTypeSignature)
    {
        bool IsFound = ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, fullTypeSignature, out ImmutableArray<Invariant> InvariantList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(InvariantList.IsDefault, Is.False);
        Assert.That(InvariantList, Is.Empty);
        Assert.That(ContractCatalog.LastException, Is.Null);
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    [TestCase(Sample.RuntimeName, 7)]
    [TestCase("Unknown", 10)]
    [TestCase(Sample.CorruptName, 1)]
    public void TestTypeInvariantsUnknownAssembly(string assemblyName, int major)
    {
        Version Version = new(major, 0, 0, 0);

        bool IsFirstFound = ContractCatalog.TryGetTypeInvariants(assemblyName, Version, Sample.Int32Signature, out ImmutableArray<Invariant> FirstList);
        bool IsSecondFound = ContractCatalog.TryGetTypeInvariants(assemblyName, Version, Sample.Int32Signature, out ImmutableArray<Invariant> SecondList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstFound, Is.False);
        Assert.That(FirstList.IsDefault, Is.False);
        Assert.That(FirstList, Is.Empty);
        Assert.That(IsSecondFound, Is.False);
        Assert.That(SecondList.IsDefault, Is.False);
        Assert.That(SecondList, Is.Empty);
    }

    [Test]
    public void TestTypeNotInNamespaceKeepsInvariants()
    {
        bool IsFound = ContractCatalog.TryGetTypeInvariants(Sample.EnumerationName, Sample.OtherVersion, "Other.Type", out ImmutableArray<Invariant> InvariantList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(InvariantList, Is.EqualTo([Sample.Positive]));
    }

    [Test]
    public void TestListedTypesHaveInvariants()
    {
        List<string> FoundList = [];
        List<string> NotFoundList = [];

        _ = ContractCatalog.TryGetNamespaceList(Sample.EnumerationName, Sample.OtherVersion, out ImmutableArray<string> NamespaceList);

        foreach (string Namespace in NamespaceList)
        {
            _ = ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, Sample.OtherVersion, Namespace, out ImmutableArray<string> TypeNameList);

            foreach (string TypeName in TypeNameList)
            {
                string FullTypeSignature = $"{Namespace}.{TypeName}";
                List<string> Target = ContractCatalog.TryGetTypeInvariants(Sample.EnumerationName, Sample.OtherVersion, FullTypeSignature, out _) ? FoundList : NotFoundList;
                Target.Add(FullTypeSignature);
            }
        }

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(FoundList, Has.Count.EqualTo(6));
        Assert.That(NotFoundList, Is.Empty);
    }

    [Test]
    public void TestResourceLoadedOnceForInvariantsAndMembers()
    {
        bool IsMethodFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out _);
        bool IsFirstFound = ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, Sample.Int32Signature, out ImmutableArray<Invariant> FirstList);
        bool IsSecondFound = ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, Sample.Int32Signature, out ImmutableArray<Invariant> SecondList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsMethodFound && IsFirstFound && IsSecondFound, Is.True);
        Assert.That(SecondList, Is.EqualTo(FirstList));
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.RuntimeResourceName), Is.EqualTo(1));
    }

    [Test]
    public void TestTypeInvariantsInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(10, 0);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(NullString, Sample.RuntimeVersion, Sample.Int32Signature, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(string.Empty, Sample.RuntimeVersion, Sample.Int32Signature, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, NullVersion, Sample.Int32Signature, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, InvalidVersion, Sample.Int32Signature, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, NullString, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("fullTypeSignature"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, string.Empty, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The full type signature is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("fullTypeSignature"));
    }

    [Test]
    public void TestTypeInvariantsByFullName()
    {
        bool IsFound = ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, new FullTypeName("System", "Int32"), out ImmutableArray<Invariant> InvariantList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(InvariantList, Is.EqualTo([Sample.Positive, Sample.Ordered]));
    }

    [TestCase("System", "Int64")]
    [TestCase("Other", "Int32")]
    public void TestTypeInvariantsByFullNameUnknown(string namespaceQualifiedName, string typeName)
    {
        bool IsFound = ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, new FullTypeName(namespaceQualifiedName, typeName), out ImmutableArray<Invariant> InvariantList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(InvariantList.IsDefault, Is.False);
        Assert.That(InvariantList, Is.Empty);
    }

    [Test]
    public void TestTypeInvariantsByFullNameInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(10, 0);
        FullTypeName NullName = Sample.CreateNull<FullTypeName>();
        FullTypeName Name = new("System", "Int32");
        FullTypeName EmptyTypeName = new("System", string.Empty);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(NullString, Sample.RuntimeVersion, Name, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(string.Empty, Sample.RuntimeVersion, Name, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, NullVersion, Name, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, InvalidVersion, Name, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, NullName, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("fullTypeName"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, FullTypeName.Empty, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("fullTypeName"));
        Assert.That(() => ContractCatalog.TryGetTypeInvariants(Sample.RuntimeName, Sample.RuntimeVersion, EmptyTypeName, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("fullTypeName"));
    }

    // The fake assembly is packed from the Contracts directory and embedded in the catalog, so this test reads the real resources.
    [Test]
    public void TestFakeAssemblyInvariants()
    {
        const string FakeName = "fake0123456789";

        Version FakeVersion = new(1, 0, 0, 0);

        ContractCatalog.ResourceAssembly = CatalogSetUp.OriginalResourceAssembly;
        ContractCatalog.ResetResourceList();

        bool IsInterfaceFound = ContractCatalog.TryGetTypeInvariants(FakeName, FakeVersion, "Fake0123456789.IBounded", out ImmutableArray<Invariant> InterfaceList);
        bool IsBaseFound = ContractCatalog.TryGetTypeInvariants(FakeName, FakeVersion, "Fake0123456789.Bounded", out ImmutableArray<Invariant> BaseList);
        bool IsDerivedFound = ContractCatalog.TryGetTypeInvariants(FakeName, FakeVersion, new FullTypeName("Fake0123456789", "BoundedDerived"), out ImmutableArray<Invariant> DerivedList);
        bool IsOtherFound = ContractCatalog.TryGetTypeInvariants(FakeName, FakeVersion, "Fake0123456789.Target", out ImmutableArray<Invariant> OtherList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsInterfaceFound, Is.True);
        Assert.That(InterfaceList, Is.EqualTo([new Invariant("Capacity > 0", "The capacity is positive.", ConditionSource.Declared)]));
        Assert.That(IsBaseFound, Is.True);
        Assert.That(BaseList, Is.EqualTo([new Invariant("Count >= 0", "The count is not negative.", ConditionSource.Declared),
                                          new Invariant("Count <= Capacity", "The count doesn't exceed the capacity.", ConditionSource.Manual)]));
        Assert.That(IsDerivedFound, Is.True);
        Assert.That(DerivedList, Is.EqualTo([new Invariant("Count < 10", "The count is less than 10.", ConditionSource.Declared)]));
        Assert.That(IsOtherFound, Is.True);
        Assert.That(OtherList, Is.Empty);
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }
}
