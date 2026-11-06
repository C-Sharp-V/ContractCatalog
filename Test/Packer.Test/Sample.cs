namespace CSharpV.Contracts.Catalog.Packer.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Text.Json;
using CSharpV.Models;

internal static class Sample
{
    public const string FormatVersion = "2.1";
    public const string InvariantFreeFormatVersion = "2.0";
    public const string EmptyContract = "{}";
    public const string AssemblyName = "System.Runtime";
    public const string VersionName = "10.0.0.0";

    public static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    // A null literal is reported by the analyzers, as dead code or as a null passed to a non-nullable parameter; a null of unknown origin is not.
    public static T CreateNull<T>()
        where T : class
    {
        T[] Holder = new T[1];
        return Holder[0];
    }

    public static string Envelope(string contractJson, string formatVersion = FormatVersion)
        => $$"""{"FormatVersion":"{{formatVersion}}","Contract":{{contractJson}}}""";

    public static string Envelope(AssemblyContract contract, string formatVersion = FormatVersion)
        => Envelope(JsonSerializer.Serialize(contract, DataModelJsonContext.Default.AssemblyContract), formatVersion);

    public static string Lines(params ReadOnlySpan<string> lineList)
        => string.Join(Environment.NewLine, lineList) + Environment.NewLine;

    public static int Run(TestFolder folder, out string errorText)
    {
        using StringWriter Error = new();
        int Code = Program.Run([folder.SourcePath, folder.ResourcePath], Error);

        errorText = Error.ToString();
        return Code;
    }

    public static AssemblyContract CreateContract(ImmutableArray<NamespaceContract> namespaces)
        => AssemblyContract.Empty with { Name = AssemblyName, Version = VersionName, Namespaces = namespaces };

    public static AssemblyContract CreateContract(string assemblyName = AssemblyName, string versionName = VersionName)
    {
        Precondition NotNull = new("value is not null", new FullTypeName("System", "ArgumentNullException"), "La valeur n'est pas nulle, é.", ConditionSource.Declared);
        Postcondition NotNegative = new("result >= 0", "Le résultat coûte 0 €.", ConditionSource.Inferred);
        MethodContract Parse = new("Parse(System.String)", InheritDoc: null, new MemberContract([NotNull], [NotNegative], [new FullTypeName("System", "FormatException")], NoThrow: false));
        MethodContract Inherited = new("ToString", new FullMemberName("System", "Object", "ToString"), MemberContract.Empty);
        MethodContract Overload = new("Parse(System.ReadOnlySpan{System.Char})", InheritDoc: null, MemberContract.Empty with { NoThrow = true });
        Invariant Ordered = new("MinValue < MaxValue", "Le minimum coûte moins de 1 €.", ConditionSource.Declared);

        return new AssemblyContract("0123456789ABCDEF",
                                    assemblyName,
                                    versionName,
                                    [new NamespaceContract("System", [new TypeContract("System.Int32", [Ordered], [Parse, Inherited, Overload], []), new TypeContract("System.Int64", [], [Parse], [])])]);
    }

    public static AssemblyContract CreateInvariantFreeContract()
        => CreateContract([new NamespaceContract("System", [new TypeContract("System.Int32", [], [new MethodContract("ToString", InheritDoc: null, MemberContract.Empty)], [])])]);
}
