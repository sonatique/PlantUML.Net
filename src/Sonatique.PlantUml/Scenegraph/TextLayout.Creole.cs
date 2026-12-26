// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text;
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
internal sealed record CreolePiece(string Text, SceneFont Font, Rgba32 Color, bool Underline, bool Strike);

/// <content>
///     The creole markup subset: <c>**bold**</c>, <c>//italic//</c>, <c>""mono""</c>, <c>__underline__</c>,
///     <c>--strike--</c>, the tags <c>&lt;b&gt;</c>, <c>&lt;i&gt;</c>, <c>&lt;u&gt;</c>, <c>&lt;s&gt;</c>,
///     <c>&lt;color:x&gt;</c>, <c>&lt;size:n&gt;</c> and <c>&lt;font:x&gt;</c>, <c>&lt;U+XXXX&gt;</c> characters, and the
///     <c>~</c> escape.
/// </content>
internal sealed partial class TextLayout
{
    /// <summary>
    ///     Parses the creole markup of one line into styled pieces, keeping the style of an open tag from one line to the
    ///     next. A pair such as <c>**</c> is markup only when its closing pair follows in the line, and text otherwise.
    ///     As in PlantUML, the slashes of an address are such a pair too: with two addresses in a line, the text between
    ///     them is italic. Only a link in double brackets keeps the slashes of its address.
    /// </summary>
    /// <remarks>
    ///     Markup outside the subset (images, sprites, icons, tables, lists, headings, rules, and the background tag) is
    ///     remembered in <see cref="Unsupported"/>, which ends the layout. The parser is used by one layout on one thread.
    /// </remarks>
    /// <param name="font">The base font.</param>
    /// <param name="color">The base color.</param>
    private sealed class CreoleParser(SceneFont font, Rgba32 color)
    {
        /// <summary>The longest tag that is read, in characters.</summary>
        private const int MaxTagLength = 64;

        /// <summary>The largest font size a size tag may set, in pixels.</summary>
        private const double MaxSize = 500;

        /// <summary>The pieces of the line being parsed.</summary>
        private readonly List<CreolePiece> _pieces = [];

        /// <summary>The text of the piece being built.</summary>
        private readonly StringBuilder _text = new();

        /// <summary>The colors opened by color tags, innermost last.</summary>
        private readonly Stack<Rgba32> _colors = new();

        /// <summary>The sizes opened by size tags, innermost last.</summary>
        private readonly Stack<double> _sizes = new();

        /// <summary>The families opened by font tags, innermost last.</summary>
        private readonly Stack<string> _families = new();

        /// <summary>Whether bold markup is open.</summary>
        private bool _bold;

        /// <summary>Whether italic markup is open.</summary>
        private bool _italic;

        /// <summary>Whether monospace markup is open.</summary>
        private bool _mono;

        /// <summary>Whether underline markup is open.</summary>
        private bool _underline;

        /// <summary>Whether strike markup is open.</summary>
        private bool _strike;

        /// <summary>Whether no text follows the line being parsed.</summary>
        private bool _isLast;

        /// <summary>
        ///     Gets the first markup outside the subset that was met, or null.
        /// </summary>
        public string? Unsupported { get; private set; }

        /// <summary>
        ///     Parses one line.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="isLast">Whether no text follows in a later line.</param>
        /// <returns>The pieces of the line.</returns>
        public List<CreolePiece> Parse(string line, bool isLast)
        {
            _pieces.Clear();
            _isLast = isLast;
            NoteLineMarkup(line);
            Read(line, 0, line.Length);
            Flush();
            return [.. _pieces];
        }

        /// <summary>
        ///     Reads a part of a line: the whole line, or the text between two pairs.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="start">The start of the part.</param>
        /// <param name="end">The position after the part.</param>
        private void Read(string line, int start, int end)
        {
            var i = start;
            while (i < end)
            {
                i = Step(line, i, end);
            }
        }

        /// <summary>
        ///     Reads the markup at a position.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position.</param>
        /// <param name="end">The position after the part being read.</param>
        /// <returns>The position after what was read.</returns>
        private int Step(string line, int i, int end)
        {
            var c = line[i];
            var next = i + 1 < end ? line[i + 1] : '\0';

            if (IsEscape(line, i, end))
            {
                _text.Append(next);
                return i + 2;
            }

            if (c == '[' && next == '[' && LinkEnd(line, i, end, out var label) is var last and > 0)
            {
                // The address is no markup, and no pair of the label closes after the link
                _text.Append(line, i, label - i);
                Read(line, label, last);
                _text.Append("]]");
                return last + 2;
            }

            if (c == next && c is '*' or '/' or '"' or '_' or '-' && ClosingPair(line, i, end) is var close and > 0)
            {
                Flush();
                ref var style = ref StyleOf(c);
                var outer = style;
                style = true;
                Read(line, i + 2, close);
                Flush();
                style = outer;
                return close + 2;
            }

            if (c == '<' && TryTag(line, i, end, out var after))
            {
                return after;
            }

            _text.Append(c);
            return i + 1;
        }

        /// <summary>
        ///     Decides whether a tilde escapes the next character: one that may start or end markup. Before any other
        ///     character it is text (<c>~5 ms</c>).
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position.</param>
        /// <param name="end">The position after the part being read.</param>
        /// <returns>True for such a tilde.</returns>
        private static bool IsEscape(string line, int i, int end) =>
            line[i] == '~' && i + 1 < end && line[i + 1] is '"' or '#' or '*' or '-' or '.' or '/' or '<' or '[' or ']' or '_';

        /// <summary>
        ///     Finds the end of a link in double brackets, which PlantUML reads as one piece. It has no other bracket that
        ///     is not escaped, and no quote inside its address.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position of the opening brackets.</param>
        /// <param name="end">The position after the part being read.</param>
        /// <param name="label">Receives the position after the address.</param>
        /// <returns>The position of the closing brackets, or -1 when this is no link.</returns>
        private static int LinkEnd(string line, int i, int end, out int label)
        {
            var close = label = i + 2;
            while (close + 1 < end && line[close] is not ('[' or ']'))
            {
                close += IsEscape(line, close, end) ? 2 : 1;
            }

            if (close == label || close + 1 >= end || line[close] != ']' || line[close + 1] != ']')
            {
                return -1;
            }

            var address = line.AsSpan(label, close - label);
            var length = address.IndexOfAny(' ', '{', '<');
            address = length < 0 ? address : address[..length];
            label += address.Length;
            return address.IndexOf('"') > 0 ? -1 : close;
        }

        /// <summary>
        ///     Gets the style that a doubled character stands for.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <returns>The field that tells whether the style is on.</returns>
        private ref bool StyleOf(char c)
        {
            switch (c)
            {
                case '*':
                    return ref _bold;
                case '/':
                    return ref _italic;
                case '"':
                    return ref _mono;
                case '_':
                    return ref _underline;
                default:
                    return ref _strike;
            }
        }

        /// <summary>
        ///     Finds the pair that closes a pair of markup characters. As in PlantUML, only two pairs of quotes may have
        ///     nothing between them. An escaped character closes nothing, and two dashes before a space or a dash are
        ///     text.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="i">The position of the pair.</param>
        /// <param name="end">The position after the part being read.</param>
        /// <returns>The position of the closing pair, or -1 when the pair is text.</returns>
        private static int ClosingPair(string line, int i, int end)
        {
            var c = line[i];
            var start = i + 2;
            if (c == '-' && start < end && line[start] is ' ' or '-')
            {
                return -1;
            }

            for (var j = start; j + 1 < end; j++)
            {
                if (IsEscape(line, j, end))
                {
                    j++;
                }
                else if (line[j] == c && line[j + 1] == c && (j > start || c == '"'))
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
        /// <param name="end">The position after the part being read.</param>
        /// <param name="after">Receives the position after the tag.</param>
        /// <returns>True when a tag was read.</returns>
        private bool TryTag(string line, int i, int end, out int after)
        {
            after = i;
            var close = line.IndexOf('>', i + 1, end - i - 1);
            if (close < 0)
            {
                return false;
            }

            if (close - i > MaxTagLength)
            {
                // An image may hold a long path, or the picture itself
                if (line.AsSpan(i + 1).StartsWith("img", StringComparison.OrdinalIgnoreCase))
                {
                    Unsupported ??= DiagramDetector.Shorten(line[i..]);
                }

                return false;
            }

            var tag = line[(i + 1)..close];
            var lower = tag.ToLowerInvariant();

            // As in PlantUML, a style with nothing after it is text: the type parameter in List<S>
            var isText = _isLast && close + 1 == end && lower is "b" or "i" or "u" or "s" or "strike" or "del";
            if (!isText && TryStyleTag(lower, tag))
            {
                after = close + 1;
                return true;
            }

            // A Unicode character written as <U+XXXX>
            if (lower.StartsWith("u+", StringComparison.Ordinal) &&
                int.TryParse(tag[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) &&
                code is > 0 and <= 0x10FFFF && (code < 0xD800 || code > 0xDFFF))
            {
                _text.Append(char.ConvertFromUtf32(code));
                after = close + 1;
                return true;
            }

            // Images, sprites, icons and the background are not drawn
            if (lower.StartsWith("img", StringComparison.Ordinal) || lower.StartsWith('$') || lower.StartsWith('&') ||
                lower.StartsWith("back", StringComparison.Ordinal) || lower.StartsWith("/back", StringComparison.Ordinal))
            {
                Unsupported ??= "<" + tag + ">";
            }

            return false;
        }

        /// <summary>
        ///     Applies a style tag.
        /// </summary>
        /// <param name="lower">The tag in lowercase.</param>
        /// <param name="tag">The tag as written.</param>
        /// <returns>True when the tag is a style tag of the subset.</returns>
        private bool TryStyleTag(string lower, string tag)
        {
            switch (lower)
            {
                case "b" or "/b":
                    Flush();
                    _bold = lower == "b";
                    return true;
                case "i" or "/i":
                    Flush();
                    _italic = lower == "i";
                    return true;
                case "u" or "/u":
                    Flush();
                    _underline = lower == "u";
                    return true;
                case "s" or "/s" or "strike" or "/strike" or "del" or "/del":
                    Flush();
                    _strike = !lower.StartsWith('/');
                    return true;
                case "/color":
                    Flush();
                    _colors.TryPop(out _);
                    return true;
                case "/size":
                    Flush();
                    _sizes.TryPop(out _);
                    return true;
                case "/font":
                    Flush();
                    _families.TryPop(out _);
                    return true;
            }

            var argument = ArgumentOf(tag);
            if (lower.StartsWith("color", StringComparison.Ordinal) && SkinParams.TryParseColor(argument, out var c))
            {
                Flush();
                _colors.Push(c);
                return true;
            }

            if (lower.StartsWith("size", StringComparison.Ordinal) &&
                double.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out var size) && size is > 0 and <= MaxSize)
            {
                Flush();
                _sizes.Push(size);
                return true;
            }

            if (lower.StartsWith("font", StringComparison.Ordinal) && argument.Length > 0)
            {
                Flush();
                _families.Push(argument);
                return true;
            }

            return false;
        }

        /// <summary>
        ///     Gets the argument of a tag written <c>name:value</c> or <c>name value</c>.
        /// </summary>
        /// <param name="tag">The tag.</param>
        /// <returns>The trimmed argument, or an empty text.</returns>
        private static string ArgumentOf(string tag)
        {
            var separator = tag.IndexOfAny([':', ' ', '=']);
            return separator < 0 ? string.Empty : tag[(separator + 1)..].Trim().Trim('"');
        }

        /// <summary>
        ///     Remembers the line-level markup that is not drawn: tables, lists, headings, and rules.
        /// </summary>
        /// <param name="line">The line.</param>
        private void NoteLineMarkup(string line)
        {
            var trimmed = line.Trim();
            var isTable = trimmed.Length > 1 && trimmed[0] == '|' && trimmed[^1] == '|';

            // Two stars that a closing pair follows are bold text, also with a space after them
            var isList = trimmed.StartsWith("* ", StringComparison.Ordinal) || trimmed.StartsWith("# ", StringComparison.Ordinal) ||
                (trimmed.StartsWith("**", StringComparison.Ordinal) && trimmed.TrimStart('*').StartsWith(' ') && ClosingPair(trimmed, 0, trimmed.Length) < 0);
            var isHeading = trimmed.StartsWith("= ", StringComparison.Ordinal) || trimmed.StartsWith("== ", StringComparison.Ordinal);
            var isRule = trimmed.Length >= 4 && (trimmed.All(c => c == '-') || trimmed.All(c => c == '=') || trimmed.All(c => c == '_'));
            if (isTable || isList || isHeading || isRule)
            {
                Unsupported ??= trimmed.Length <= 20 ? trimmed : trimmed[..(char.IsHighSurrogate(trimmed[19]) ? 19 : 20)];
            }
        }

        /// <summary>
        ///     Ends the piece being built with the current style.
        /// </summary>
        private void Flush()
        {
            if (_text.Length == 0)
            {
                return;
            }

            var family = _families.Count > 0 ? _families.Peek() : font.Family;
            if (_mono)
            {
                family = "Monospaced";
            }

            var size = _sizes.Count > 0 ? _sizes.Peek() : font.Size;
            var pieceFont = new SceneFont(family, size, font.Bold || _bold, font.Italic || _italic);
            _pieces.Add(new CreolePiece(_text.ToString(), pieceFont, _colors.Count > 0 ? _colors.Peek() : color, _underline, _strike));
            _text.Clear();
        }
    }
}
