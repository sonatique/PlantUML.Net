// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Sequence;

/// <summary>
///     A message as it is written: its ends, its arrow and its shorthands, read by the rules of PlantUML's commands for
///     arrows (<c>CommandArrow</c>, <c>CommandExoArrowLeft</c> and <c>CommandExoArrowRight</c>).
/// </summary>
/// <remarks>
///     <para>
///         The detector and the parser read messages with this one reader. PlantUML tries a line as a message before it
///         tries most of its keywords, so <c>end -&gt; B</c> and <c>Loop -&gt; B</c> are messages from participants with
///         these names: <see cref="IsMessage"/> decides it by the whole line, not by its first word.
///     </para>
///     <para>
///         An end that is left out is the border of the diagram: <c>-&gt; B</c> comes from the left border and
///         <c>A -&gt;</c> goes to the right one, just as <c>[-&gt; B</c> and <c>A -&gt;]</c>.
///     </para>
/// </remarks>
internal sealed class SequenceMessageSyntax
{
    /// <summary>The largest slant that is read, so that no arrow makes a diagram of any height.</summary>
    private const int MaxSlant = 10_000;

    /// <summary>The names that PlantUML reads as a statement and not as the participant of <c>X ++</c> when a space follows them.</summary>
    private static readonly HashSet<string> KeywordsBeforeActivations = new(StringComparer.OrdinalIgnoreCase)
    {
        "box", "alt", "else", "also", "opt", "loop", "par", "par2", "break", "critical", "group", "partition", "end",
    };

    /// <summary>The statement.</summary>
    private readonly string _text;

    /// <summary>
    ///     Initializes a reader.
    /// </summary>
    /// <param name="text">The statement.</param>
    private SequenceMessageSyntax(string text) => _text = text;

    /// <summary>
    ///     Gets the end before the arrow, or null for the border.
    /// </summary>
    public Name? Left { get; private set; }

    /// <summary>
    ///     Gets the end after the arrow, or null for the border.
    /// </summary>
    public Name? Right { get; private set; }

    /// <summary>
    ///     Gets the receivers after the first one (<c>A -&gt; B &amp; C</c>).
    /// </summary>
    public List<string> MoreReceivers { get; } = [];

    /// <summary>
    ///     Gets a value indicating whether the arrow points to the end before it (<c>A &lt;- B</c>).
    /// </summary>
    public bool Reversed { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether a message with an end on the border has it on the left border.
    /// </summary>
    public bool OnLeftBorder { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the arrow stops short of the border (<c>?-&gt; A</c>).
    /// </summary>
    public bool Short { get; private set; }

    /// <summary>
    ///     Gets the look of the arrow, from the sender to the receiver.
    /// </summary>
    public ArrowStyle Arrow { get; private set; } = new(false, ArrowHead.None, ArrowHead.Filled);

    /// <summary>
    ///     Gets how far the arrow goes down on its way (<c>-&gt;(20)</c>).
    /// </summary>
    public int Slant { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the arrow is not drawn (<c>-[hidden]&gt;</c>).
    /// </summary>
    public bool Hidden { get; private set; }

    /// <summary>
    ///     Gets the shorthands for the life lines (<c>++</c>, <c>--</c>, <c>**</c>, <c>!!</c>) in order.
    /// </summary>
    public List<string> Shorthands { get; } = [];

    /// <summary>
    ///     Gets the index where the reading ended: after the shorthands, or where the text is no message.
    /// </summary>
    public int End { get; private set; }

    /// <summary>
    ///     Gets why the text is no message and what to write instead, or null when it is one up to <see cref="End"/>.
    /// </summary>
    public (string Reason, string Hint)? Problem { get; private set; }

    /// <summary>
    ///     Reads a message up to its color or its label.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>What was read, or the problem.</returns>
    public static SequenceMessageSyntax Read(string text)
    {
        var message = new SequenceMessageSyntax(text);
        message.Problem = message.ReadParts();
        return message;
    }

    /// <summary>
    ///     Reads what may stand before a statement: an <c>&amp;</c>, which puts it beside the one before it, before a note
    ///     a slash, which puts it on the row of the note before it, and before a message its name for a measure
    ///     (<c>{start} A -&gt; B</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>Whether it stands beside the one before it, whether it has a slash, the name or null, and the index where the statement itself starts.</returns>
    public static (bool WithPrevious, bool IsMerged, string? Anchor, int Start) ReadPrefix(string text)
    {
        var start = text.StartsWith('&') && text.Length > 1 ? SkipSpace(text, 1) : 0;
        if (start < text.Length && text[start] == '/' && SkipSpace(text, start + 1) is var note
            && DiagramDetector.FirstWord(text[note..]).ToLowerInvariant() is "note" or "hnote" or "rnote")
        {
            return (start > 0, true, null, note);
        }

        var end = start;
        return ReadAnchor(text, ref end) is { } anchor && SkipSpace(text, end) is var message && message > end && IsMessage(text[message..])
            ? (start > 0, false, anchor, message)
            : (start > 0, false, null, start);
    }

    /// <summary>
    ///     Reads a measure between the rows of two messages (<c>{start} &lt;-&gt; {end} : 10 s</c>).
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>The names of both messages, the index of the second one, and the text, possibly empty; or null for another statement.</returns>
    public static (string From, string To, int ToStart, string Label)? ReadMeasure(string text)
    {
        var i = 0;
        if (ReadAnchor(text, ref i) is not { } from || !text.AsSpan(i = SkipSpace(text, i)).StartsWith("<->", StringComparison.Ordinal))
        {
            return null;
        }

        var toStart = i = SkipSpace(text, i + 3);
        if (ReadAnchor(text, ref i) is not { } to)
        {
            return null;
        }

        i = SkipSpace(text, i);
        return i == text.Length ? (from, to, toStart, "") : text[i] == ':' ? (from, to, toStart, text[(i + 1)..].Trim()) : null;
    }

    /// <summary>
    ///     Reads the name of a message in braces.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the brace; then the index after the other one, when there is a name.</param>
    /// <returns>The name, or null.</returns>
    private static string? ReadAnchor(string text, ref int index)
    {
        if (index >= text.Length || text[index] != '{')
        {
            return null;
        }

        var end = index + 1;
        while (end < text.Length && (char.IsLetter(text[end]) || char.IsNumber(text[end]) || text[end] == '_'))
        {
            end++;
        }

        if (end == index + 1 || end == text.Length || text[end] != '}')
        {
            return null;
        }

        var name = text[(index + 1)..end];
        index = end + 1;
        return name;
    }

    /// <summary>
    ///     Finds the next character that is no white space.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index to start at.</param>
    /// <returns>Its index, or the length of the text.</returns>
    private static int SkipSpace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index;
    }

    /// <summary>
    ///     Decides whether PlantUML reads a whole statement as a message.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>True when it does.</returns>
    public static bool IsMessage(string text)
    {
        if (!text.Contains('-', StringComparison.Ordinal))
        {
            return false;
        }

        var message = Read(text);

        // (PlantUML tries the page texts before the messages, but 'title-> B' is none)
        if (message.Problem is not null
            || (message.Left is { } sender && text[0] != '"' && DiagramDetector.PageKeywords.Contains(sender.Code) && CommonStatements.EndsWord(text, sender.Code.Length)))
        {
            return false;
        }

        message.SkipSpace();
        if (message.Current == '#')
        {
            var hash = message.End++;
            while (char.IsLetterOrDigit(message.Current) || message.Current == '_')
            {
                message.End++;
            }

            // (#line:red is no color with a label after it: only a link has such a color)
            if (DiagramDetector.EndOfColor(text, hash) > message.End)
            {
                return false;
            }

            message.SkipSpace();
        }

        // (only a message between two participants has stereotypes: '-> B <<x>>' is an action in PlantUML)
        return message.End == text.Length || message.Current == ':' || message.At("[[") || (message.At("<<") && message.Left is not null && message.Right is not null);
    }

    /// <summary>
    ///     Reads a statement that opens or closes an activation bar by a shorthand alone: <c>Bob++</c>, <c>Bob --</c>, and
    ///     with a color after it.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>The name, whether the bar opens, and the index after the shorthand; or null for another statement.</returns>
    public static (string Name, bool Opens, int End)? ReadActivation(string text)
    {
        var syntax = new SequenceMessageSyntax(text);
        var name = syntax.ReadCode();
        var spaced = char.IsWhiteSpace(syntax.Current);
        syntax.SkipSpace();
        var opens = syntax.At("++");
        if (name.Length == 0 || (!opens && !syntax.At("--")))
        {
            return null;
        }

        // (a title needs a letter: 'title --' is none, and 'title ++ #red' is one)
        var end = syntax.End + 2;
        var rest = text.AsSpan(end).Trim();
        if (spaced && (KeywordsBeforeActivations.Contains(name) || (rest.Length > 0 && DiagramDetector.PageKeywords.Contains(name))))
        {
            return null;
        }

        return rest.Length == 0 || (rest[0] == '#' && rest.IndexOfAny(' ', '\t') < 0) ? (name, opens, end) : null;
    }

    /// <summary>
    ///     Decides whether a character can be part of a name without quotes.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True when it can.</returns>
    public static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '.' or '@' || (c > 0x7F && !char.IsWhiteSpace(c));

    /// <summary>Gets the character at the current index, or a null character at the end.</summary>
    private char Current => Peek(0);

    /// <summary>
    ///     Reads the parts of the message from left to right.
    /// </summary>
    /// <returns>The problem, or null.</returns>
    private (string Reason, string Hint)? ReadParts()
    {
        // The mark of the border, or the sender, each with its circle or cross
        var mark = Current is '[' or ']' or '?' ? _text[End++] : '\0';
        var leftEnd = mark != '\0' && IsCircleOrCross(Current) ? _text[End++] : '\0';
        if (mark == '\0' && Current is not ('-' or '<' or '/' or '\\'))
        {
            Left = ReadName();
            if (Left is null)
            {
                return ("a message needs a sender", "write for example 'Alice -> Bob : hello'");
            }

            // (a circle or cross right after a name in quotes is one of a class diagram)
            var nameEnd = End;
            SkipSpace();
            if (End > nameEnd && IsCircleOrCross(Current) && Peek(1) is '-' or '<' or '/' or '\\' or '[')
            {
                leftEnd = _text[End++];
            }
        }

        // The arrow
        var start = End;
        var slanted = Left is not null && leftEnd == '\0' && ReadSlant('<');
        var leftHead = ReadHead('<');
        var under = Left is not null && leftHead.StartsWith('<') && Skip('_');
        var dashes = SkipDashes();
        var (dashesBefore, dashesAfter) = (dashes, dashes);
        if (EndOfStyle() is var close and > 0 && (dashes > 0 || Peek(close - End + 1) == '-'))
        {
            if (ReadStyle(_text[(End + 1)..close]) is { } problem)
            {
                return problem;
            }

            End = close + 1;
            dashesAfter = SkipDashes();
            dashes += dashesAfter;
        }

        under |= Current == '_' && Peek(1) == '>' && Skip('_');
        var rightHead = ReadHead('>');
        var slantedAtEnd = rightHead.StartsWith('>') && ReadSlant('\0');
        var arrowEnd = End;

        // The mark of the border, or the receiver, each with its circle or cross
        var rightEnd = '\0';
        if (Left is not null && (Current is '?' or ']' || (Current == '[' && Peek(1) != '[') || (IsCircleOrCross(Current) && Peek(1) is '?' or ']' or '[')))
        {
            rightEnd = IsCircleOrCross(Current) ? _text[End++] : '\0';
            mark = _text[End++];
        }
        else
        {
            // (in 'A ->x : lost' the x is the receiver, as nothing else is one)
            if (!slantedAtEnd && IsCircleOrCross(Current) && char.IsWhiteSpace(Peek(1)))
            {
                rightEnd = _text[End++];
            }

            Right = ReadName();
            if (Right is null && rightEnd != '\0')
            {
                End = arrowEnd + 1;
                Right = new Name(rightEnd.ToString());
                rightEnd = '\0';
            }

            if (Right is null && Left is null)
            {
                return ("a message needs a receiver", "write for example 'Alice -> Bob : hello'");
            }
        }

        // (as in PlantUML, a capital O or X is read at the border and draws nothing there)
        var bordered = Left is null || Right is null;
        (leftEnd, rightEnd) = bordered
            ? (char.IsUpper(leftEnd) ? '\0' : leftEnd, char.IsUpper(rightEnd) ? '\0' : rightEnd)
            : (char.ToLowerInvariant(leftEnd), char.ToLowerInvariant(rightEnd));
        var headed = leftHead.Length > 0 || rightHead.Length > 0;

        // (at the border, a style needs a dash on the side where the head is not)
        var broken = bordered && (rightHead.Length > 0 ? dashesBefore : dashesAfter) == 0;
        if (dashes == 0 || broken || (bordered ? !headed || slanted || slantedAtEnd || under : !headed && leftEnd != 'x' && rightEnd != 'x'))
        {
            var arrow = DiagramDetector.Shorten(_text[start..arrowEnd].Trim());
            End = start;
            var at = start;

            // (<<..> is an arrow without a dash)
            if (arrow == "<<" && Stereotype.ReadNames(_text, ref at) is [[not ('.' or '_'), ..], ..])
            {
                return ("a stereotype cannot stand between a name and an arrow", "write it in the declaration of the name: 'participant A <<S>>' or 'class A <<S>>'");
            }

            return arrow.Length == 0
                ? ($"'{DiagramDetector.Shorten(_text[start..].Trim())}' does not start with a message arrow", "write a message such as 'Alice -> Bob : hello'")
                : ($"'{arrow}' is not a message arrow", "write an arrow such as ->, -->, ->>, ->x, -\\, ->o, <- or <->");
        }

        if (bordered && (Left ?? Right)!.Display is not null)
        {
            End = 0;
            return ("'as' is not read in a message from or to the border", "declare the participant first: 'participant \"Long name\" as L'");
        }

        Arrow = Arrow with { Dotted = Arrow.Dotted || dashes > 1 };
        if (bordered)
        {
            SetBorderArrow(mark, (leftHead, leftEnd), (rightHead, rightEnd));
        }
        else
        {
            SetArrow((leftHead, leftEnd), (rightHead, rightEnd));
            while (char.IsWhiteSpace(Current) && Peek(1) == '&' && char.IsWhiteSpace(Peek(2)) && IsNameChar(Peek(3)))
            {
                End += 3;
                MoreReceivers.Add(ReadCode());
            }
        }

        ReadShorthands(bordered);
        return bordered ? CheckBorderColor() : null;
    }

    /// <summary>
    ///     Checks the color after a message from or to the border, which is one word: in <c>A &lt;-[#red/blue]-B</c> the
    ///     bracket opens a style that cannot be read, and is not the border.
    /// </summary>
    /// <returns>The problem, or null.</returns>
    private (string Reason, string Hint)? CheckBorderColor()
    {
        var color = End;
        while (char.IsWhiteSpace(Peek(color - End)))
        {
            color++;
        }

        if (color == _text.Length || _text[color] != '#')
        {
            return null;
        }

        var end = color + 1;
        while (end < _text.Length && (char.IsLetterOrDigit(_text[end]) || _text[end] == '_'))
        {
            end++;
        }

        if (end == _text.Length || _text[end] == ':' || char.IsWhiteSpace(_text[end]))
        {
            return null;
        }

        End = color;
        return ($"'{DiagramDetector.Shorten(_text[color..].Trim())}' does not start with one color", "write one color such as #red, both here and in the brackets of an arrow: 'A <-[#red]- B'");
    }

    /// <summary>
    ///     Decides whether a character is the circle or the cross at an end of an arrow.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True when it is.</returns>
    private static bool IsCircleOrCross(char c) => c is 'o' or 'x' or 'O' or 'X';

    /// <summary>
    ///     Sets the arrow between two participants from the marks at its two ends.
    /// </summary>
    /// <param name="left">The head and the circle or cross before the body.</param>
    /// <param name="right">The head and the circle or cross after the body.</param>
    private void SetArrow((string Head, char End) left, (string Head, char End) right)
    {
        Reversed = right.Head.Length == 0 && !(left.End == 'x' && right.End == 'x') && left.Head.Length > 0;

        // A half head is the upper half for a barb above the line, on either end; a lower one wins
        var part = right.Head.StartsWith('/') || left.Head.StartsWith('\\') ? '/' : right.Head.StartsWith('\\') || left.Head.StartsWith('/') ? '\\' : '\0';
        var (from, to) = Reversed ? (right, left) : (left, right);
        var both = left.Head.Length > 0 && right.Head.Length > 0;

        // (as in PlantUML, half a head halves the one at the start of a loop too, and an open one there on its other side)
        var open = from.Head.Length == 2;
        var fromPart = Left!.Code != Right!.Code ? '\0' : !open || part == '\0' ? part : part == '/' ? '\\' : '/';
        Arrow = Arrow with
        {
            FromHead = from.End == 'x' ? ArrowHead.Cross : both ? HeadOf(open, fromPart) : ArrowHead.None,
            ToHead = to.End == 'x' ? ArrowHead.Cross : HeadOf(to.Head.Length == 2, part),
            FromCircle = from.End == 'o',
            ToCircle = to.End == 'o',
        };
    }

    /// <summary>
    ///     Sets the arrow of a message from or to the border.
    /// </summary>
    /// <param name="mark">The mark of the border, or a null character without one.</param>
    /// <param name="left">The head and the circle or cross before the body.</param>
    /// <param name="right">The head and the circle or cross after the body.</param>
    private void SetBorderArrow(char mark, (string Head, char End) left, (string Head, char End) right)
    {
        // The mark of the other side turns the message to the other border: ']-> A' comes from the right
        OnLeftBorder = Left is null ? mark != ']' : mark == '[';
        Short = mark == '?';
        Reversed = right.Head.Length == 0;
        var both = left.Head.Length > 0 && !Reversed;
        var head = Reversed ? left.Head : right.Head;
        var toRight = OnLeftBorder == (Left is null ? !Reversed : Reversed);
        var part = head[0] is '/' or '\\' ? ((head[0] == '/') == toRight ? '/' : '\\') : '\0';
        var (from, to) = Reversed ? (right, left) : (left, right);
        Arrow = Arrow with
        {
            FromHead = from.End == 'x' ? ArrowHead.Cross : both ? HeadOf(head.Length == 2, '\0') : ArrowHead.None,
            ToHead = to.End == 'x' ? ArrowHead.Cross : HeadOf(head.Length == 2, part),
            FromCircle = from.End == 'o',
            ToCircle = to.End == 'o',
        };
    }

    /// <summary>
    ///     Gets a head.
    /// </summary>
    /// <param name="open">Whether it is open.</param>
    /// <param name="part">A backslash for its upper half, a slash for its lower half, or a null character for all of it.</param>
    /// <returns>The head.</returns>
    private static ArrowHead HeadOf(bool open, char part) => (open, part) switch
    {
        (true, '\\') => ArrowHead.OpenHalfTop,
        (true, '/') => ArrowHead.OpenHalfBottom,
        (true, _) => ArrowHead.Open,
        (false, '\\') => ArrowHead.HalfTop,
        (false, '/') => ArrowHead.HalfBottom,
        _ => ArrowHead.Filled,
    };

    /// <summary>
    ///     Reads a name: <c>Bob</c>, <c>"Bob B."</c>, <c>"Bob B." as Bob</c> or <c>Bob as "Bob B."</c>.
    /// </summary>
    /// <returns>The name, or null when there is none.</returns>
    private Name? ReadName()
    {
        SkipSpace();
        var start = End;
        var quoted = Current == '"';
        var name = quoted ? ReadQuoted() : ReadCode();
        if (name is null or "")
        {
            End = start;
            return null;
        }

        var end = End;
        SkipSpace();
        if (_text.AsSpan(End).StartsWith("as", StringComparison.OrdinalIgnoreCase) && (quoted || End > end))
        {
            End += 2;
            var spaced = char.IsWhiteSpace(Current);
            SkipSpace();
            var secondStart = End;
            var second = quoted ? (spaced ? ReadCode() : null) : Current == '"' ? ReadQuoted() : null;
            if (!string.IsNullOrEmpty(second))
            {
                return quoted ? new Name(second, name, start) : new Name(name, second, secondStart);
            }
        }

        End = end;
        return new Name(name);
    }

    /// <summary>
    ///     Reads a text in quotes.
    /// </summary>
    /// <returns>The text, or null when the quote is not closed.</returns>
    private string? ReadQuoted()
    {
        var close = _text.IndexOf('"', End + 1);
        if (close < 0)
        {
            return null;
        }

        var quoted = _text[(End + 1)..close];
        End = close + 1;
        return quoted;
    }

    /// <summary>
    ///     Reads the characters of a name without quotes.
    /// </summary>
    /// <returns>The name, possibly empty.</returns>
    private string ReadCode()
    {
        var start = End;
        while (IsNameChar(Current))
        {
            End++;
        }

        return _text[start..End];
    }

    /// <summary>
    ///     Reads a head: one or two of the same of <c>&lt;</c> (or <c>&gt;</c>), <c>/</c> and <c>\</c>.
    /// </summary>
    /// <param name="full">The character of a full head at this end.</param>
    /// <returns>The head, possibly empty.</returns>
    private string ReadHead(char full)
    {
        var c = Current;
        if (c != full && c is not ('/' or '\\'))
        {
            return string.Empty;
        }

        End++;
        return Skip(c) ? new string(c, 2) : c.ToString();
    }

    /// <summary>
    ///     Reads a slant (<c>(20)</c>).
    /// </summary>
    /// <param name="next">The character that must follow it, or a null character for any.</param>
    /// <returns>True when there was one.</returns>
    private bool ReadSlant(char next)
    {
        var close = Current == '(' ? _text.IndexOf(')', End) : -1;
        if (close < 0 || (next != '\0' && Peek(close + 1 - End) != next)
            || !int.TryParse(_text.AsSpan((End + 1)..close), NumberStyles.None, CultureInfo.InvariantCulture, out var slant) || slant > MaxSlant)
        {
            return false;
        }

        Slant += slant;
        End = close + 1;
        return true;
    }

    /// <summary>
    ///     Finds the end of a style in brackets, which is not the mark of the border (<c>A &lt;-[ : see [1]</c>).
    /// </summary>
    /// <returns>The index of its closing bracket, or -1 when no style is next.</returns>
    private int EndOfStyle()
    {
        if (Current != '[')
        {
            return -1;
        }

        var i = End + 1;
        while (i < _text.Length && (char.IsLetterOrDigit(_text[i]) || _text[i] is '#' or '_' or ',' or '='))
        {
            i++;
        }

        return i > End + 1 && i < _text.Length && _text[i] == ']' ? i : -1;
    }

    /// <summary>
    ///     Reads the style in the brackets of an arrow: colors, <c>dashed</c>, <c>dotted</c>, <c>bold</c> (which draws
    ///     nothing else, as in PlantUML) and <c>hidden</c>.
    /// </summary>
    /// <param name="style">The text between the brackets.</param>
    /// <returns>The problem, or null.</returns>
    private (string Reason, string Hint)? ReadStyle(string style)
    {
        foreach (var part in style.Split(','))
        {
            if (part.StartsWith('#') && SkinParams.TryParseColor(part, out var color))
            {
                Arrow = Arrow with { Color = color };
                continue;
            }

            switch (part.ToLowerInvariant())
            {
                // The last of these words counts
                case "dashed" or "dotted":
                    Arrow = Arrow with { Dotted = true };
                    Hidden = false;
                    break;
                case "hidden":
                    Hidden = true;
                    break;
                case "bold":
                    break;
                default:
                    return ($"'{DiagramDetector.Shorten(part)}' is not a color or a style of a message arrow", "write for example -[#red]>, -[dashed]> or -[hidden]>");
            }
        }

        return null;
    }

    /// <summary>
    ///     Reads the shorthands after the receiver.
    /// </summary>
    /// <param name="bordered">Whether the message has an end on the border: then only the first character counts.</param>
    private void ReadShorthands(bool bordered)
    {
        SkipSpace();
        if (bordered)
        {
            var first = Current;
            while (Current is '+' or '-' or '*' or '!')
            {
                End++;
            }

            if (first is '+' or '-' or '*' or '!')
            {
                Shorthands.Add(new string(first, 2));
            }

            return;
        }

        while (Current is '+' or '-' or '*' or '!' && Peek(1) == Current)
        {
            Shorthands.Add(_text.Substring(End, 2));
            End += 2;
            SkipSpace();
        }
    }

    /// <summary>
    ///     Skips the dashes of an arrow.
    /// </summary>
    /// <returns>How many there were.</returns>
    private int SkipDashes()
    {
        var start = End;
        while (Skip('-'))
        {
        }

        return End - start;
    }

    /// <summary>
    ///     Skips a character when it is next.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True when it was.</returns>
    private bool Skip(char c)
    {
        if (Current != c)
        {
            return false;
        }

        End++;
        return true;
    }

    /// <summary>
    ///     Skips white space.
    /// </summary>
    private void SkipSpace()
    {
        while (char.IsWhiteSpace(Current))
        {
            End++;
        }
    }

    /// <summary>
    ///     Decides whether a text is next.
    /// </summary>
    /// <param name="part">The text.</param>
    /// <returns>True when it is.</returns>
    private bool At(string part) => _text.AsSpan(End).StartsWith(part, StringComparison.Ordinal);

    /// <summary>
    ///     Gets a character after the current index.
    /// </summary>
    /// <param name="offset">How far after it.</param>
    /// <returns>The character, or a null character after the end.</returns>
    private char Peek(int offset) => End + offset < _text.Length ? _text[End + offset] : '\0';

    /// <summary>
    ///     A participant as a message names it.
    /// </summary>
    /// <param name="Code">The name other statements use (the alias when one is given).</param>
    /// <param name="Display">The text of its head when it is written with <c>as</c>, or null.</param>
    /// <param name="DisplayStart">The index of that text in the statement.</param>
    internal sealed record Name(string Code, string? Display = null, int DisplayStart = 0);
}
