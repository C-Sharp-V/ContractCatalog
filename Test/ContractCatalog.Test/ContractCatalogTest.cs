namespace CSharpV.Contracts.Catalog.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal class ContractCatalogTest
{
    // The tables built from the list of resources are rebuilt for each test, so that every test runs the code that builds them.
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

    [Test]
    public void TestDefaultResourceAssembly()
        => Assert.That(CatalogSetUp.OriginalResourceAssembly, Is.SameAs(typeof(ContractCatalog).Assembly));

    [TestCase(Sample.RuntimeName)]
    [TestCase("SYSTEM.RUNTIME")]
    [TestCase("system.Runtime")]
    public void TestVersionList(string assemblyName)
    {
        Version[] Expected = [new(8, 0, 0, 0), new(9, 0, 0, 0), new(10, 0, 0, 0)];

        bool IsFound = ContractCatalog.TryGetAssemblyVersionList(assemblyName, out ImmutableArray<Version> VersionList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(VersionList, Is.EqualTo(Expected));
    }

    [TestCase("Unknown")]
    [TestCase(Sample.IgnoredName)]
    [TestCase("Readme.txt")]
    public void TestVersionListUnknown(string assemblyName)
    {
        bool IsFound = ContractCatalog.TryGetAssemblyVersionList(assemblyName, out ImmutableArray<Version> VersionList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(VersionList, Is.Empty);
    }

    [Test]
    public void TestVersionListWithoutDuplicates()
    {
        Version[] Expected = [Sample.OtherVersion];

        bool IsFound = ContractCatalog.TryGetAssemblyVersionList(Sample.DuplicateName, out ImmutableArray<Version> VersionList);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(VersionList, Is.EqualTo(Expected));
    }

    [Test]
    public void TestVersionListInvalidArguments()
    {
        string NullName = Sample.CreateNull<string>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetAssemblyVersionList(NullName, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetAssemblyVersionList(string.Empty, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
    }

    [TestCase(Sample.RuntimeName, 10)]
    [TestCase(Sample.RuntimeName, 9)]
    [TestCase(Sample.RuntimeName, 8)]
    [TestCase("system.runtime", 10)]
    public void TestMethodContract(string assemblyName, int major)
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(assemblyName, new Version(major, 0, 0, 0), Sample.ParseSignature, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Sample.Parse));
    }

    [Test]
    public void TestMethodContractWithInheritedDocumentation()
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ToStringSignature, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Sample.Inherited));
        Assert.That(Contract.InheritDoc, Is.EqualTo(new FullMemberName("System", "Object", "ToString")));
    }

    [TestCase("System.Int32.Parse(System.Object)")]
    [TestCase("system.Int32.Parse(System.String)")]
    [TestCase("M:System.Int32.Parse(System.String)")]
    [TestCase("Parse(System.String)")]
    public void TestMethodContractUnknownSignature(string fullMethodSignature)
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, fullMethodSignature, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Contract, Is.SameAs(MethodContract.Empty));
        Assert.That(ContractCatalog.LastException, Is.Null);
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    [TestCase(Sample.RuntimeName, 7)]
    [TestCase("Unknown", 10)]
    [TestCase(Sample.IgnoredName, 1)]
    public void TestMethodContractUnknownAssembly(string assemblyName, int major)
    {
        Version Version = new(major, 0, 0, 0);

        bool IsFirstFound = ContractCatalog.TryGetMethodContract(assemblyName, Version, Sample.ParseSignature, out MethodContract FirstContract);
        bool IsSecondFound = ContractCatalog.TryGetMethodContract(assemblyName, Version, Sample.ParseSignature, out MethodContract SecondContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstFound, Is.False);
        Assert.That(FirstContract, Is.SameAs(MethodContract.Empty));
        Assert.That(IsSecondFound, Is.False);
        Assert.That(SecondContract, Is.SameAs(MethodContract.Empty));
        Assert.That(ContractCatalog.LastException, Is.Null);
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    [Test]
    public void TestFirstOfDuplicateResourcesKept()
    {
        bool IsFirstFound = ContractCatalog.TryGetMethodContract("DUPLICATE", Sample.OtherVersion, Sample.FirstDuplicateSignature, out _);
        bool IsSecondFound = ContractCatalog.TryGetMethodContract("DUPLICATE", Sample.OtherVersion, Sample.SecondDuplicateSignature, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstFound, Is.True);
        Assert.That(IsSecondFound, Is.False);
    }

    [Test]
    public void TestResourceLoadedOnce()
    {
        bool IsFirstFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out MethodContract FirstContract);
        bool IsSecondFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ToStringSignature, out _);
        bool IsThirdFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out MethodContract ThirdContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstFound && IsSecondFound && IsThirdFound, Is.True);
        Assert.That(ThirdContract, Is.SameAs(FirstContract));
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.RuntimeResourceName), Is.EqualTo(1));
    }

    [Test]
    public void TestCorruptResource()
    {
        bool IsFirstFound = ContractCatalog.TryGetMethodContract(Sample.CorruptName, Sample.OtherVersion, Sample.ParseSignature, out MethodContract Contract);
        bool IsSecondFound = ContractCatalog.TryGetMethodContract(Sample.CorruptName, Sample.OtherVersion, Sample.ParseSignature, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstFound, Is.False);
        Assert.That(IsSecondFound, Is.False);
        Assert.That(Contract, Is.SameAs(MethodContract.Empty));
        Assert.That(ContractCatalog.LastReadException, Is.TypeOf<InvalidDataException>().With.Message.EqualTo("AssemblyContract.Hash: Data length exceeded."));
        Assert.That(ContractCatalog.LastException, Is.Null);
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.CorruptResourceName), Is.EqualTo(1));
    }

    [Test]
    public void TestUnreadableResource()
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.UnreadableName, Sample.OtherVersion, Sample.ParseSignature, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Contract, Is.SameAs(MethodContract.Empty));
        Assert.That(ContractCatalog.LastException, Is.InstanceOf<IOException>().With.Message.EqualTo("The stream cannot be read."));
        Assert.That(ContractCatalog.LastReadException, Is.Null);
    }

    [Test]
    public void TestMissingResource()
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.MissingName, Sample.OtherVersion, Sample.ParseSignature, out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Contract, Is.SameAs(MethodContract.Empty));
        Assert.That(ContractCatalog.LastException, Is.TypeOf<InvalidOperationException>().With.Message.EqualTo($"The resource '{Sample.MissingResourceName}' cannot be opened."));
    }

    [Test]
    public void TestOnlyFirstExceptionRecorded()
    {
        _ = ContractCatalog.TryGetMethodContract(Sample.MissingName, Sample.OtherVersion, Sample.ParseSignature, out _);
        Exception? First = ContractCatalog.LastException;
        _ = ContractCatalog.TryGetMethodContract(Sample.UnreadableName, Sample.OtherVersion, Sample.ParseSignature, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First, Is.Not.Null);
        Assert.That(ContractCatalog.LastException, Is.SameAs(First));
    }

    [Test]
    public void TestResetLoadedResources()
    {
        _ = ContractCatalog.TryGetMethodContract(Sample.CorruptName, Sample.OtherVersion, Sample.ParseSignature, out _);
        _ = ContractCatalog.TryGetMethodContract(Sample.MissingName, Sample.OtherVersion, Sample.ParseSignature, out _);
        _ = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out _);

        ContractCatalog.ResetLoadedResources();

        Exception? LastException = ContractCatalog.LastException;
        Exception? LastReadException = ContractCatalog.LastReadException;
        _ = ContractCatalog.TryGetMethodContract(Sample.CorruptName, Sample.OtherVersion, Sample.ParseSignature, out _);
        _ = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(LastException, Is.Null);
        Assert.That(LastReadException, Is.Null);
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.CorruptResourceName), Is.EqualTo(2));
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.RuntimeResourceName), Is.EqualTo(2));
    }

    [Test]
    public void TestResetResourceList()
    {
        bool IsFoundBeforeChange = ContractCatalog.TryGetAssemblyVersionList(Sample.OtherName, out _);
        ContractCatalog.ResourceAssembly = Sample.OtherResourceAssembly;
        bool IsFoundBeforeReset = ContractCatalog.TryGetAssemblyVersionList(Sample.OtherName, out _);

        ContractCatalog.ResetResourceList();

        bool IsFoundAfterReset = ContractCatalog.TryGetAssemblyVersionList(Sample.OtherName, out ImmutableArray<Version> OtherVersionList);
        bool IsRuntimeFoundAfterReset = ContractCatalog.TryGetAssemblyVersionList(Sample.RuntimeName, out _);
        bool IsMethodFoundAfterReset = ContractCatalog.TryGetMethodContract(Sample.OtherName, Sample.OtherVersion, Sample.OtherMethodSignature, out _);
        Version[] Expected = [Sample.OtherVersion];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFoundBeforeChange, Is.False);
        Assert.That(IsFoundBeforeReset, Is.False);
        Assert.That(IsFoundAfterReset, Is.True);
        Assert.That(OtherVersionList, Is.EqualTo(Expected));
        Assert.That(IsRuntimeFoundAfterReset, Is.False);
        Assert.That(IsMethodFoundAfterReset, Is.True);
    }

    [Test]
    public void TestResetResourceListKeepsLoadedResources()
    {
        _ = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out MethodContract First);

        ContractCatalog.ResetResourceList();

        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out MethodContract Second);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Second, Is.SameAs(First));
        Assert.That(Sample.ResourceAssembly.GetOpenCount(Sample.RuntimeResourceName), Is.EqualTo(1));
    }

    [Test]
    public void TestMethodContractInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetMethodContract(NullString, Sample.RuntimeVersion, Sample.ParseSignature, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(string.Empty, Sample.RuntimeVersion, Sample.ParseSignature, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The assembly name is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, NullVersion, Sample.ParseSignature, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, NullString, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("fullMethodSignature"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, string.Empty, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The full method signature is empty.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("fullMethodSignature"));
    }

    [TestCase("10.0")]
    [TestCase("10.0.0")]
    [TestCase("65536.0.0.0")]
    [TestCase("0.65536.0.0")]
    [TestCase("0.0.65536.0")]
    [TestCase("0.0.0.65536")]
    public void TestMethodContractInvalidVersion(string version)
    {
        Version InvalidVersion = Version.Parse(version);
        FullMemberName Parse = new("System", "Int32", "Parse(System.String)");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, InvalidVersion, Sample.ParseSignature, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, InvalidVersion, Parse, out _),
                    Throws.ArgumentException.With.Message.StartsWith("The version must have four parts, each between 0 and 65535.").And.Property(nameof(ArgumentException.ParamName)).EqualTo("version"));
    }

    [TestCase("1.2.3.4")]
    [TestCase("65535.65535.65535.65535")]
    public void TestMethodContractValidVersion(string version)
    {
        Version ValidVersion = Version.Parse(version);
        FullMemberName Parse = new("System", "Int32", "Parse(System.String)");

        bool IsFoundBySignature = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, ValidVersion, Sample.ParseSignature, out MethodContract ContractBySignature);
        bool IsFoundByName = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, ValidVersion, Parse, out MethodContract ContractByName);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFoundBySignature, Is.False);
        Assert.That(ContractBySignature, Is.SameAs(MethodContract.Empty));
        Assert.That(IsFoundByName, Is.False);
        Assert.That(ContractByName, Is.SameAs(MethodContract.Empty));
    }

    [Test]
    public void TestMethodContractByFullName()
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, new FullMemberName("System", "Int32", "Parse(System.String)"), out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Contract, Is.EqualTo(Sample.Parse));
    }

    [Test]
    public void TestMethodContractByFullNameUnknown()
    {
        bool IsFound = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, new FullMemberName("System", "Int32", "Parse(System.Object)"), out MethodContract Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Contract, Is.SameAs(MethodContract.Empty));
    }

    [Test]
    public void TestMethodContractByFullNameInvalidArguments()
    {
        string NullString = Sample.CreateNull<string>();
        Version NullVersion = Sample.CreateNull<Version>();
        FullMemberName NullName = Sample.CreateNull<FullMemberName>();
        FullMemberName Parse = new("System", "Int32", "Parse(System.String)");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetMethodContract(NullString, Sample.RuntimeVersion, Parse, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(string.Empty, Sample.RuntimeVersion, Parse, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("assemblyName"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, NullVersion, Parse, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("version"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, NullName, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("fullMemberName"));
    }

    [Test]
    public void TestMethodContractByFullNameNotValid()
    {
        FullMemberName EmptySignature = new("System", "Int32", string.Empty);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, FullMemberName.Empty, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("fullMemberName"));
        Assert.That(() => ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, EmptySignature, out _),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("fullMemberName"));
    }

    [Test]
    public void TestConcurrentQueries()
    {
        const int QueryCount = 200;

        bool[] FoundList = new bool[QueryCount];
        MethodContract[] ContractList = new MethodContract[QueryCount];

        _ = Parallel.For(0, QueryCount, i => FoundList[i] = ContractCatalog.TryGetMethodContract(Sample.RuntimeName, Sample.RuntimeVersion, Sample.ParseSignature, out ContractList[i]));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(FoundList, Is.All.True);
        Assert.That(ContractList, Is.All.EqualTo(Sample.Parse));
        Assert.That(ContractCatalog.LastException, Is.Null);
    }
}
