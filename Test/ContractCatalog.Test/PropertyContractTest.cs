namespace CSharpV.Contracts.Catalog.Test;

using System;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal class PropertyContractTest
{
    [SetUp]
    public void SetUp()
        => ContractCatalog.ResetResourceList();

    [TearDown]
    public void TearDown()
    {
        ContractCatalog.ResourceAssembly = Sample.ResourceAssembly;
        ContractCatalog.ResetLoadedResources();
        Sample.ResourceAssembly.ResetOpenCounts();
    }

    [TestCase(Sample.RuntimeName, 10)]
    [TestCase(Sample.RuntimeName, 9)]
    [TestCase(Sample.RuntimeName, 8)]
    [TestCase("system.runtime", 10)]
    public void TestPropertyContract(string assemblyName, int major)
    {
        bool IsFound = ContractCatalog.TryGetPropertyContract(assemblyName, new Version(major, 0, 0, 0), Sample.NameSignature, out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Sample.Name));
    }

    [Test]
    public void TestPropertyContractWithInheritedDocumentation()
    {
        bool IsFound = ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ItemSignature, out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Sample.Item));
        Assert.That(Contract.InheritDoc, Is.EqualTo(new FullMemberName("System", "Object", "Item(System.Int32)")));
        Assert.That(Contract.SetterContract, Is.Null);
    }

    [TestCase("System.Int32.Count")]
    [TestCase("system.Int32.Name")]
    [TestCase("P:System.Int32.Name")]
    [TestCase("Name")]
    [TestCase(Sample.ParseSignature)]
    public void TestPropertyContractUnknownSignature(string fullPropertySignature)
    {
        bool IsFound = ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, fullPropertySignature, out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Contract, Is.SameAs(PropertyContract.Empty));
        Assert.That(ContractCatalog.LastException, Is.Null);
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    [Test]
    public void TestMethodContractWithPropertySignature()
    {
        bool IsFoundBySignature = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.NameSignature, out MethodContract ContractBySignature);
        bool IsFoundByName = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, new FullMemberName("System", "Int32", "Name"), out MethodContract ContractByName);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFoundBySignature, Is.False);
        Assert.That(ContractBySignature, Is.SameAs(MethodContract.Empty));
        Assert.That(IsFoundByName, Is.False);
        Assert.That(ContractByName, Is.SameAs(MethodContract.Empty));
    }

    [TestCase(Sample.RuntimeName, 7)]
    [TestCase("Unknown", 10)]
    [TestCase(Sample.CorruptName, 1)]
    public void TestPropertyContractUnknownAssembly(string assemblyName, int major)
    {
        Version Version = new(major, 0, 0, 0);

        bool IsFirstFound = ContractCatalog.TryGetPropertyContract(assemblyName, Version, Sample.NameSignature, out PropertyContract FirstContract);
        bool IsSecondFound = ContractCatalog.TryGetPropertyContract(assemblyName, Version, Sample.NameSignature, out PropertyContract SecondContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstFound, Is.False);
        Assert.That(FirstContract, Is.SameAs(PropertyContract.Empty));
        Assert.That(IsSecondFound, Is.False);
        Assert.That(SecondContract, Is.SameAs(PropertyContract.Empty));
    }

    [Test]
    public void TestResourceLoadedOnceForMethodsAndProperties()
    {
        bool IsMethodFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out _);
        bool IsFirstFound = ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.NameSignature, out PropertyContract FirstContract);
        bool IsSecondFound = ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.NameSignature, out PropertyContract SecondContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsMethodFound && IsFirstFound && IsSecondFound, Is.True);
        Assert.That(SecondContract, Is.SameAs(FirstContract));
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.RuntimeResourceName), Is.EqualTo(1));
    }

    [Test]
    public void TestPropertyContractInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(10, 0);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetPropertyContract(NullString, Sample.RuntimeVersion, Sample.NameSignature, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(string.Empty, Sample.RuntimeVersion, Sample.NameSignature, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, NullVersion, Sample.NameSignature, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, InvalidVersion, Sample.NameSignature, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, NullString, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("fullPropertySignature"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, string.Empty, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The full property signature is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("fullPropertySignature"));
    }

    [Test]
    public void TestPropertyContractByFullName()
    {
        bool IsFound = ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, new FullMemberName("System", "Int32", "Name"), out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Sample.Name));
    }

    [TestCase("Count")]
    [TestCase("Parse(System.String)")]
    public void TestPropertyContractByFullNameUnknown(string signature)
    {
        bool IsFound = ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, new FullMemberName("System", "Int32", signature), out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Contract, Is.SameAs(PropertyContract.Empty));
    }

    [Test]
    public void TestPropertyContractByFullNameInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(10, 0);
        FullMemberName NullName = Sample.CreateNull<FullMemberName>();
        FullMemberName Name = new("System", "Int32", "Name");
        FullMemberName EmptySignature = new("System", "Int32", string.Empty);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetPropertyContract(NullString, Sample.RuntimeVersion, Name, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(string.Empty, Sample.RuntimeVersion, Name, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, NullVersion, Name, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, InvalidVersion, Name, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, NullName, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("fullMemberName"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, FullMemberName.Empty, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("fullMemberName"));
        Assert.That(() => ContractCatalog.TryGetPropertyContract(Sample.RuntimeName, Sample.RuntimeVersion, EmptySignature, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("fullMemberName"));
    }
}
