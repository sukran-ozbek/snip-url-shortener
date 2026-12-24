using Snip.Api.Links;

namespace Snip.UnitTests;

public class ShortCodeGeneratorTests
{
    [Fact]
    public void Generate_returns_a_seven_character_base62_code_by_default()
    {
        var code = new ShortCodeGenerator().Generate();

        code.Should().HaveLength(ShortCodeGenerator.DefaultLength);
        code.Should().MatchRegex("^[0-9A-Za-z]+$");
    }

    [Fact]
    public void Generate_respects_a_custom_length()
    {
        new ShortCodeGenerator(10).Generate().Should().HaveLength(10);
    }

    [Fact]
    public void Lengths_shorter_than_four_are_rejected()
    {
        var create = () => new ShortCodeGenerator(3);

        create.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Generated_codes_do_not_repeat_in_practice()
    {
        var generator = new ShortCodeGenerator();

        var codes = Enumerable.Range(0, 10_000).Select(_ => generator.Generate()).ToList();

        codes.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Generated_codes_use_the_whole_alphabet()
    {
        var generator = new ShortCodeGenerator();

        var seen = Enumerable.Range(0, 2_000).SelectMany(_ => generator.Generate()).ToHashSet();

        seen.Should().BeEquivalentTo(ShortCodeGenerator.Alphabet.ToHashSet());
    }
}
