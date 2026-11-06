namespace CSharpV.Contracts.Catalog.Packer;

using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using CSharpV.Contracts.Catalog.ReaderWriter;
using CSharpV.Models;

/// <content>
/// Contains the operations on the code contract files and the resource files.
/// </content>
/// <remarks>
/// The specification treats any failure to access a file as an error to report, whatever its cause.
/// An <see cref="OutOfMemoryException"/> is not a file error: it propagates.
/// </remarks>
internal static partial class Program
{
    private static bool TryPackVersion(string versionPath, string assemblyName, string versionName, string resourceVersionPath, TextWriter error)
    {
        string ContractPath = Path.Combine(versionPath, ContractFileName);

        if (!File.Exists(ContractPath))
        {
            error.WriteLine($"Version directory '{versionPath}' has no {ContractFileName} file.");
            return false;
        }

        ReadFile(ContractPath, error, out byte[] Content);

        return TryReadContract(ContractPath, Content, error, out AssemblyContract Contract) &&
               TryCheckContract(ContractPath, versionPath, assemblyName, versionName, Contract, error) &&
               TryWriteResource(resourceVersionPath, Contract, error);
    }

    private static void ReadFile(string path, TextWriter error, out byte[] content)
    {
        try
        {
            content = File.ReadAllBytes(path);
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            error.WriteLine($"Unable to read the file '{path}': {args.Message}");
            content = [];
        }
    }

    private static bool TryReadContract(string path, byte[] content, TextWriter error, out AssemblyContract contract)
    {
        contract = AssemblyContract.Empty;

        if (!ContractEnvelope.TryRead(content, out string FormatVersion, out byte[] ContractBytes))
        {
            Debug.Assert(FormatVersion.Length == 0);

            error.WriteLine($"File '{path}' is not a valid code contract file.");
            return false;
        }

        if (!IsSupportedFormatVersion(FormatVersion))
        {
            error.WriteLine($"File '{path}' has unsupported format version '{FormatVersion}'.");
            return false;
        }

        return TryDeserializeContract(path, ContractBytes, error, out contract) &&
               TryCheckInvariantsSupported(path, FormatVersion, contract, error);
    }

    private static bool IsSupportedFormatVersion(string formatVersion)
        => string.Equals(formatVersion, ContractEnvelope.InvariantFreeFormatVersion, StringComparison.Ordinal) ||
           string.Equals(formatVersion, ContractEnvelope.CurrentFormatVersion, StringComparison.Ordinal);

    private static bool TryDeserializeContract(string path, byte[] contractBytes, TextWriter error, out AssemblyContract contract)
    {
        try
        {
            AssemblyContract? Deserialized = JsonSerializer.Deserialize(contractBytes, DataModelJsonContext.Default.AssemblyContract);
            Debug.Assert(Deserialized is not null, "The envelope only accepts a JSON object as the contract, and an object is never deserialized to null.");

            contract = Deserialized;
            return true;
        }
        catch (JsonException args)
        {
            error.WriteLine($"File '{path}' cannot be deserialized: {args.Message}");
            contract = AssemblyContract.Empty;
            return false;
        }
    }

    private static bool TryWriteResource(string resourceVersionPath, AssemblyContract contract, TextWriter error)
    {
        string ResourceFilePath = Path.Combine(resourceVersionPath, ResourceFileName);

        try
        {
            _ = Directory.CreateDirectory(resourceVersionPath);

            using FileStream Output = new(ResourceFilePath, FileMode.CreateNew, FileAccess.Write);
            ContractSerializer.WriteAssemblyContract(Output, contract, out _);
            return true;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            error.WriteLine($"Unable to write the file '{ResourceFilePath}': {args.Message}");
            return false;
        }
    }
}
