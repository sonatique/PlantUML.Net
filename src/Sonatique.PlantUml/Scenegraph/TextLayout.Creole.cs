// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>
///     A piece of a line with one style, before it is measured.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Font">The font.</param>
/// <param name="Color">The color.</param>
/// <param name="Underline">Whether the piece is underlined.</param>
/// <param name="Strike">Whether the piece is struck through.</param>
internal sealed record CreolePiece(string Text, SceneFont Font, Rgba32 Color, bool Underline, bool Strike)
{
    /// <summary>
    ///     Gets a value indicating whether the piece has a wave below it.
    /// </summary>
    public bool Wave { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the piece has a box behind it.
    /// </summary>
    public bool Back { get; init; }

    /// <summary>
    ///     Gets the one color that the underline, the strike, the wave and the box share, as in PlantUML, or null.
    /// </summary>
    public Rgba32? MarkColor { get; init; }

    /// <summary>
    ///     Gets how far the bottom of the piece is above the bottom of the line; negative below it.
    /// </summary>
    public double Rise { get; init; }

    /// <summary>
    ///     Gets the width of a gap without text, or null for a text.
    /// </summary>
    public double? Gap { get; init; }

    /// <summary>
    ///     Gets the icon that the piece is, or null for a text.
    /// </summary>
    public CreoleIcon? Icon { get; init; }

    /// <summary>
    ///     Gets the lines of the label of an address that is more than one text, or null.
    /// </summary>
    public List<List<CreolePiece>>? Label { get; init; }

    /// <summary>
    ///     Gets the width of the piece.
    /// </summary>
    public double Width => Gap ?? Icon?.Width ?? Label?.Max(line => line.Sum(p => p.Width)) ?? TextLayout.WidthOf(Text, Font);
}

/// <summary>
///     An icon in a line.
/// </summary>
/// <param name="Shape">The icon, with the top left corner of its box at zero.</param>
/// <param name="Width">The width of its box.</param>
/// <param name="Height">The height of its box.</param>
/// <param name="Rise">How far the bottom of its box is above the bottom of the line.</param>
internal sealed record CreoleIcon(ScenePath Shape, double Width, double Height, double Rise)
{
    /// <summary>
    ///     Gets the icon at a place, and its box, which is not drawn but which PlantUML counts as a part of the picture.
    /// </summary>
    /// <param name="x">The left of the box.</param>
    /// <param name="y">The top of the box.</param>
    /// <returns>The two items.</returns>
    public IEnumerable<SceneItem> At(double x, double y) =>
        [new ScenePath(SceneShapes.Rect(x, y, Width, Height)) { Role = Shape.Role }, ScenePage.Translate(Shape, x, y)];
}

/// <content>
///     The creole markup subset: <c>**bold**</c>, <c>//italic//</c>, <c>""mono""</c>, <c>__underline__</c>,
///     <c>--strike--</c>, <c>~~wave~~</c>, the tags <c>&lt;b&gt;</c>, <c>&lt;i&gt;</c>, <c>&lt;u&gt;</c>, <c>&lt;s&gt;</c>,
///     <c>&lt;w&gt;</c>, <c>&lt;back:x&gt;</c>, <c>&lt;plain&gt;</c>, <c>&lt;sup&gt;</c>, <c>&lt;sub&gt;</c>,
///     <c>&lt;color:x&gt;</c>, <c>&lt;size:n&gt;</c>, <c>&lt;font:x&gt;</c> and <c>&lt;space:n&gt;</c>, addresses in double
///     brackets, the characters <c>&lt;U+XXXX&gt;</c> and <c>&amp;#n;</c>, the icons <c>&lt;&amp;name&gt;</c>, the
///     <c>~</c> escape, and the tags <c>&lt;l&gt;</c>, <c>&lt;c&gt;</c> and <c>&lt;r&gt;</c> that align a line.
/// </content>
internal sealed partial class TextLayout
{
    /// <summary>The characters that a tilde escapes, and the tilde itself, which a backslash escapes.</summary>
    private const string Escaped = "\"#*-./<[]_~";

    /// <summary>
    ///     The first of the noncharacters that stand for the <see cref="Escaped"/> ones while the marks are read.
    /// </summary>
    private const char Hidden = '\uFDD0';

    /// <summary>The last of these noncharacters.</summary>
    private const char LastHidden = '\uFDDA';

    /// <summary>
    ///     Reads the tag of an icon (<c>&lt;&amp;name&gt;</c>), a sprite (<c>&lt;$name&gt;</c>), or an emoji
    ///     (<c>&lt;:name:&gt;</c>), as PlantUML: with a color before its name, and a scale and a color after it.
    /// </summary>
    [GeneratedRegex(@"\G<(?<before>#[A-Za-z0-9_]+)?(?:&(?<icon>[-A-Za-z0-9_]+)|\$[-\p{L}0-9_/]+|:[0-9a-z][0-9a-z_]*:)[{,]?(?:(?:scale=|\*)(?<scale>[0-9.]+))?(?:,?color[= :](?<after>#[0-9a-f]{1,8}|[a-z0-9_]+))?\}?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PictureTag();

    /// <summary>
    ///     Reads a color; as in PlantUML, one that is not known is white.
    /// </summary>
    /// <param name="value">The color as written.</param>
    /// <returns>The color.</returns>
    private static Rgba32 ColorOrWhite(string value) => SkinParams.TryParseColor(value, out var color) ? color : new Rgba32(255, 255, 255, 255);

    /// <summary>
    ///     Parses the creole markup of one line into styled pieces. A pair such as <c>**</c> is markup only when its
    ///     closing pair follows in the line, and text otherwise. As in PlantUML, the slashes of an address are such a pair
    ///     too: with two addresses in a line, the text between them is italic. Only an address in double brackets keeps its
    ///     slashes; it is drawn as its label, blue and underlined, and never as a link. A tag without its closing tag goes
    ///     on to the end of the line, and a closing tag without its tag is text.
    /// </summary>
    /// <remarks>
    ///     Markup outside the subset (images, sprites, emoji, and formulas) is remembered in <see cref="Unsupported"/>,
    ///     which ends the layout. The parser is used by one layout on one thread.
    /// </remarks>
    /// <param name="font">The base font.</param>
    /// <param name="color">The base color.</param>
    /// <param name="underscores">Whether two underscores are a pair that underlines.</param>
    private sealed class CreoleParser(SceneFont font, Rgba32 color, bool underscores)
    {
        /// <summary>The longest tag that is read, in characters.</summary>
        private const int MaxTagLength = 64;

        /// <summary>The largest font size a size tag may set, in pixels.</summary>
        private const int MaxSize = 500;

        /// <summary>The largest scale of an icon; a larger one makes it wider than any picture that is drawn.</summary>
        private const double MaxScale = 100_000;

        /// <summary>The color of an address.</summary>
        private static readonly Rgba32 LinkColor = new(0, 0, 255, 255);

        /// <summary>The tags that align a line.</summary>
        private static readonly (string Tag, TextAlign Align)[] AlignTags =
        [
            ("<l>", TextAlign.Left), ("<left>", TextAlign.Left), ("<c>", TextAlign.Center), ("<center>", TextAlign.Center),
            ("<r>", TextAlign.Right), ("<right>", TextAlign.Right),
        ];

        /// <summary>The tags that end a struck text.</summary>
        private static readonly string[] StrikeClosers = ["</s>", "</strike>", "</del>"];

        /// <summary>The pieces of the line being parsed.</summary>
        private readonly List<CreolePiece> _pieces = [];

        /// <summary>The text of the piece being built.</summary>
        private readonly StringBuilder _text = new();

        /// <summary>
        ///     The parts of the line around the one that is read, innermost last: where the outer part ends, where reading
        ///     goes on in it, and its style. A list instead of recursion, because tags may be nested as deep as the line is
        ///     long.
        /// </summary>
        private readonly Stack<(int End, int Next, CreolePiece Style)> _outer = new();

        /// <summary>The style of the text that is read, as a piece without its text.</summary>
        private CreolePiece _style = new(string.Empty, font, color, false, false);

        /// <summary>
        ///     The font of a heading, or null: what it adds to the size of its text, it adds again to the text of every mark
        ///     in it, and it makes each bold or italic again.
        /// </summary>
        private SceneFont? _heading;

        /// <summary>Whether a tag can align the line here: only at its start and at the start of a part inside it.</summary>
        private bool _isStart;

        /// <summary>
        ///     Gets the alignment of the line that was read last, or null when it has no tag for it.
        /// </summary>
        public TextAlign? Align { get; private set; }

        /// <summary>
        ///     Gets the first markup outside the subset that was met, or null.
        /// </summary>
        public string? Unsupported { get; private set; }

        /// <summary>
        ///     Remembers markup outside the subset.
        /// </summary>
        /// <param name="markup">The markup.</param>
        public void Refuse(string markup) => Unsupported ??= DiagramDetector.Shorten(Decode(markup));

        /// <summary>
        ///     Parses one line.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="lineFont">The font of the line, or null for the base font.</param>
        /// <param name="hasAlign">Whether a tag at the start of the line can align it.</param>
        /// <returns>The pieces of the line.</returns>
        public List<CreolePiece> Parse(string line, SceneFont? lineFont = null, bool hasAlign = true)
        {
            (Align, _isStart) = (null, hasAlign);
            _pieces.Clear();
            _style = new CreolePiece(string.Empty, lineFont ?? font, color, false, false);
            _heading = _style.Font == font ? null : _style.Font;
            line = Hide(line);
            var (i, end) = (0, line.Length);
            while (i < end || _outer.Count > 0)
            {
                if (i < end)
                {
                    i = Step(line, i, ref end);
                    continue;
                }

                Flush();
                (end, i, _style) = _outer.Pop();
                _isStart = false;
            }

            Flush();
            return [.. _pieces];
        }

        /// <summary>
        ///     Starts to read an inner part of the line in its own style.
        /// </summary>
        /// <param name="style">The style of the part.</param>
        /// <param name="next">The position after the part and its closing mark.</param>
        /// <param name="close">The end of the part.</param>
        /// <param name="end">The end of the part being read; receives the end of the inner one.</param>
        private void Enter(CreolePiece style, int next, int close, ref int end)
        {
            Flush();
            _outer.Push((end, next, _style));
            var inner = style.Font;
            _style = _heading is null
                ? style
                : style with { Font = inner with { Size = inner.Size + _heading.Size - font.Size, Bold = inner.Bold || _heading.Bold, Italic = inner.Italic || _heading.Italic } };
            end = close;
            _isStart = true;
        }

        /// <summary>
        ///     Reads the markup at a position.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position.</param>
        /// <param name="end">The position after the part being read; changes where an inner part starts.</param>
        /// <returns>The position after what was read.</returns>
        private int Step(string line, int i, ref int end)
        {
            var c = line[i];
            var next = i + 1 < end ? line[i + 1] : '\0';
            var (isStart, last) = (_isStart, end);
            _isStart = false;
            if (isStart && c == '<' && Array.Find(AlignTags, t => line.AsSpan(i, last - i).StartsWith(t.Tag)) is { Tag: { } tag } found)
            {
                Align = found.Align;
                return i + tag.Length;
            }

            // Of three brackets, the first is text
            var after = 0;
            if (c == '[' && next == '[' && (i + 2 == end || line[i + 2] != '[') &&
                AddressReader.TryRead(line[i..end], ref after, out var address, out var label))
            {
                AddLabel(label ?? address);
                return i + after;
            }

            if (c == next && (c is '*' or '/' or '"' or '-' or '~' || (c == '_' && underscores)) && ClosingPair(line, i, end) is var close and > 0)
            {
                Enter(StyleOf(c), close + 2, close, ref end);
                return i + 2;
            }

            if (c == '<' && TryTag(line, i, ref end, out after))
            {
                return after;
            }

            _text.Append(c);
            return i + 1;
        }

        /// <summary>
        ///     Hides the escaped characters of a line, so that they start and end no mark. Before any other character a
        ///     tilde is text (<c>~5 ms</c>), and so is that character.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <returns>The line, with noncharacters for the escaped characters.</returns>
        private static string Hide(string line)
        {
            if (!line.Contains('~'))
            {
                return line;
            }

            var result = new StringBuilder(line.Length);
            for (var i = 0; i < line.Length; i++)
            {
                var (c, next) = (line[i], i + 1 < line.Length ? line[i + 1] : '\0');
                var escaped = c == '\\' ? (next == '~' ? next : '\0') : c == '~' && next != '~' ? next : '\0';
                if (Escaped.IndexOf(escaped) is var index and >= 0)
                {
                    result.Append((char)(Hidden + index));
                    i++;
                    continue;
                }

                result.Append(c);
                if (c == '~' && i + 1 < line.Length)
                {
                    result.Append(next);
                    i++;
                }
            }

            return result.ToString();
        }

        /// <summary>
        ///     Gets a text as it is drawn: with its escaped characters, and then a tab for <c>\t</c>, the characters
        ///     written by their number, and the backslashes and tabs of functions. They are read after the marks, and so are
        ///     never a part of one.
        /// </summary>
        /// <param name="text">The text without marks.</param>
        /// <returns>The text to draw.</returns>
        private static string Decode(string text)
        {
            var result = new StringBuilder(text.Length);
            text = string.Concat(text.Select(c => c is >= Hidden and <= LastHidden ? Escaped[c - Hidden] : c));
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '\\' && i + 1 < text.Length && text[i + 1] == 't')
                {
                    result.Append('\t');
                    i++;
                }
                else if (c is '<' or '&' && NumberAt(text, i, out var code) is var length and > 0)
                {
                    // Not a line of its own, as a line feed in a label is
                    result.Append(code is '\n' or '\r' or (>= LineMarks.Newline and <= LineMarks.Breakline) ? " " : char.ConvertFromUtf32(code));
                    i += length - 1;
                }
                else
                {
                    result.Append(c);
                }
            }

            return result.Replace(LineMarks.Backslash, '\\').Replace(LineMarks.Tab, '\t').ToString();
        }

        /// <summary>
        ///     Reads a character written by its number: <c>&lt;U+221E&gt;</c> with four or five digits, or
        ///     <c>&amp;#8734;</c>.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="i">The position.</param>
        /// <param name="code">Receives the code point.</param>
        /// <returns>The length of what was read, or zero.</returns>
        private static int NumberAt(string text, int i, out int code)
        {
            code = 0;
            var isHex = text[i] == '<';
            var start = i + (isHex ? 3 : 2);
            if (string.CompareOrdinal(text, i, isHex ? "<U+" : "&#", 0, start - i) != 0 || start >= text.Length)
            {
                return 0;
            }

            // The largest number has seven digits
            var length = text.AsSpan(start, Math.Min(8, text.Length - start)).IndexOf(isHex ? '>' : ';');
            var isNumber = length > 0 && (isHex
                ? length is 4 or 5 && int.TryParse(text.AsSpan(start, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code)
                : int.TryParse(text.AsSpan(start, length), NumberStyles.None, CultureInfo.InvariantCulture, out code));
            return isNumber && code > 0 && Rune.IsValid(code) ? start + length + 1 - i : 0;
        }

        /// <summary>
        ///     Adds the label of an address, in which PlantUML reads no marks but pictures. A line break in it makes one
        ///     piece of several lines.
        /// </summary>
        /// <param name="label">The label, or the address when it has none.</param>
        private void AddLabel(string label)
        {
            Flush();
            var style = _style with { Color = LinkColor, Underline = true };
            var lines = new List<List<CreolePiece>>();
            foreach (var source in SplitLines(label, out _) is { Count: > 1 } sources ? sources : [label])
            {
                var (line, start) = (new List<CreolePiece>(), 0);
                for (var i = source.IndexOf('<'); i >= 0; i = source.IndexOf('<', Math.Max(i + 1, start)))
                {
                    if (PictureAt(source, i, source.Length, style, isLabel: true, out var icon) is var length and > 0)
                    {
                        AddPart(source[start..i], icon);
                        start = i + length;
                    }
                }

                AddPart(source[start..], null);
                if (line.Count > 0)
                {
                    lines.Add(line);
                }

                void AddPart(string text, CreolePiece? icon)
                {
                    if (text.Length > 0)
                    {
                        line.Add(TextOf(style, text));
                    }

                    if (icon is not null)
                    {
                        line.Add(icon);
                    }
                }
            }

            _pieces.Add(lines switch
            {
                [] => style,
                [[var single]] => single,
                _ => style with { Label = lines },
            });
        }

        /// <summary>
        ///     Gets the style that a doubled character sets.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <returns>The current style with that style on.</returns>
        private CreolePiece StyleOf(char c) => c switch
        {
            '*' => _style with { Font = _style.Font with { Bold = true } },
            '/' => _style with { Font = _style.Font with { Italic = true } },
            '"' => _style with { Font = _style.Font with { Family = MonospacedFamily } },
            '_' => _style with { Underline = true },
            '~' => _style with { Wave = true },
            _ => _style with { Strike = true },
        };

        /// <summary>
        ///     Finds the pair that closes a pair of markup characters. As in PlantUML, only two pairs of quotes may have
        ///     nothing between them.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position of the pair.</param>
        /// <param name="end">The position after the part being read.</param>
        /// <returns>The position of the closing pair, or -1 when the pair is text.</returns>
        private static int ClosingPair(string line, int i, int end)
        {
            var c = line[i];
            var start = i + 2;
            for (var j = start; j + 1 < end; j++)
            {
                if (line[j] == c && line[j + 1] == c && (j > start || c == '"'))
                {
                    return j;
                }
            }

            return -1;
        }

        /// <summary>
        ///     Reads a tag.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position of the opening bracket.</param>
        /// <param name="end">The position after the part being read; changes where the part of a tag starts.</param>
        /// <param name="after">Receives the position after the tag.</param>
        /// <returns>True when a tag was read.</returns>
        private bool TryTag(string line, int i, ref int end, out int after)
        {
            after = i + PictureAt(line, i, end, _style, isLabel: false, out var icon);
            if (after > i)
            {
                Flush();
                if (icon is not null)
                {
                    _pieces.Add(icon);
                }

                return true;
            }

            var close = line.IndexOf('>', i + 1, Math.Min(end - i - 1, MaxTagLength));
            if (close < 0)
            {
                return false;
            }

            var tag = line[(i + 1)..close];
            var part = line.AsSpan(close + 1, end - close - 1);
            if (tag is "math" or "latex" && part.IndexOf($"</{tag}>", StringComparison.Ordinal) > 0)
            {
                Refuse(line[i..end]);
                return false;
            }

            if (tag.StartsWith("space:", StringComparison.Ordinal) &&
                int.TryParse(tag.AsSpan(6, tag.Length - (tag[^1] == '/' ? 7 : 6)), NumberStyles.None, CultureInfo.InvariantCulture, out var gap))
            {
                Flush();
                _pieces.Add(_style with { Gap = gap });
                after = close + 1;
                return true;
            }

            // As in PlantUML, a style with nothing after it is text: the type parameter in List<S>
            if (StyleTag(tag) is not var (style, minimum, closers) || part.Length < minimum)
            {
                return false;
            }

            // The part goes to the first closing tag, or to the end of the line
            var (length, closer) = (part.Length, 0);
            foreach (var text in closers)
            {
                if (part[..length].IndexOf(text, StringComparison.OrdinalIgnoreCase) is var at && at >= minimum)
                {
                    (length, closer) = (at, text.Length);
                }
            }

            if (closer == 0 && tag is "sup" or "sub")
            {
                return false;
            }

            // Two colors that fade into each other, or none, with which PlantUML fails
            if (style is { Back: true, MarkColor: null })
            {
                Refuse($"<{tag}>");
            }

            after = close + 1;
            Enter(style, after + length + closer, after + length, ref end);
            return true;
        }

        /// <summary>
        ///     Reads an icon, and refuses what draws another picture: an image, a QR code, a sprite, or an emoji.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position of an opening bracket.</param>
        /// <param name="end">The position after the part being read.</param>
        /// <param name="style">The style of the text around it.</param>
        /// <param name="isLabel">Whether it is in the label of an address, which gives it its color.</param>
        /// <param name="icon">Receives the icon, or null: as in PlantUML, an unknown name draws nothing.</param>
        /// <returns>The length of the tag, or zero.</returns>
        private int PictureAt(string line, int i, int end, CreolePiece style, bool isLabel, out CreolePiece? icon)
        {
            icon = null;
            if (PictureTag().Match(line, i, end - i) is { Success: true } tag)
            {
                var (name, scale, before, after) = (tag.Groups["icon"], tag.Groups["scale"], tag.Groups["before"], tag.Groups["after"]);
                var factor = style.Font.Size / 12;
                if (scale.Success)
                {
                    factor *= double.TryParse(scale.ValueSpan, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;
                }

                if (!name.Success || !(factor <= MaxScale))
                {
                    Refuse(tag.Value);
                }
                else if (OpenIconic.TryGet(name.Value, out var outline, out var width, out var height))
                {
                    var iconColor = isLabel ? style.Color : before.Success ? ColorOrWhite(before.Value) : after.Success ? ColorOrWhite(after.Value) : style.Color;
                    var shape = outline.Select(s => s with { X = (s.X * factor) + 1, Y = s.Y * factor, X1 = (s.X1 * factor) + 1, Y1 = s.Y1 * factor, X2 = (s.X2 * factor) + 1, Y2 = s.Y2 * factor });
                    icon = style with { Icon = new CreoleIcon(new ScenePath([.. shape]) { Role = string.Empty, Fill = iconColor }, (width * factor) + 2, height * factor, 3 * factor) };
                }

                return tag.Length;
            }

            // An image may have a long path, or hold the picture itself
            var rest = line.AsSpan(i + 1, end - i - 1);
            var word = rest.StartsWith("img") ? 3 : rest.StartsWith("qrcode") ? 6 : 0;
            var close = word > 0 && rest.Length > word && rest[word] is ':' or ' ' or '\t' ? rest.IndexOf('>') : -1;
            if (close > word + 1)
            {
                Refuse(line.Substring(i, close + 2));
            }

            return 0;
        }

        /// <summary>
        ///     Reads a style tag.
        /// </summary>
        /// <param name="tag">The tag as written, without its brackets.</param>
        /// <returns>The style of the text after the tag, the shortest text that it needs, and the tags that close it; null
        ///     when it is no style tag.</returns>
        private (CreolePiece Style, int Minimum, string[] Closers)? StyleTag(string tag)
        {
            var separator = tag.AsSpan().IndexOfAny(" \t:");
            var name = (separator < 0 ? tag : tag[..separator]).ToLowerInvariant();
            var value = separator < 0 ? null : tag[(separator + 1)..];
            var style = name switch
            {
                "b" when value is null => StyleOf('*'),
                "i" when value is null => StyleOf('/'),
                "plain" when value is null => _style with
                {
                    Font = _style.Font with { Bold = false, Italic = false }, Underline = false, Strike = false, Wave = false, Back = false,
                },
                "u" => StyleOf('_'),
                "s" or "strike" or "del" => StyleOf('-'),
                "w" when tag[0] == 'w' => StyleOf('~'),
                "back" => _style with { Back = true },
                _ => null,
            };
            if (style is not null)
            {
                if (value is not null)
                {
                    var markColor = MarkColorOf(value);
                    if (tag[separator] != ':' || (markColor is null && !(style.Back && IsGradient(value))))
                    {
                        return null;
                    }

                    style = style with { MarkColor = markColor };
                }

                return (style, 1, name is "s" or "strike" or "del" ? StrikeClosers : [$"</{name}>"]);
            }

            if (tag is "sup" or "sub")
            {
                return (_style with { Rise = tag == "sup" ? 6 : -3 }, 1, [$"</{tag}>"]);
            }

            // PlantUML reads the first letter of these only in lowercase
            value = value?.TrimStart(' ', '\t', ':').TrimEnd();
            style = string.IsNullOrEmpty(value) || !char.IsAsciiLetterLower(tag[0]) ? null : name switch
            {
                // An unknown color changes nothing
                "color" when IsWord(value[0] == '#' ? value[1..] : value) =>
                    SkinParams.TryParseColor(value, out var color) ? _style with { Color = color } : _style,
                "size" when SizeOf(value) is { } size => _style with { Font = _style.Font with { Size = size } },
                "font" => FontOf(value),
                _ => null,
            };
            return style is null ? null : (style, 0, [$"</{name}>"]);
        }

        /// <summary>
        ///     Reads what a font tag sets: <c>color=red size=20</c>, or else a family.
        /// </summary>
        /// <param name="value">The text after the name of the tag.</param>
        /// <returns>The style.</returns>
        private CreolePiece FontOf(string value)
        {
            var words = value.Split([' ', '\t', '=', '"'], StringSplitOptions.RemoveEmptyEntries);
            var style = words.Length > 0 && words.Length == 2 * value.AsSpan().Count('=') ? _style : null;
            for (var i = 0; style is not null && i < words.Length; i += 2)
            {
                var word = words[i + 1];
                if (words[i].Equals("size", StringComparison.OrdinalIgnoreCase) && SizeOf(word) is { } size)
                {
                    style = style with { Font = style.Font with { Size = size } };
                }
                else if (words[i].Equals("color", StringComparison.OrdinalIgnoreCase) && MarkColorOf(word) is not null)
                {
                    // PlantUML fails with an unknown color here
                    if (!SkinParams.TryParseColor(word, out var color))
                    {
                        Refuse($"<font {value}>");
                    }

                    style = style with { Color = color };
                }
                else
                {
                    style = null;
                }
            }

            return style ?? _style with { Font = _style.Font with { Family = value.Trim('"') } };
        }

        private static int? SizeOf(string value) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && size is > 0 and <= MaxSize ? size : null;

        /// <summary>
        ///     Reads the color of a mark: <c>#</c> and six digits, or a word. An unknown word is white.
        /// </summary>
        /// <param name="value">The color as written.</param>
        /// <returns>The color, or null when it is written in another way.</returns>
        private static Rgba32? MarkColorOf(string value)
        {
            var isColor = value.StartsWith('#') ? value.Length == 7 && value.Skip(1).All(char.IsAsciiHexDigit) : IsWord(value);
            return isColor ? ColorOrWhite(value) : null;
        }

        private static bool IsGradient(string value) =>
            value.AsSpan().IndexOfAny("-\\|/") is var at and > 0 && MarkColorOf(value[..at]) is not null && IsWord(value[(at + 1)..]);

        private static bool IsWord(string value) => value.Length > 0 && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

        /// <summary>
        ///     Ends the piece being built with the current style.
        /// </summary>
        private void Flush()
        {
            if (_text.Length > 0)
            {
                _pieces.Add(TextOf(_style, _text.ToString()));
                _text.Clear();
            }
        }

        /// <summary>
        ///     Makes a piece. A raised or lowered text is three smaller than the text around it.
        /// </summary>
        /// <param name="style">The style.</param>
        /// <param name="text">The text without marks.</param>
        /// <returns>The piece.</returns>
        private static CreolePiece TextOf(CreolePiece style, string text)
        {
            var size = style.Rise == 0 ? style.Font.Size : Math.Max(2, Math.Floor(style.Font.Size) - 3);
            return style with { Text = Decode(text), Font = style.Font with { Size = size } };
        }
    }
}
