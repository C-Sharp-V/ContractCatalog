namespace CSharpV.Contracts.Catalog.Packer;

using System;
using System.Diagnostics;
using System.Text.Json;

/// <summary>
/// Reads the envelope of a code contract file, which holds the serialized code contract and the version of the file format.
/// </summary>
internal static class ContractEnvelope
{
    /// <summary>
    /// The current version of the file format, and the only supported one, whose code contract follows version 7.0 of the data model.
    /// </summary>
    internal const string CurrentFormatVersion = "3.0";

    /// <summary>
    /// Reads an envelope.
    /// </summary>
    /// <param name="content">The content of the code contract file, with or without a UTF-8 byte order mark.</param>
    /// <param name="formatVersion">The format version read from the envelope, not checked, if the content is a valid envelope.</param>
    /// <param name="contract">The original bytes of the serialized code contract, if the content is a valid envelope.</param>
    /// <returns><see langword="true"/> if the content is a valid envelope; otherwise, <see langword="false"/>.</returns>
    internal static bool TryRead(ReadOnlySpan<byte> content, out string formatVersion, out byte[] contract)
    {
        ReadOnlySpan<byte> Json = content.StartsWith(Utf8ByteOrderMark) ? content[Utf8ByteOrderMark.Length..] : content;

        try
        {
            return TryReadEnvelope(Json, out formatVersion, out contract);
        }
        catch (JsonException)
        {
            // Stryker disable once string : the format version is not read when the method returns false.
            formatVersion = string.Empty;
            contract = [];
            return false;
        }
    }

    private static bool TryReadEnvelope(ReadOnlySpan<byte> json, out string formatVersion, out byte[] contract)
    {
        Utf8JsonReader Reader = new(json);

        // Stryker disable once bitwise : a content that does not start with an object has no properties, so the method still returns false.
        bool IsStartObject = Reader.Read() & Reader.TokenType == JsonTokenType.StartObject;
        if (IsStartObject)
        {
            string? FoundVersion = null;
            byte[]? FoundContract = null;

            TryReadProperties(ref Reader, json, ref FoundVersion, ref FoundContract);

            if (!Reader.Read() && FoundVersion is not null && FoundContract is not null)
            {
                formatVersion = FoundVersion;
                contract = FoundContract;
                return true;
            }
        }

        // Stryker disable once string : the format version is not read when the method returns false.
        formatVersion = string.Empty;
        contract = [];
        return false;
    }

    private static void TryReadProperties(ref Utf8JsonReader reader, ReadOnlySpan<byte> json, ref string? formatVersion, ref byte[]? contract)
    {
        ReadToken(ref reader);

        while (reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals(FormatVersionName))
            {
                if (formatVersion is not null || !ReadValue(ref reader, JsonTokenType.String))
                    return;

                string? Value = reader.GetString();
                Debug.Assert(Value is not null, "GetString returns null only for a null token, and the token was checked to be a string.");

                formatVersion = Value;
            }
            else if (reader.ValueTextEquals(ContractName))
            {
                if (contract is not null || !ReadValue(ref reader, JsonTokenType.StartObject))
                    return;

                int Start = (int)reader.TokenStartIndex;
                reader.Skip();
                contract = json[Start..(int)reader.BytesConsumed].ToArray();
            }

            ReadToken(ref reader);
        }
    }

    private static bool ReadValue(ref Utf8JsonReader reader, JsonTokenType expectedType)
    {
        ReadToken(ref reader);
        return reader.TokenType == expectedType;
    }

    private static void ReadToken(ref Utf8JsonReader reader)
    {
        bool HasToken = reader.Read();
        Debug.Assert(HasToken, "Inside an object, Read throws a JsonException at the end of the input instead of returning false, because the reader is given the final block.");
    }

    private static ReadOnlySpan<byte> Utf8ByteOrderMark => [0xEF, 0xBB, 0xBF];

    private static ReadOnlySpan<byte> FormatVersionName => "FormatVersion"u8;

    private static ReadOnlySpan<byte> ContractName => "Contract"u8;
}
