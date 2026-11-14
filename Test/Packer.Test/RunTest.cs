namespace CSharpV.Contracts.Catalog.Packer.Test;

using System;
using System.IO;
using System.Reflection;
using CSharpV.Contracts.Catalog.ReaderWriter;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal class RunTest
{
    [Test]
    public void TestPack()
    {
        AssemblyContract Runtime = Sample.CreateContract();
        AssemblyContract Collections8 = Sample.CreateContract("System.Collections", "8.0.0.0");
        AssemblyContract Collections9 = Sample.CreateContract("System.Collections", "9.0.0.0") with { Hash = string.Empty };

        using TestFolder Folder = new();
        _ = Folder.WriteContract(Runtime);
        _ = Folder.WriteContract(Collections8);
        _ = Folder.WriteContract(Collections9);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
        Assert.That(ReadResource(Folder, Runtime), Is.EqualTo(Runtime));
        Assert.That(ReadResource(Folder, Collections8), Is.EqualTo(Collections8));
        Assert.That(ReadResource(Folder, Collections9), Is.EqualTo(Collections9));
    }

    [Test]
    public void TestPackEmptySource()
    {
        using TestFolder Folder = new();

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
        Assert.That(Directory.Exists(Folder.ResourcePath), Is.True);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void TestMissingArguments(int count)
    {
        string[] Args = ["Source", "Resources"];
        using StringWriter Error = new();

        int Code = Program.Run(Args[..count], Error);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(Error.ToString(), Is.EqualTo(Sample.Lines("Two arguments are expected: the directory of code contract files and the resource directory.")));
    }

    [Test]
    public void TestEntryPoint()
    {
        MethodInfo EntryPoint = typeof(Program).Assembly.EntryPoint ?? throw new InvalidOperationException("The packer assembly has no entry point.");
        string[] Args = [];
        TextWriter OriginalError = Console.Error;
        using StringWriter Error = new();
        object? Code;

        // Main writes to the console, so its error stream is replaced for the duration of the call.
        Console.SetError(Error);

        try
        {
            Code = EntryPoint.Invoke(null, [Args]);
        }
        finally
        {
            Console.SetError(OriginalError);
        }

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(Error.ToString(), Is.EqualTo(Sample.Lines("Two arguments are expected: the directory of code contract files and the resource directory.")));
    }

    [Test]
    public void TestAdditionalArgumentsIgnored()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteContract(Sample.CreateContract());
        using StringWriter Error = new();

        int Code = Program.Run([Folder.SourcePath, Folder.ResourcePath, "Extra", "--option"], Error);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(Error.ToString(), Is.Empty);
        Assert.That(File.Exists(Folder.GetResourceFilePath(Sample.AssemblyName, Sample.VersionName)), Is.True);
    }

    [Test]
    public void TestResourceDirectoryCleaned()
    {
        const string KeptFileName = "Kept.txt";

        using TestFolder Folder = new();
        string StalePath = Path.Combine(Folder.ResourcePath, "Stale", "1.0.0.0");
        _ = Directory.CreateDirectory(StalePath);
        File.WriteAllText(Path.Combine(StalePath, Program.ResourceFileName), "Stale");
        File.WriteAllText(Path.Combine(Folder.ResourcePath, KeptFileName), "Kept");

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
        Assert.That(Directory.GetDirectories(Folder.ResourcePath), Is.Empty);
        Assert.That(File.Exists(Path.Combine(Folder.ResourcePath, KeptFileName)), Is.True);
    }

    [Test]
    public void TestResourceDirectoryCannotBePrepared()
    {
        using TestFolder Folder = new();
        File.WriteAllText(Folder.ResourcePath, "Not a directory");

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Does.StartWith($"Unable to prepare the resource directory '{Folder.ResourcePath}': "));
    }

    [Test]
    public void TestSourceDirectoryMissing()
    {
        using TestFolder Folder = new();
        Directory.Delete(Folder.SourcePath);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Does.StartWith($"Unable to read the directory '{Folder.SourcePath}': "));
    }

    [Test]
    public void TestDuplicateAssemblyName()
    {
        const string UpperCaseName = "SYSTEM.RUNTIME";

        using TestFolder Folder = new();

        if (!Folder.TryMakeSourceCaseSensitive())
            Assert.Ignore("The test folder cannot be made case-sensitive.");

        _ = Folder.WriteContract(Sample.CreateContract());
        _ = Folder.WriteContract(Sample.CreateContract(UpperCaseName));

        if (Directory.GetDirectories(Folder.SourcePath).Length != 2)
            Assert.Ignore("The file system of the test folder is not case-sensitive.");

        int Code = Sample.Run(Folder, out string ErrorText);

        // Directories are sorted with an ordinal comparison, where upper case comes first, so the duplicate is the name in mixed case.
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"Assembly name '{Sample.AssemblyName}' is used by more than one directory in '{Folder.SourcePath}'.")));
        Assert.That(Directory.GetDirectories(Folder.ResourcePath), Is.Empty);
    }

    [Test]
    public void TestAssemblyDirectoryCannotBeRead()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteContract(Sample.CreateContract());
        string AssemblyPath = Path.Combine(Folder.SourcePath, Sample.AssemblyName);

        // The source directory can still be listed, so the assembly directory is found, but its content cannot be read.
        using ListingDenial Denial = new(AssemblyPath);

        if (!Denial.IsEffective())
            Assert.Ignore("The current user cannot be denied listing a directory.");

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Does.StartWith($"Unable to read the directory '{AssemblyPath}': "));
    }

    [Test]
    public void TestNoVersionDirectory()
    {
        using TestFolder Folder = new();
        string AssemblyPath = Folder.CreateSourceDirectory(Sample.AssemblyName);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"Assembly directory '{AssemblyPath}' has no version directory.")));
    }

    [Test]
    public void TestNoContractFile()
    {
        using TestFolder Folder = new();
        string VersionPath = Folder.CreateSourceDirectory(Sample.AssemblyName, Sample.VersionName);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"Version directory '{VersionPath}' has no contracts.json file.")));
    }

    [Test]
    public void TestOtherFilesAndDirectoriesIgnored()
    {
        AssemblyContract Contract = Sample.CreateContract();

        using TestFolder Folder = new();
        _ = Folder.WriteContract(Contract);
        File.WriteAllText(Path.Combine(Folder.SourcePath, "Readme.txt"), "Ignored");
        File.WriteAllText(Path.Combine(Folder.SourcePath, Sample.AssemblyName, "Readme.txt"), "Ignored");
        _ = Folder.WriteSourceText(Sample.AssemblyName, Sample.VersionName, "contracts.old.json", "Ignored");
        _ = Folder.CreateSourceDirectory(Sample.AssemblyName, Sample.VersionName, "Subdirectory");

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
        Assert.That(ReadResource(Folder, Contract), Is.EqualTo(Contract));
        Assert.That(Directory.GetFileSystemEntries(Path.Combine(Folder.ResourcePath, Sample.AssemblyName, Sample.VersionName)), Has.Length.EqualTo(1));
    }

    [Test]
    public void TestContractFileCannotBeRead()
    {
        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Sample.CreateContract());
        using FileStream Lock = new(ContractPath, FileMode.Open, FileAccess.Read, FileShare.None);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Does.StartWith($"Unable to read the file '{ContractPath}': "));
    }

    [Test]
    public void TestContractCannotBeDeserialized()
    {
        const string Namespaces = "5";
        const string Contract = $$"""{"Namespaces":{{Namespaces}}}""";

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Sample.AssemblyName, Sample.VersionName, Sample.Envelope(Contract));

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Does.StartWith($"File '{ContractPath}' cannot be deserialized: "));
    }

    // The specification relies on System.Text.Json rejecting a lone surrogate, so that every string written is valid UTF-16.
    [Test]
    public void TestLoneSurrogate()
    {
        const string LoneSurrogate = "\\ud800";
        const string Contract = $$"""{"Hash":"{{LoneSurrogate}}","Name":"{{Sample.AssemblyName}}","Version":"{{Sample.VersionName}}"}""";

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Sample.AssemblyName, Sample.VersionName, Sample.Envelope(Contract));

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Does.StartWith($"File '{ContractPath}' cannot be deserialized: "));
        Assert.That(ErrorText, Does.Not.Contain($"File '{ContractPath}' has the assembly name ''"));
    }

    [TestCase("Methods", "Contract", "Preconditions")]
    [TestCase("Methods", "Contract", "Postconditions")]
    [TestCase("Properties", "GetterContract", "Preconditions")]
    [TestCase("Properties", "GetterContract", "Postconditions")]
    [TestCase("Properties", "SetterContract", "Preconditions")]
    [TestCase("Properties", "SetterContract", "Postconditions")]
    public void TestInvalidConditionSource(string memberListName, string contractName, string conditionListName)
    {
        const string Source = "7";

        string Contract = $$$"""{"Namespaces":[{"Types":[{"{{{memberListName}}}":[{"{{{contractName}}}":{"{{{conditionListName}}}":[{"Source":{{{Source}}}}]}}]}]}]}""";

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Sample.AssemblyName, Sample.VersionName, Sample.Envelope(Contract));

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the invalid condition source '{Source}'.")));
    }

    [Test]
    public void TestInvalidInvariantSource()
    {
        const string Source = "7";
        const string Contract = $$"""{"Namespaces":[{"Types":[{"Invariants":[{"Source":{{Source}}}]}]}]}""";

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Sample.AssemblyName, Sample.VersionName, Sample.Envelope(Contract));

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the invalid condition source '{Source}'.")));
    }

    [TestCase("Methods", "Contract")]
    [TestCase("Properties", "GetterContract")]
    [TestCase("Properties", "SetterContract")]
    public void TestInvalidThrowBehavior(string memberListName, string contractName)
    {
        const string Behavior = "7";

        string Contract = $$$"""{"Namespaces":[{"Types":[{"{{{memberListName}}}":[{"{{{contractName}}}":{"ThrowBehavior":{{{Behavior}}}}}]}]}]}""";

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Sample.AssemblyName, Sample.VersionName, Sample.Envelope(Contract));

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the invalid throw behavior '{Behavior}'.")));
    }

    [Test]
    public void TestPackInheritedAndLocalContract()
    {
        MemberContract LocalContract = new([], [], [new FullTypeName("System", "IOException")], ThrowBehavior.MayThrow);
        MethodContract Method = new("Run", FullMemberName.Empty, LocalContract);
        PropertyContract Property = new("Value", FullMemberName.Empty, GetterContract: null, MemberContract.Empty with { ThrowBehavior = ThrowBehavior.NoThrow });
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("System", [new TypeContract("System.Int32", [], [Method], [Property])])]);

        using TestFolder Folder = new();
        _ = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
        Assert.That(ReadResource(Folder, Contract), Is.EqualTo(Contract));
    }

    [TestCase("10.0.0")]
    [TestCase("10.00.0.0")]
    [TestCase("10.0.0.65536")]
    [TestCase("Latest")]
    public void TestVersionDirectoryNotCanonical(string versionName)
    {
        using TestFolder Folder = new();
        _ = Folder.WriteEnvelope(Sample.AssemblyName, versionName, Sample.Envelope(Sample.CreateContract(versionName: versionName)));
        string VersionPath = Path.Combine(Folder.SourcePath, Sample.AssemblyName, versionName);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"Version directory '{VersionPath}' is not a valid version in canonical form.")));
    }

    [TestCase("system.runtime")]
    [TestCase("System.IO")]
    [TestCase("")]
    public void TestNameMismatch(string name)
    {
        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Sample.AssemblyName, Sample.VersionName, Sample.Envelope(Sample.CreateContract(assemblyName: name)));

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' has the assembly name '{name}', which doesn't match its directory '{Sample.AssemblyName}'.")));
    }

    [TestCase("10.0.0")]
    [TestCase("10.0.0.1")]
    [TestCase("")]
    public void TestVersionMismatch(string version)
    {
        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Sample.AssemblyName, Sample.VersionName, Sample.Envelope(Sample.CreateContract(versionName: version)));

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' has the assembly version '{version}', which doesn't match its directory '{Sample.VersionName}'.")));
    }

    [Test]
    public void TestDuplicateMethod()
    {
        MethodContract Method = new("Parse(System.String)", InheritDoc: null, MemberContract.Empty);
        TypeContract Type = new("System.Int32", [], [Method, Method], []);
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("System", [Type])]);

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the member 'System.Int32.Parse(System.String)' more than once.")));
    }

    [Test]
    public void TestDuplicateProperty()
    {
        PropertyContract Property = new("Item(System.Int32)", InheritDoc: null, MemberContract.Empty, SetterContract: null);
        TypeContract Type = new("System.String", [], [], [Property, Property]);
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("System", [Type])]);

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the member 'System.String.Item(System.Int32)' more than once.")));
    }

    [Test]
    public void TestMethodAndPropertyWithSameSignature()
    {
        MethodContract Method = new("Length", InheritDoc: null, MemberContract.Empty);
        PropertyContract Property = new("Length", InheritDoc: null, MemberContract.Empty, SetterContract: null);
        TypeContract Type = new("System.String", [], [Method], [Property]);
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("System", [Type])]);

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the member 'System.String.Length' more than once.")));
    }

    [Test]
    public void TestDuplicateNamespace()
    {
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("System", [new TypeContract("System.Int32", [], [], [])]),
                                                           new NamespaceContract("System", [new TypeContract("System.Int64", [], [], [])])]);

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the namespace 'System' more than once.")));
    }

    [Test]
    public void TestDuplicateType()
    {
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("System", [new TypeContract("System.Int32", [], [], []), new TypeContract("System.Int32", [], [], [])])]);

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the type 'System.Int32' more than once.")));
    }

    // A type in a nested namespace is a duplicate of a type with the same signature in the outer namespace.
    [Test]
    public void TestDuplicateTypeInOtherNamespace()
    {
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("Ns", [new TypeContract("Ns.Outer`1.Inner", [], [], [])]),
                                                           new NamespaceContract("Ns.Outer`1", [new TypeContract("Ns.Outer`1.Inner", [], [], [])])]);

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the type 'Ns.Outer`1.Inner' more than once.")));
    }

    [TestCase("System", "Other.Int32")]
    [TestCase("System", "System")]
    [TestCase("System", "System.")]
    [TestCase("System", "SystemInt32")]
    [TestCase("System", "system.Int32")]
    [TestCase("System.Collections", "System.Int32")]
    public void TestTypeNotInNamespace(string namespaceQualifiedName, string typeSignature)
    {
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract(namespaceQualifiedName, [new TypeContract(typeSignature, [], [], [])])]);

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' contains the type '{typeSignature}', which is not in its namespace '{namespaceQualifiedName}'.")));
    }

    [Test]
    public void TestTypesInNamespaces()
    {
        AssemblyContract Contract = Sample.CreateContract([new NamespaceContract("Ns", [new TypeContract("Ns.A", [], [], []), new TypeContract("Ns.Outer`1.Inner", [], [], [])]),
                                                           new NamespaceContract("Ns.A", [new TypeContract("Ns.A.B", [], [], [])])]);

        using TestFolder Folder = new();
        _ = Folder.WriteContract(Contract);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
    }

    [Test]
    public void TestResourceFileCannotBeWritten()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteContract(Sample.CreateContract());
        _ = Directory.CreateDirectory(Folder.ResourcePath);

        // Cleaning the resource directory removes subdirectories only, so this file stays and blocks the creation of the assembly directory.
        File.WriteAllText(Path.Combine(Folder.ResourcePath, Sample.AssemblyName), "Not a directory");

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Does.StartWith($"Unable to write the file '{Folder.GetResourceFilePath(Sample.AssemblyName, Sample.VersionName)}': "));
    }

    // In ordinal order, 'B' comes before 'a', while NTFS lists directories without regard to case, with 'a' first.
    // So without the ordinal sort, the packer would pack the valid contract before failing on the other directory.
    [Test]
    public void TestFirstErrorStopsPacking()
    {
        const string SecondName = "a.Second";

        using TestFolder Folder = new();
        _ = Folder.WriteContract(Sample.CreateContract(SecondName));
        string FirstVersionPath = Folder.CreateSourceDirectory("B.First", Sample.VersionName);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"Version directory '{FirstVersionPath}' has no contracts.json file.")));
        Assert.That(Directory.Exists(Path.Combine(Folder.ResourcePath, SecondName)), Is.False);
    }

    private static AssemblyContract ReadResource(TestFolder folder, AssemblyContract contract)
        => ContractSerializer.ReadAssemblyContract(File.ReadAllBytes(folder.GetResourceFilePath(contract.Name, contract.Version)));
}
