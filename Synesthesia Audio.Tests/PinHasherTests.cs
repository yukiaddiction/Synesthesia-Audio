using Synesthesia_Audio.Core;

namespace Synesthesia_Audio.Tests;

public sealed class PinHasherTests
{
    [Theory]
    [InlineData("1234", true)]
    [InlineData("000000", true)]
    [InlineData("123456789012", true)]
    [InlineData("123", false)]
    [InlineData("1234567890123", false)]
    [InlineData("12a4", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Pin_validation_enforces_4_to_12_digits(string? pin, bool expected)
    {
        Assert.Equal(expected, PinHasher.IsValidPin(pin));
    }

    [Fact]
    public void Hash_and_verify_round_trips_and_rejects_wrong_pins()
    {
        var hash = PinHasher.Hash("2580", iterations: 10_000);

        Assert.StartsWith("v1:10000:", hash);
        Assert.DoesNotContain("2580", hash);
        Assert.True(PinHasher.Verify("2580", hash));
        Assert.False(PinHasher.Verify("2581", hash));
        Assert.False(PinHasher.Verify("", hash));
        Assert.False(PinHasher.Verify(null, hash));
    }

    [Fact]
    public void Same_pin_produces_distinct_salted_hashes()
    {
        var first = PinHasher.Hash("1357", iterations: 10_000);
        var second = PinHasher.Hash("1357", iterations: 10_000);

        Assert.NotEqual(first, second);
        Assert.True(PinHasher.Verify("1357", first));
        Assert.True(PinHasher.Verify("1357", second));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("plaintext")]
    [InlineData("v2:10000:AAAA:BBBB")]
    [InlineData("v1:100:AAAA:BBBB")]
    [InlineData("v1:10000:not-base64!:BBBB")]
    public void Malformed_stored_hashes_fail_safely(string? stored)
    {
        Assert.False(PinHasher.Verify("1234", stored));
    }
}
