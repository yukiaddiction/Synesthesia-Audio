using System.Text;

namespace Synesthesia_Audio.Core;

public readonly record struct TextDecodeResult(string Text, string EncodingName);

/// <summary>
/// Per-file encoding auto-detector for Japanese/English voice-work scripts and subtitles.
/// Detects BOM (UTF-8 / UTF-16 LE / UTF-16 BE), validates strict UTF-8, then falls back to Shift-JIS (CP932).
/// </summary>
public static class TextEncodingDetector
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly Encoding StrictShiftJis;
    private static readonly Encoding LenientShiftJis;

    static TextEncodingDetector()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        StrictShiftJis = Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        LenientShiftJis = Encoding.GetEncoding(932);
    }

    public static TextDecodeResult Decode(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0)
            return new TextDecodeResult(string.Empty, "UTF-8");

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return new TextDecodeResult(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), "UTF-8");

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return new TextDecodeResult(Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), "UTF-16 LE");

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return new TextDecodeResult(Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2), "UTF-16 BE");

        try
        {
            return new TextDecodeResult(StrictUtf8.GetString(bytes), "UTF-8");
        }
        catch (DecoderFallbackException) { }

        try
        {
            return new TextDecodeResult(StrictShiftJis.GetString(bytes), "Shift-JIS");
        }
        catch (DecoderFallbackException) { }

        return new TextDecodeResult(LenientShiftJis.GetString(bytes), "Shift-JIS");
    }
}
