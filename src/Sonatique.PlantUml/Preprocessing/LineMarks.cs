// Portions derived from PlantUML (MIT); see NOTICES.md
namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The characters of the private area that functions such as <c>%newline()</c> put into a text. The text layout reads
///     them; none of them is drawn.
/// </summary>
internal static class LineMarks
{
    /// <summary>The end of a line: <c>%newline()</c>.</summary>
    public const char Newline = '\uE100';

    /// <summary>The end of a line that stands at the left: <c>%left_align()</c>.</summary>
    public const char NewlineLeft = '\uE101';

    /// <summary>The end of a line that stands at the right: <c>%right_align()</c>.</summary>
    public const char NewlineRight = '\uE102';

    /// <summary>The end of a line of the diagram's text: <c>%breakline()</c>.</summary>
    public const char Breakline = '\uE103';

    /// <summary>A backslash that starts no escape: <c>%backslash()</c>.</summary>
    public const char Backslash = '\uE110';

    /// <summary>A tab: <c>%tab()</c>.</summary>
    public const char Tab = '\uE111';

    /// <summary>The four marks that end a line.</summary>
    public static readonly char[] LineEnds = [Newline, NewlineLeft, NewlineRight, Breakline];

    /// <summary>
    ///     Decides whether a character is a mark that ends a line.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a mark of the four.</returns>
    public static bool IsLineEnd(char c) => c is >= Newline and <= Breakline;

    /// <summary>
    ///     Writes a text for a reader outside the drawing, as in a message or a title.
    /// </summary>
    /// <param name="text">The text; in one of several lines a carriage return can stand before a mark.</param>
    /// <returns>The text with <c>\n</c>, <c>\l</c>, <c>\r</c>, <c>\</c>, and a blank in place of the marks.</returns>
    public static string Shown(string text) => text
        .Replace("\r", string.Empty, StringComparison.Ordinal)
        .Replace(Newline.ToString(), "\\n", StringComparison.Ordinal)
        .Replace(NewlineLeft.ToString(), "\\l", StringComparison.Ordinal)
        .Replace(NewlineRight.ToString(), "\\r", StringComparison.Ordinal)
        .Replace(Breakline.ToString(), "\\n", StringComparison.Ordinal)
        .Replace(Backslash, '\\')
        .Replace(Tab, ' ');
}
