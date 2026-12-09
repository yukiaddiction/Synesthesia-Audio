using System.Text;
using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class TextEncodingDetectorTests
{
    static TextEncodingDetectorTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    [Fact]
    public void Decodes_utf8_with_and_without_bom()
    {
        const string sample = "台本：おやすみボイス (English line)";

        var plain = TextEncodingDetector.Decode(Encoding.UTF8.GetBytes(sample));
        Assert.Equal("UTF-8", plain.EncodingName);
        Assert.Equal(sample, plain.Text);

        var withBom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(sample)).ToArray();
        var bomDecoded = TextEncodingDetector.Decode(withBom);
        Assert.Equal("UTF-8", bomDecoded.EncodingName);
        Assert.Equal(sample, bomDecoded.Text);
    }

    [Fact]
    public void Decodes_utf16_le_and_be_with_bom()
    {
        const string sample = "耳かき ASMR";

        var le = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(sample)).ToArray();
        var leResult = TextEncodingDetector.Decode(le);
        Assert.Equal("UTF-16 LE", leResult.EncodingName);
        Assert.Equal(sample, leResult.Text);

        var be = new byte[] { 0xFE, 0xFF }.Concat(Encoding.BigEndianUnicode.GetBytes(sample)).ToArray();
        var beResult = TextEncodingDetector.Decode(be);
        Assert.Equal("UTF-16 BE", beResult.EncodingName);
        Assert.Equal(sample, beResult.Text);
    }

    [Fact]
    public void Auto_detects_shift_jis_japanese_script_bytes()
    {
        const string sample = "シーン01：雨の夜にささやく台本";
        var sjisBytes = Encoding.GetEncoding(932).GetBytes(sample);

        var result = TextEncodingDetector.Decode(sjisBytes);

        Assert.Equal("Shift-JIS", result.EncodingName);
        Assert.Equal(sample, result.Text);
    }

    [Fact]
    public void Handles_empty_and_null_safely()
    {
        Assert.Equal(string.Empty, TextEncodingDetector.Decode(null).Text);
        Assert.Equal(string.Empty, TextEncodingDetector.Decode(Array.Empty<byte>()).Text);
    }
}
