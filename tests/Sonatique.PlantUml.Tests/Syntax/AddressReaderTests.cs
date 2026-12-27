using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Syntax;

/// <summary>
///     Unit tests for the <c>AddressReader</c> unit: the forms of an address in double brackets, as PlantUML draws them.
/// </summary>
public class AddressReaderTests
{
    /// <summary>
    ///     Validates every form: the address, the label as written, and the place after the brackets.
    /// </summary>
    /// <param name="text">The text, which starts with the address.</param>
    /// <param name="address">The expected address.</param>
    /// <param name="label">The expected label.</param>
    /// <param name="rest">The expected text after the address.</param>
    [Theory]
    [InlineData("[[http://a.b]] x", "http://a.b", null, " x")]
    [InlineData("[[ http://a.b ]]", "http://a.b", null, "")]
    [InlineData("[[http://a.b a label]] x", "http://a.b", "a label", " x")]
    [InlineData("[[http://a.b label  ]]", "http://a.b", "label  ", "")]
    [InlineData("[[http://a.b **b** <u>u</u>]]", "http://a.b", "**b** <u>u</u>", "")]
    [InlineData("[[http://a.b{tip}]]", "http://a.b", null, "")]
    [InlineData("[[http://a.b{tip} label]]", "http://a.b", "label", "")]
    [InlineData("[[http://a.b {a tip} label]]", "http://a.b", "label", "")]
    [InlineData("[[http://a.b{a [b] ]] c} label]]", "http://a.b", "label", "")]
    [InlineData("[[http://a.b{a {b} c}]]", "http://a.b", null, "")]
    [InlineData("[[http://a.b{tip}label]]", "http://a.b{tip}label", null, "")]
    [InlineData("[[http://a.b/{id}/c]]", "http://a.b/{id}/c", null, "")]
    [InlineData("[[http://a.b/{id}/c{tip} label]]", "http://a.b/{id}/c", "label", "")]
    [InlineData("[[{tip}]] x", "", null, " x")]
    [InlineData("[[{tip} label]]", "", "label", "")]
    [InlineData("[[{tip}label]]", "", "label", "")]
    [InlineData("[[\"a b\" label]]", "a b", "label", "")]
    [InlineData("[[\"a [b]\"{tip}]]", "a [b]", null, "")]
    [InlineData("[[\u201Ca b\u201D label]]", "a b", "label", "")]
    [InlineData("[[http://a.b \"quoted\"]]", "http://a.b", "\"quoted\"", "")]
    [InlineData("[[[http://a.b]]] x", "http://a.b", null, " x")]
    [InlineData("[[[http://a.b{tip} label]]]", "http://a.b", "label", "")]
    [InlineData("[[a]]]", "a", null, "]")]
    public void PlantUmlAddressReader_TryRead_Address_GivesItsParts(string text, string address, string? label, string rest)
    {
        // Arrange: the place in the text is the caller's
        var index = 2;

        // Act
        var read = AddressReader.TryRead("x " + text, ref index, out var readAddress, out var readLabel);

        // Assert
        Assert.True(read);
        Assert.Equal((address, label), (readAddress, readLabel));
        Assert.Equal(rest, ("x " + text)[index..]);
    }

    /// <summary>
    ///     Validates that two addresses in a line are two, also with tips. PlantUML joins them and loses the text between
    ///     them.
    /// </summary>
    [Fact]
    public void PlantUmlAddressReader_TryRead_TipsInTwoAddresses_KeepsThemApart()
    {
        // Arrange
        const string text = "[[http://a.b{x} one]] and [[http://c.d{y}]]";
        var index = 0;

        // Act
        var read = AddressReader.TryRead(text, ref index, out var address, out var label);

        // Assert
        Assert.True(read);
        Assert.Equal(("http://a.b", "one"), (address, label));
        Assert.Equal(" and [[http://c.d{y}]]", text[index..]);
    }

    /// <summary>
    ///     Validates that other brackets are no address, and that the place in the text stays.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("[")]
    [InlineData("[[")]
    [InlineData("[[]]")]
    [InlineData("[[ ]]")]
    [InlineData("[a]")]
    [InlineData("[[a")]
    [InlineData("[[a]")]
    [InlineData("[[a b")]
    [InlineData("[[a{")]
    [InlineData("[[a{b")]
    [InlineData("[[a b]c]]")]
    [InlineData("[[a[b]]")]
    [InlineData("[[a\"b]]")]
    [InlineData("[[\"a]]")]
    [InlineData("[[\"\"]]")]
    [InlineData("[[http://a.b  two blanks]]")]
    [InlineData("[[[a]] ]")]
    [InlineData("[[[a]]")]
    [InlineData("[[[[a]]]]")]
    public void PlantUmlAddressReader_TryRead_OtherBrackets_IsNoAddress(string text)
    {
        // Arrange
        var index = 0;

        // Act
        var read = AddressReader.TryRead(text, ref index, out _, out _);

        // Assert
        Assert.False(read);
        Assert.Equal(0, index);
    }
}
