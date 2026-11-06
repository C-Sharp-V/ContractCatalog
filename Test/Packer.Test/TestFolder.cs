namespace CSharpV.Contracts.Catalog.Packer.Test;

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using CSharpV.Models;

internal sealed class TestFolder : IDisposable
{
    #region Properties
    public string Root { get; } = CreateRoot();

    public string SourcePath => Path.Combine(Root, "Source");

    public string ResourcePath => Path.Combine(Root, "Resources");
    #endregion

    public string CreateSourceDirectory(params ReadOnlySpan<string> partList)
        => Directory.CreateDirectory(Path.Combine([SourcePath, .. partList])).FullName;

    public string WriteSourceText(string assemblyName, string versionName, string fileName, string content)
    {
        string FilePath = Path.Combine(CreateSourceDirectory(assemblyName, versionName), fileName);
        File.WriteAllText(FilePath, content, Sample.Utf8NoBom);
        return FilePath;
    }

    public string WriteSourceBytes(string assemblyName, string versionName, string fileName, byte[] content)
    {
        string FilePath = Path.Combine(CreateSourceDirectory(assemblyName, versionName), fileName);
        File.WriteAllBytes(FilePath, content);
        return FilePath;
    }

    public string WriteEnvelope(string assemblyName, string versionName, string envelope)
        => WriteSourceText(assemblyName, versionName, Program.ContractFileName, envelope);

    public string WriteContract(AssemblyContract contract, string formatVersion = Sample.FormatVersion)
        => WriteEnvelope(contract.Name, contract.Version, Sample.Envelope(contract, formatVersion));

    public string GetResourceFilePath(string assemblyName, string versionName)
        => Path.Combine(ResourcePath, assemblyName, versionName, Program.ResourceFileName);

    // On Windows, a directory is case-insensitive unless this attribute is set. Other systems are left as they are, and the caller checks the result.
    public bool TryMakeSourceCaseSensitive()
    {
        if (!OperatingSystem.IsWindows())
            return true;

        ProcessStartInfo StartInfo = new("fsutil.exe", ["file", "setCaseSensitiveInfo", SourcePath, "enable"])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        try
        {
            using Process? Fsutil = Process.Start(StartInfo);
            if (Fsutil is null)
                return false;

            _ = Fsutil.StandardOutput.ReadToEnd();
            _ = Fsutil.StandardError.ReadToEnd();
            Fsutil.WaitForExit();
            return Fsutil.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    public void Dispose()
        => Directory.Delete(Root, recursive: true);

    private static string CreateRoot()
    {
        string RootPath = Path.Combine(Path.GetTempPath(), "Packer.Test", Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(Path.Combine(RootPath, "Source"));
        return RootPath;
    }
}
