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
    ///     Parses the creole markup of one line into styled pieces. A pair such as <c>**</c> is markup only when its
    ///     closing pair follows in the line, and text otherwise. As in PlantUML, the slashes of an address are such a pair
    ///     too: with two addresses in a line, the text between them is italic. Only a link in double brackets keeps the
    ///     slashes of its address. A tag without its closing tag goes on to the end of the line, and a closing tag without
    ///     its tag is text.
    /// </summary>
    /// <remarks>
    ///     Markup outside the subset (images, sprites, icons, and the background tag) is remembered in
    ///     <see cref="Unsupported"/>, which ends the layout. The parser is used by one layout on one thread.
    /// </remarks>
    /// <param name="font">The base font.</param>
    /// <param name="color">The base color.</param>
    /// <param name="underscores">Whether two underscores are a pair that underlines.</param>
    private sealed class CreoleParser(SceneFont font, Rgba32 color, bool underscores)
    {
        /// <summary>The longest tag that is read, in characters.</summary>
        private const int MaxTagLength = 64;

        /// <summary>The largest font size a size tag may set, in pixels.</summary>
        private const double MaxSize = 500;

        /// <summary>The pieces of the line being parsed.</summary>
        private readonly List<CreolePiece> _pieces = [];

        /// <summary>The text of the piece being built.</summary>
        private readonly StringBuilder _text = new();

        /// <summary>
        ///     The parts of the line around the one that is read, innermost last: where the outer part ends, where reading
        ///     goes on in it, and its style (null after a link, which has no style of its own). A list instead of
        ///     recursion, because tags may be nested as deep as the line is long.
        /// </summary>
        private readonly Stack<(int End, int Next, CreolePiece? Style)> _outer = new();

        /// <summary>The style of the text that is read, as a piece without its text.</summary>
        private CreolePiece _style = new(string.Empty, font, color, false, false);

        /// <summary>What a heading adds to the size of its text, and again to the text of every mark in it.</summary>
        private double _step;

        /// <summary>
        ///     Gets the first markup outside the subset that was met, or null.
        /// </summary>
        public string? Unsupported { get; private set; }

        /// <summary>
        ///     Remembers markup outside the subset.
        /// </summary>
        /// <param name="markup">The markup.</param>
        public void Refuse(string markup) => Unsupported ??= DiagramDetector.Shorten(markup);

        /// <summary>
        ///     Parses one line.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="lineFont">The font of the line, or null for the base font.</param>
        /// <returns>The pieces of the line.</returns>
        public List<CreolePiece> Parse(string line, SceneFont? lineFont = null)
        {
            _pieces.Clear();
            _style = new CreolePiece(string.Empty, lineFont ?? font, color, false, false);
            _step = _style.Font.Size - font.Size;
            var (i, end) = (0, line.Length);
            while (i < end || _outer.Count > 0)
            {
                if (i < end)
                {
                    i = Step(line, i, ref end);
                    continue;
                }

                (end, i, var style) = _outer.Pop();
                if (style is not null)
                {
                    Flush();
                    _style = style;
                }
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
            _style = style with { Font = style.Font with { Size = style.Font.Size + _step } };
            end = close;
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

            if (IsEscape(line, i, end))
            {
                _text.Append(next);
                return i + 2;
            }

            if (c == '[' && next == '[' && LinkEnd(line, i, end, out var label) is var last and > 0)
            {
                // The address is no markup, and no pair of the label closes after the link
                _text.Append(line, i, label - i);
                _outer.Push((end, last, null));
                end = last;
                return label;
            }

            if (c == next && (c is '*' or '/' or '"' or '-' || (c == '_' && underscores)) && ClosingPair(line, i, end) is var close and > 0)
            {
                Enter(StyleOf(c), close + 2, close, ref end);
                return i + 2;
            }

            if (c == '<' && TryTag(line, i, ref end, out var after))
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
            _ => _style with { Strike = true },
        };

        /// <summary>
        ///     Finds the pair that closes a pair of markup characters. As in PlantUML, only two pairs of quotes may have
        ///     nothing between them. An escaped character closes nothing.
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
        /// <param name="end">The position after the part being read; changes where the part of a tag starts.</param>
        /// <param name="after">Receives the position after the tag.</param>
        /// <returns>True when a tag was read.</returns>
        private bool TryTag(string line, int i, ref int end, out int after)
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
                    Refuse(line[i..]);
                }

                return false;
            }

            var tag = line[(i + 1)..close];
            var lower = tag.ToLowerInvariant();

            // As in PlantUML, a style with nothing after it is text: the type parameter in List<S>
            if (StyleTag(lower, tag) is var (style, needsText, closers) && !(needsText && close + 1 == end))
            {
                // The part goes to the first closing tag, or to the end of the line
                var part = line.AsSpan(close + 1, end - close - 1);
                var (length, closer) = (part.Length, 0);
                foreach (var text in closers)
                {
                    if (part[..length].IndexOf(text, StringComparison.OrdinalIgnoreCase) is var at && at >= (needsText ? 1 : 0))
                    {
                        (length, closer) = (at, text.Length);
                    }
                }

                after = close + 1;
                Enter(style, after + length + closer, after + length, ref end);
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
                Refuse("<" + tag + ">");
            }

            return false;
        }

        /// <summary>
        ///     Reads a style tag.
        /// </summary>
        /// <param name="lower">The tag in lowercase.</param>
        /// <param name="tag">The tag as written.</param>
        /// <returns>The style of the text after the tag, whether it needs a text, and the tags that close it; null when
        ///     it is no style tag.</returns>
        private (CreolePiece Style, bool NeedsText, string[] Closers)? StyleTag(string lower, string tag)
        {
            var argument = ArgumentOf(tag);
            return lower switch
            {
                "b" => (StyleOf('*'), true, ["</b>"]),
                "i" => (StyleOf('/'), true, ["</i>"]),
                "u" => (StyleOf('_'), true, ["</u>"]),
                "s" or "strike" or "del" => (StyleOf('-'), true, ["</s>", "</strike>", "</del>"]),
                _ when lower.StartsWith("color", StringComparison.Ordinal) && SkinParams.TryParseColor(argument, out var c) =>
                    (_style with { Color = c }, false, ["</color>"]),
                _ when lower.StartsWith("size", StringComparison.Ordinal) &&
                    double.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out var size) && size is > 0 and <= MaxSize =>
                    (_style with { Font = _style.Font with { Size = size } }, false, ["</size>"]),
                _ when lower.StartsWith("font", StringComparison.Ordinal) && argument.Length > 0 =>
                    (_style with { Font = _style.Font with { Family = argument } }, false, ["</font>"]),
                _ => null,
            };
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
        ///     Ends the piece being built with the current style. A <c>\t</c> is a tab here and not in a line of code.
        /// </summary>
        private void Flush()
        {
            if (_text.Length > 0)
            {
                _pieces.Add(_style with { Text = _text.Replace("\\t", "\t").ToString() });
                _text.Clear();
            }
        }
    }
}
