namespace CSharpV.Contracts.Catalog.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal class EnumerationTest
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

    // Ignored resources and the empty name are left out, of "Duplicate" and "DUPLICATE" the first one is kept, and lower case comes last.
    [Test]
    public void TestAssemblyNameList()
    {
        string[] Expected = ["Corrupt", "Duplicate", "Enumeration", "Missing", "System.Runtime", "Unreadable", "empty"];

        ImmutableArray<string> NameList = ContractCatalog.AssemblyNameList;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(NameList, Is.EqualTo(Expected));
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.RuntimeResourceName), Is.Zero);
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.EnumerationResourceName), Is.Zero);
    }

    [Test]
    public void TestAssemblyNameListHasVersions()
    {
        ImmutableArray<string> NameList = ContractCatalog.AssemblyNameList;

        List<string> NotFoundList = [];

        foreach (string Name in NameList)
            if (!ContractCatalog.TryGetAssemblyVersionList(Name, out _))
                NotFoundList.Add(Name);

        Assert.That(NotFoundList, Is.Empty);
    }

    [Test]
    public void TestAssemblyNameListAfterResetResourceList()
    {
        string[] Expected = [Sample.OtherName];

        _ = ContractCatalog.AssemblyNameList;
        ContractCatalog.ResourceAssembly = Sample.OtherResourceAssembly;
        ImmutableArray<string> BeforeReset = ContractCatalog.AssemblyNameList;

        ContractCatalog.ResetResourceList();

        ImmutableArray<string> AfterReset = ContractCatalog.AssemblyNameList;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(BeforeReset, Does.Not.Contain(Sample.OtherName));
        Assert.That(AfterReset, Is.EqualTo(Expected));
    }

    [TestCase(Sample.EnumerationName)]
    [TestCase("ENUMERATION")]
    public void TestNamespaceList(string assemblyName)
    {
        string[] Expected = ["A", "A.B", "Empty.Ns", "Zeta"];

        bool IsFound = ContractCatalog.TryGetNamespaceList(assemblyName, Sample.OtherVersion, out ImmutableArray<string> NamespaceList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(NamespaceList, Is.EqualTo(Expected));
    }

    [Test]
    public void TestNamespaceListEmptyAssembly()
    {
        bool IsFound = ContractCatalog.TryGetNamespaceList(Sample.EmptyName, Sample.OtherVersion, out ImmutableArray<string> NamespaceList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(NamespaceList, Is.Empty);
    }

    [TestCase(Sample.CorruptName, 1)]
    [TestCase(Sample.MissingName, 1)]
    [TestCase(Sample.UnreadableName, 1)]
    [TestCase("Unknown", 1)]
    [TestCase(Sample.EnumerationName, 2)]
    public void TestNamespaceListNotLoaded(string assemblyName, int major)
    {
        Version Version = new(major, 0, 0, 0);

        bool IsFirstFound = ContractCatalog.TryGetNamespaceList(assemblyName, Version, out ImmutableArray<string> FirstList);
        bool IsSecondFound = ContractCatalog.TryGetNamespaceList(assemblyName, Version, out ImmutableArray<string> SecondList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstFound, Is.False);
        Assert.That(FirstList, Is.Empty);
        Assert.That(IsSecondFound, Is.False);
        Assert.That(SecondList, Is.Empty);
    }

    [TestCase("A", new string[] { "B.C" })]
    [TestCase("A.B", new string[] { "C" })]
    [TestCase("Empty.Ns", new string[] { })]
    [TestCase("Zeta", new string[] { "Alpha", "Beta", "Gamma", "alpha" })]
    public void TestTypeNameList(string namespaceQualifiedName, string[] expected)
    {
        bool IsFound = ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, Sample.OtherVersion, namespaceQualifiedName, out ImmutableArray<string> TypeNameList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(TypeNameList, Is.EqualTo(expected));
    }

    [TestCase(Sample.EnumerationName, "zeta")]
    [TestCase(Sample.EnumerationName, "Other")]
    [TestCase(Sample.EnumerationName, "A.B.C")]
    [TestCase(Sample.CorruptName, "Ns")]
    [TestCase(Sample.EmptyName, "Ns")]
    public void TestTypeNameListUnknown(string assemblyName, string namespaceQualifiedName)
    {
        bool IsFound = ContractCatalog.TryGetTypeNameList(assemblyName, Sample.OtherVersion, namespaceQualifiedName, out ImmutableArray<string> TypeNameList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(TypeNameList, Is.Empty);
    }

    [TestCase("Zeta", "Beta", new string[] { "First", "Second", "Third" })]
    [TestCase("Zeta", "Alpha", new string[] { })]
    [TestCase("Zeta", "alpha", new string[] { })]
    [TestCase("Zeta", "Gamma", new string[] { })]
    [TestCase("A", "B.C", new string[] { "FromA" })]
    [TestCase("A.B", "C", new string[] { "FromAB" })]
    public void TestMethodSignatureList(string namespaceQualifiedName, string typeName, string[] expected)
    {
        bool IsFound = ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, namespaceQualifiedName, typeName, out ImmutableArray<string> SignatureList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(SignatureList, Is.EqualTo(expected));
    }

    // "A.B" + "C" and "A" + "B.C" are different types, found only in their own namespace.
    [TestCase(Sample.EnumerationName, "A", "C")]
    [TestCase(Sample.EnumerationName, "A.B", "B.C")]
    [TestCase(Sample.EnumerationName, "Zeta", "beta")]
    [TestCase(Sample.EnumerationName, "Unknown", "Beta")]
    [TestCase(Sample.EnumerationName, "Other", "Type")]
    [TestCase(Sample.CorruptName, "Ns", "First")]
    public void TestMethodSignatureListUnknown(string assemblyName, string namespaceQualifiedName, string typeName)
    {
        bool IsFound = ContractCatalog.TryGetMethodSignatureList(assemblyName, Sample.OtherVersion, namespaceQualifiedName, typeName, out ImmutableArray<string> SignatureList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(SignatureList, Is.Empty);
    }

    [Test]
    public void TestListedMethodsHaveContracts()
    {
        List<string> FoundList = [];
        List<string> NotFoundList = [];

        _ = ContractCatalog.TryGetNamespaceList(Sample.EnumerationName, Sample.OtherVersion, out ImmutableArray<string> NamespaceList);

        foreach (string Namespace in NamespaceList)
        {
            _ = ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, Sample.OtherVersion, Namespace, out ImmutableArray<string> TypeNameList);

            foreach (string TypeName in TypeNameList)
            {
                _ = ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, Namespace, TypeName, out ImmutableArray<string> SignatureList);

                foreach (string Signature in SignatureList)
                {
                    string FullMethodSignature = $"{Namespace}.{TypeName}.{Signature}";
                    List<string> Target = ContractCatalog.TryGetMethodContract(Sample.EnumerationName, Sample.OtherVersion, FullMethodSignature, out _) ? FoundList : NotFoundList;
                    Target.Add(FullMethodSignature);
                }
            }
        }

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(FoundList, Has.Count.EqualTo(5));
        Assert.That(NotFoundList, Is.Empty);
    }

    [TestCase("Zeta", "Beta", new string[] { "Count", "Size" })]
    [TestCase("Zeta", "Gamma", new string[] { "Item(System.Int32)" })]
    [TestCase("Zeta", "Alpha", new string[] { })]
    [TestCase("A", "B.C", new string[] { "PropertyFromA" })]
    [TestCase("A.B", "C", new string[] { })]
    public void TestPropertySignatureList(string namespaceQualifiedName, string typeName, string[] expected)
    {
        bool IsFound = ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, Sample.OtherVersion, namespaceQualifiedName, typeName, out ImmutableArray<string> SignatureList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(SignatureList, Is.EqualTo(expected));
    }

    [TestCase(Sample.EnumerationName, "A", "C")]
    [TestCase(Sample.EnumerationName, "A.B", "B.C")]
    [TestCase(Sample.EnumerationName, "Zeta", "gamma")]
    [TestCase(Sample.EnumerationName, "Unknown", "Beta")]
    [TestCase(Sample.EnumerationName, "Other", "Type")]
    [TestCase(Sample.CorruptName, "Ns", "First")]
    public void TestPropertySignatureListUnknown(string assemblyName, string namespaceQualifiedName, string typeName)
    {
        bool IsFound = ContractCatalog.TryGetPropertySignatureList(assemblyName, Sample.OtherVersion, namespaceQualifiedName, typeName, out ImmutableArray<string> SignatureList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(SignatureList, Is.Empty);
    }

    [Test]
    public void TestListedPropertiesHaveContracts()
    {
        List<string> FoundList = [];
        List<string> NotFoundList = [];

        _ = ContractCatalog.TryGetNamespaceList(Sample.EnumerationName, Sample.OtherVersion, out ImmutableArray<string> NamespaceList);

        foreach (string Namespace in NamespaceList)
        {
            _ = ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, Sample.OtherVersion, Namespace, out ImmutableArray<string> TypeNameList);

            foreach (string TypeName in TypeNameList)
            {
                _ = ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, Sample.OtherVersion, Namespace, TypeName, out ImmutableArray<string> SignatureList);

                foreach (string Signature in SignatureList)
                {
                    string FullPropertySignature = $"{Namespace}.{TypeName}.{Signature}";
                    List<string> Target = ContractCatalog.TryGetPropertyContract(Sample.EnumerationName, Sample.OtherVersion, FullPropertySignature, out _) ? FoundList : NotFoundList;
                    Target.Add(FullPropertySignature);
                }
            }
        }

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(FoundList, Has.Count.EqualTo(4));
        Assert.That(NotFoundList, Is.Empty);
    }

    [TestCase(Sample.MismatchedSignature)]
    [TestCase(Sample.EdgeSignature)]
    public void TestTypeNotInNamespaceKeepsMethods(string fullMethodSignature)
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.EnumerationName, Sample.OtherVersion, fullMethodSignature, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.Not.SameAs(MethodContract.Empty));
    }

    [Test]
    public void TestTypeNotInNamespaceKeepsProperties()
    {
        bool IsFound = ContractCatalog.TryGetPropertyContract(Sample.EnumerationName, Sample.OtherVersion, Sample.MismatchedPropertySignature, out PropertyContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.Not.SameAs(PropertyContract.Empty));
    }

    [Test]
    public void TestEnumerationLoadsResourceOnce()
    {
        _ = ContractCatalog.TryGetNamespaceList(Sample.EnumerationName, Sample.OtherVersion, out _);
        _ = ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", out _);
        _ = ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", "Beta", out _);
        _ = ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", "Beta", out _);
        _ = ContractCatalog.TryGetMethodContract(Sample.EnumerationName, Sample.OtherVersion, "Zeta.Beta.First", out _);
        _ = ContractCatalog.TryGetPropertyContract(Sample.EnumerationName, Sample.OtherVersion, "Zeta.Beta.Size", out _);

        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.EnumerationResourceName), Is.EqualTo(1));
    }

    [Test]
    public void TestCorruptResourceEnumeration()
    {
        bool IsFound = ContractCatalog.TryGetNamespaceList(Sample.CorruptName, Sample.OtherVersion, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(ContractCatalog.LastReadException, Is.Not.Null);
        Assert.That(ContractCatalog.LastException, Is.Null);
    }

    [Test]
    public void TestConcurrentEnumeration()
    {
        const int QueryCount = 200;

        string[] Expected = ["First", "Second", "Third"];
        bool[] FoundList = new bool[QueryCount];
        ImmutableArray<string>[] SignatureListList = new ImmutableArray<string>[QueryCount];

        _ = Parallel.For(0, QueryCount, i => FoundList[i] = ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", "Beta", out SignatureListList[i]));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(FoundList, Is.All.True);
        Assert.That(SignatureListList, Is.All.EqualTo(Expected));
        Assert.That(ContractCatalog.LastException, Is.Null);
    }

    [Test]
    public void TestNamespaceListInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(1, 0);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetNamespaceList(NullString, Sample.OtherVersion, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetNamespaceList(string.Empty, Sample.OtherVersion, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetNamespaceList(Sample.EnumerationName, NullVersion, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetNamespaceList(Sample.EnumerationName, InvalidVersion, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
    }

    [Test]
    public void TestTypeNameListInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(1, 0);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetTypeNameList(NullString, Sample.OtherVersion, "Zeta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetTypeNameList(string.Empty, Sample.OtherVersion, "Zeta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, NullVersion, "Zeta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, InvalidVersion, "Zeta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, Sample.OtherVersion, NullString, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("namespaceQualifiedName"));
        Assert.That(() => ContractCatalog.TryGetTypeNameList(Sample.EnumerationName, Sample.OtherVersion, string.Empty, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The namespace is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("namespaceQualifiedName"));
    }

    [Test]
    public void TestMethodSignatureListInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(1, 0);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(NullString, Sample.OtherVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(string.Empty, Sample.OtherVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, NullVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, InvalidVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, NullString, "Beta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("namespaceQualifiedName"));
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, string.Empty, "Beta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The namespace is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("namespaceQualifiedName"));
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", NullString, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("typeName"));
        Assert.That(() => ContractCatalog.TryGetMethodSignatureList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", string.Empty, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The type name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("typeName"));
    }

    [Test]
    public void TestPropertySignatureListInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        Version InvalidVersion = new(1, 0);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(NullString, Sample.OtherVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(string.Empty, Sample.OtherVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, NullVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, InvalidVersion, "Zeta", "Beta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, Sample.OtherVersion, NullString, "Beta", out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("namespaceQualifiedName"));
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, Sample.OtherVersion, string.Empty, "Beta", out _),
                    Throws.ArgumentException.With.Message.StartsWith("The namespace is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("namespaceQualifiedName"));
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", NullString, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("typeName"));
        Assert.That(() => ContractCatalog.TryGetPropertySignatureList(Sample.EnumerationName, Sample.OtherVersion, "Zeta", string.Empty, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The type name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("typeName"));
    }
}
