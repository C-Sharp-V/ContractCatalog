namespace CSharpV.Contracts.Catalog.Test;

using System.IO;

// A stream that can be opened, but throws when it is read.
internal sealed class UnreadableStream : MemoryStream
{
    public override int Read(byte[] buffer, int offset, int count)
        => throw new IOException("The stream cannot be read.");
}
