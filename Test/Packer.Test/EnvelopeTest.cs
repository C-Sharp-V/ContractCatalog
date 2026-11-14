namespace CSharpV.Contracts.Catalog.Packer.Test;

using System;
using System.IO;
using System.Text.Json;
using CSharpV.Contracts.Catalog.ReaderWriter;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal class EnvelopeTest
{
    private const string Name = Sample.AssemblyName;
    private const string Version = Sample.VersionName;
    private const string ContractValue = $$"""{"Name":"{{Name}}","Version":"{{Version}}"}""";
    private const string FormatVersionProperty = $"\"FormatVersion\":\"{Sample.FormatVersion}\"";
    private const string ContractProperty = $"\"Contract\":{ContractValue}";
    private const string NotJson = "This is not JSON.";
    private const string Truncated = $"{{{FormatVersionProperty},";
    private const string NotAnObject = $"[{Sample.EmptyContract}]";
    private const string StringValue = $"\"{Sample.FormatVersion}\"";
    private const string MissingFormatVersion = $"{{{ContractProperty}}}";
    private const string MissingContract = $"{{{FormatVersionProperty}}}";
    private const string FormatVersionNumber = $$"""{"FormatVersion":1,{{ContractProperty}}}""";
    private const string FormatVersionNull = $$"""{"FormatVersion":null,{{ContractProperty}}}""";
    private const string ContractString = $$"""{{{FormatVersionProperty}},"Contract":"Text"}""";
    private const string ContractArray = $$"""{{{FormatVersionProperty}},"Contract":[]}""";
    private const string ContractNull = $$"""{{{FormatVersionProperty}},"Contract":null}""";
    private const string ExtraProperty = $$"""{{{FormatVersionProperty}},{{ContractProperty}},"Extra":0}""";
    private const string WrongCase = $$"""{"formatVersion":"{{Sample.FormatVersion}}",{{ContractProperty}}}""";
    private const string DuplicateFormatVersion = $$"""{{{FormatVersionProperty}},{{FormatVersionProperty}},{{ContractProperty}}}""";
    private const string DuplicateContract = $$"""{{{FormatVersionProperty}},{{ContractProperty}},{{ContractProperty}}}""";
    private const string TrailingComma = $$"""{{{FormatVersionProperty}},{{ContractProperty}},}""";
    private const string Comment = $$"""{/* Comment */{{FormatVersionProperty}},{{ContractProperty}}}""";
    private const string TrailingContent = $$"""{{{FormatVersionProperty}},{{ContractProperty}}}{}""";
    private const string ValidEnvelope = $$"""{{{FormatVersionProperty}},{{ContractProperty}}}""";
    private const string ReversedOrder = $$"""{{{ContractProperty}},{{FormatVersionProperty}}}""";
    private const string Indented = $$"""
        {
            {{FormatVersionProperty}},
            {{ContractProperty}}
        }
        """;

    [TestCase(NotJson)]
    [TestCase(Truncated)]
    [TestCase(NotAnObject)]
    [TestCase(StringValue)]
    [TestCase(MissingFormatVersion)]
    [TestCase(MissingContract)]
    [TestCase(FormatVersionNumber)]
    [TestCase(FormatVersionNull)]
    [TestCase(ContractString)]
    [TestCase(ContractArray)]
    [TestCase(ContractNull)]
    [TestCase(ExtraProperty)]
    [TestCase(WrongCase)]
    [TestCase(DuplicateFormatVersion)]
    [TestCase(DuplicateContract)]
    [TestCase(TrailingComma)]
    [TestCase(Comment)]
    [TestCase(TrailingContent)]
    [TestCase("")]
    public void TestInvalidEnvelope(string envelope)
    {
        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Name, Version, envelope);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' is not a valid code contract file.")));
    }

    [TestCase(NotAnObject)]
    [TestCase(StringValue)]
    [TestCase(MissingFormatVersion)]
    [TestCase(MissingContract)]
    [TestCase(FormatVersionNumber)]
    [TestCase(FormatVersionNull)]
    [TestCase(ContractString)]
    [TestCase(ContractArray)]
    [TestCase(ContractNull)]
    [TestCase(ExtraProperty)]
    [TestCase(WrongCase)]
    [TestCase(DuplicateFormatVersion)]
    [TestCase(DuplicateContract)]
    [TestCase(ValidEnvelope)]
    [TestCase(ReversedOrder)]
    [TestCase(Indented)]
    public void TestCaseIsValidJson(string envelope)
    {
        using JsonDocument Document = JsonDocument.Parse(envelope);

        Assert.That(Document.RootElement.ValueKind, Is.Not.EqualTo(JsonValueKind.Undefined));
    }

    [TestCase("1.0")]
    [TestCase("1.0.0")]
    [TestCase("1")]
    [TestCase("1.0 ")]
    [TestCase(" 1.0")]
    [TestCase("v1.0")]
    [TestCase("2.0")]
    [TestCase("2.1")]
    [TestCase("3.1")]
    [TestCase("3.00")]
    public void TestUnsupportedFormatVersion(string formatVersion)
    {
        string Envelope = $$"""{"FormatVersion":"{{formatVersion}}",{{ContractProperty}}}""";

        using TestFolder Folder = new();
        string ContractPath = Folder.WriteEnvelope(Name, Version, Envelope);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.ErrorExitCode));
        Assert.That(ErrorText, Is.EqualTo(Sample.Lines($"File '{ContractPath}' has unsupported format version '{formatVersion}'.")));
    }

    [TestCase(ValidEnvelope)]
    [TestCase(ReversedOrder)]
    [TestCase(Indented)]
    public void TestValidEnvelope(string envelope)
    {
        using TestFolder Folder = new();
        _ = Folder.WriteEnvelope(Name, Version, envelope);

        int Code = Sample.Run(Folder, out string ErrorText);
        AssemblyContract Result = ContractSerializer.ReadAssemblyContract(File.ReadAllBytes(Folder.GetResourceFilePath(Name, Version)));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
        Assert.That(Result, Is.EqualTo(AssemblyContract.Empty with { Name = Name, Version = Version }));
    }

    [Test]
    public void TestByteOrderMarkAccepted()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteSourceBytes(Name, Version, Program.ContractFileName, [0xEF, 0xBB, 0xBF, .. Sample.Utf8NoBom.GetBytes(ValidEnvelope)]);

        int Code = Sample.Run(Folder, out string ErrorText);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo(Program.SuccessExitCode));
        Assert.That(ErrorText, Is.Empty);
    }
}
