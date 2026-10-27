namespace CSharpV.Contracts.Catalog.Packer.Test;

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

[TestFixture]
internal class CheckTest
{
    [TestCase("0.0.0.0")]
    [TestCase("10.0.0.0")]
    [TestCase("1.2.3.4")]
    [TestCase("65535.65535.65535.65535")]
    public void TestCanonicalVersion(string name)
        => Assert.That(Program.IsCanonicalVersion(name), Is.True);

    [TestCase("")]
    [TestCase("abc")]
    [TestCase("10")]
    [TestCase("10.0")]
    [TestCase("10.0.0")]
    [TestCase("10.0.0.0.0")]
    [TestCase("010.0.0.0")]
    [TestCase("10.00.0.0")]
    [TestCase("10.0.0.00")]
    [TestCase("+10.0.0.0")]
    [TestCase(" 10.0.0.0")]
    [TestCase("10.0.0.0 ")]
    [TestCase("10.0.0.-1")]
    [TestCase("65536.0.0.0")]
    [TestCase("0.65536.0.0")]
    [TestCase("0.0.65536.0")]
    [TestCase("0.0.0.65536")]
    public void TestNotCanonicalVersion(string name)
        => Assert.That(Program.IsCanonicalVersion(name), Is.False);

    [Test]
    public void TestCanonicalVersionNull()
    {
        string NullName = Sample.CreateNull<string>();

        Assert.That(() => Program.IsCanonicalVersion(NullName),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("name"));
    }

    [Test]
    public void TestDuplicateName()
    {
        bool IsFound = Program.TryFindDuplicateName(["System.Runtime", "System.IO", "SYSTEM.runtime", "System.IO"], out string Duplicate);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(Duplicate, Is.EqualTo("SYSTEM.runtime"));
    }

    [Test]
    public void TestNoDuplicateName()
    {
        bool IsFound = Program.TryFindDuplicateName(["System.Runtime", "System.IO"], out string Duplicate);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Duplicate, Is.Empty);
    }

    [Test]
    public void TestDuplicateNameNull()
    {
        IEnumerable<string> NullList = Sample.CreateNull<IEnumerable<string>>();

        Assert.That(() => Program.TryFindDuplicateName(NullList, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("nameList"));
    }

    [Test]
    public void TestRunNullArguments()
    {
        string[] NullArgs = Sample.CreateNull<string[]>();
        using TextWriter NullError = Sample.CreateNull<TextWriter>();
        using StringWriter Error = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => Program.Run(NullArgs, Error),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("args"));
        Assert.That(() => Program.Run([], NullError),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("error"));
    }
}
