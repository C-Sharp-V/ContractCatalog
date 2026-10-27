namespace CSharpV.Contracts.Catalog.ReaderWriter;

/// <summary>
/// Serializes and deserializes assembly contracts to and from a binary format.
/// </summary>
internal static partial class ContractSerializer
{
    private const int NullMarker = 0;
    private const int NotNullMarker = -1;
    private const int Alignment = 4;

    private static int GetPaddingLength(int size)
        => (Alignment - (size % Alignment)) % Alignment;
}
