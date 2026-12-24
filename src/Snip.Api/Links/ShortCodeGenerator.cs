using System.Security.Cryptography;

namespace Snip.Api.Links;

public interface IShortCodeGenerator
{
    string Generate();
}

/// <summary>
/// Random Base62 codes. Chosen over a Base62-encoded database sequence because the codes
/// can't be enumerated (aaaa1, aaaa2, ...) and don't leak how many links exist.
/// 62^7 is about 3.5 trillion combinations, so collisions are rare; the service retries on one.
/// </summary>
public sealed class ShortCodeGenerator : IShortCodeGenerator
{
    public const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    public const int DefaultLength = 7;

    private readonly int _length;

    public ShortCodeGenerator(int length = DefaultLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 4);
        _length = length;
    }

    // RandomNumberGenerator.GetString picks each character uniformly (no modulo bias).
    public string Generate() => RandomNumberGenerator.GetString(Alphabet, _length);
}
