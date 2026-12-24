using Snip.Api.Links;

namespace Snip.UnitTests.Fakes;

/// <summary>Returns the given codes in order, so tests can force collisions.</summary>
public sealed class SequenceCodeGenerator(params string[] codes) : IShortCodeGenerator
{
    private int _next;

    public string Generate() => codes[Math.Min(_next++, codes.Length - 1)];
}
