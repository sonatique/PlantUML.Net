// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Activity;

/// <content>
///     The readers of the individual statements.
/// </content>
internal sealed partial class ActivityParser
{
    /// <summary>The stereotypes that choose the outline of an action, without their hyphens.</summary>
    private static readonly Dictionary<string, ActionShape> ActionShapes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["input"] = ActionShape.Input,
        ["trigger"] = ActionShape.Input,
        ["output"] = ActionShape.Output,
        ["sendSignal"] = ActionShape.Output,
        ["procedure"] = ActionShape.Procedure,
        ["load"] = ActionShape.Load,
        ["save"] = ActionShape.Save,
        ["continuous"] = ActionShape.Continuous,
        ["task"] = ActionShape.Task,
        ["object"] = ActionShape.Task,
        ["objectSignal"] = ActionShape.ObjectSignal,
        ["acceptEvent"] = ActionShape.AcceptEvent,
        ["timeEvent"] = ActionShape.TimeEvent,
    };

    /// <summary>The keywords of two words that may be written in one, with their first word.</summary>
    private static readonly Dictionary<string, string> JoinedKeywords = new(StringComparer.Ordinal)
    {
        ["forkagain"] = "fork",
        ["forkend"] = "fork",
        ["splitagain"] = "split",
        ["splitend"] = "split",
        ["whileend"] = "while",
        ["repeatwhile"] = "repeat",
        ["endfork"] = "end",
        ["endmerge"] = "end",
        ["endsplit"] = "end",
        ["endgroup"] = "end",
    };

    /// <summary>
    ///     Reads one statement (and the lines of its block).
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadStatement(int index)
    {
        var statement = _statements[index];
        var text = statement.Text;
        if (SkinParams.TryRead(_statements, ref index, _skin, _limits))
        {
            return index;
        }

        if (_common.TryRead(_statements, ref index))
        {
            return index;
        }

        switch (text[0])
        {
            case ':':
                return ReadAction(index, 0, null, oneLine: false);
            case '#' or '<':
                return ReadDecorated(index);
            case '|':
                ReadSwimlane(statement);
                return index;
            case '}':
                CloseGroup(statement);
                return index;
            case '(':
                return ReadParenthesisStatement(index, 0, null);
            case '-' or '*':
                return ReadArrow(index);
        }

        return ReadKeywordStatement(index, null, 0);
    }

    /// <summary>
    ///     Reads a statement that starts with a color or a stereotype: <c>#color:action;</c> (also
    ///     <c>#color;line:color:action;</c>), <c>&lt;&lt;S&gt;&gt; :action;</c>, <c>#color:if</c>, <c>#color:elseif</c>,
    ///     <c>#color:while</c>, <c>#color:repeat</c>, <c>#color:switch</c> or <c>#color:(A)</c>, these also with a blank for
    ///     the colon. (PlantUML draws these tests in the color of the theme, with a warning.)
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadDecorated(int index)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var i = 0;
        var colors = ElementColors.Read(text, ref i, statement.Location);
        if (DiagramDetector.ColonOfAction(text, i) is var colon and >= 0)
        {
            var start = DiagramDetector.StartOfColoredKeyword(text);
            return start < 0 ? ReadAction(index, colon, colors, oneLine: !text.AsSpan(i, colon - i).IsWhiteSpace())
                : text[start] == '(' ? ReadParenthesisStatement(index, start, colors?.Back)
                : ReadKeywordStatement(index, colors?.Back, start);
        }

        // Only an action takes several parts, or a stereotype
        i = 0;
        var color = ReadLeadingColor(text, ref i, statement.Location);
        if (i < text.Length && text[i] == '(')
        {
            ReadSpot(statement, i, color);
            return index;
        }

        return ReadKeywordStatement(index, color, i);
    }

    /// <summary>
    ///     Reads a statement that starts with a keyword.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="color">The color written before the keyword, or null.</param>
    /// <param name="start">The index of the keyword in the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadKeywordStatement(int index, Rgba32? color, int start)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var word = DiagramDetector.FirstWord(text[start..]).ToLowerInvariant();
        word = JoinedKeywords.GetValueOrDefault(word, word);
        var rest = text[(start + word.Length)..];
        if (color is not null && word is not ("if" or "elseif" or "else" or "while" or "repeat" or "switch"))
        {
            throw Error($"a color cannot start '{Shorten(text)}'", statement.Location, "write a color only before an action, if, while, repeat, switch or connector");
        }

        switch (word)
        {
            case "start":
                RequireEnd(statement, rest, "start");
                Started();
                Add(new ActivityStart(_lane, TakeNext(), statement.Location));
                return index;
            case "stop":
                RequireEnd(statement, rest, "stop");
                AddStopOrEnd(new ActivityStop(_lane, _next, statement.Location));
                return index;
            case "end":
                return ReadEnd(index, rest);
            case "kill" or "detach":
                RequireEnd(statement, rest, word);
                Kill(statement);
                return index;
            case "if":
                ReadIf(statement, start + word.Length, color);
                return index;
            case "elseif":
                ReadElseIf(statement, start + word.Length, ActivityLink.None, color);
                return index;
            case "else":
                ReadElse(statement, rest, color);
                return index;
            case "endif":
                RequireEnd(statement, rest, "endif");
                Endif(statement);
                return index;
            case "switch":
                ReadSwitch(statement, start + word.Length, color);
                return index;
            case "case":
                ReadCase(statement, word.Length);
                return index;
            case "endswitch":
                RequireEnd(statement, rest, "endswitch");
                EndSwitch(statement);
                return index;
            case "break":
                ReadBreak(statement, rest);
                return index;
            case "label" or "goto":
                ReadJump(statement, word, rest);
                return index;
            case "while":
                ReadWhile(statement, start + word.Length, color);
                return index;
            case "endwhile":
                EndWhile(statement, rest);
                return index;
            case "repeat":
                ReadRepeat(statement, start + word.Length, color);
                return index;
            case "backward":
                return ReadBackward(index, word.Length, ActivityLink.None);
            case "fork":
                ReadFork(statement, rest);
                return index;
            case "split":
                ReadSplit(statement, rest);
                return index;
            case "partition" or "group" or "package" or "rectangle" or "card":
                ReadGroup(statement, word, rest);
                return index;
            case "groupend":
                RequireEnd(statement, rest, word);
                CloseGroup(statement);
                return index;
            case "note":
                return ReadNote(index, false, word.Length);
            case "floating":
                return ReadFloatingNote(index);
            case "swimlane":
                ReadSwimlaneKeyword(statement, rest);
                return index;
            case "hide" or "show" when CommonStatements.HidesPortion(text, out _):
            case "set" when CommonStatements.SetsSeparator(text):
                // (Only the elements of a class diagram have members, circles, stereotypes and packages in their names)
                return index;
            case "link":
                ReadLinkColor(statement, rest);
                return index;
        }

        throw CommonStatements.Mistake(statement) ?? Error(
            $"'{Shorten(text)}' is not an activity diagram statement",
            statement.Location,
            "write an action as ':text;' and use start, stop, if, switch, while, repeat, fork, split and partition");
    }

    /// <summary>
    ///     Checks that nothing but an optional semicolon follows a keyword.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after the keyword.</param>
    /// <param name="keyword">The keyword.</param>
    /// <exception cref="PlantUmlException">Thrown when something else follows.</exception>
    private static void RequireEnd(SourceStatement statement, string rest, string keyword)
    {
        if (IsStereotypeEnd(rest))
        {
            return;
        }

        throw Error($"'{Shorten(statement.Text)}' has text after '{keyword}'", statement.Location, $"write '{keyword}' alone on its line");
    }

    /// <summary>
    ///     Reads an action <c>:text;</c>, on one line or on the following lines up to a line that ends it.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="colon">The index of the colon in the statement.</param>
    /// <param name="colors">The colors written before it, or null.</param>
    /// <param name="oneLine">
    ///     Whether the action must end on its line. As in PlantUML, one with a stereotype before its colon must, and that
    ///     stereotype changes nothing in the drawing.
    /// </param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadAction(int index, int colon, ElementColors? colors, bool oneLine)
    {
        var statement = _statements[index];
        var first = statement.Text[(colon + 1)..];
        string label;
        var end = DiagramDetector.EndOfAction(first, out var stereotypes);
        if (end >= 0)
        {
            label = first[..end];
            end += colon + 1;
        }
        else
        {
            var i = index;
            do
            {
                i++;
                if (i >= _statements.Count || oneLine)
                {
                    throw NotClosed(index, i);
                }

                end = DiagramDetector.EndOfAction(_statements[i].Text, out stereotypes);
            }
            while (end < 0);

            label = JoinText(index, i, first, _statements[i].Text[..end]);
            index = i;
        }

        CheckLabel(label, statement.Location);
        Started();

        // (PlantUML draws no line style at an action. It ignores the color before the action, with a warning; here that
        // is drawn)
        colors = Stereotype.ReadColors(stereotypes, colors, _statements[index], end);
        Add(new ActivityAction(label, colors is null ? null : colors with { Pattern = null }, _lane, TakeNext(), statement.Location) { Shape = ShapeOf(stereotypes) });
        return index;
    }

    /// <summary>
    ///     Joins the text of an action or of an arrow that has several lines.
    /// </summary>
    /// <param name="start">The index of the first line.</param>
    /// <param name="end">The index of the last line.</param>
    /// <param name="first">The text of the first line.</param>
    /// <param name="last">The text of the last line, from its start on.</param>
    /// <returns>The text.</returns>
    private string JoinText(int start, int end, string first, string last)
    {
        var lines = SourceStatement.BlockLines(_statements, start, end + 1, ";");
        lines[0] = first;
        lines[^1] = lines[^1].TrimEnd()[..^_statements[end].Text.Length] + last;
        return SourceStatement.JoinLines(lines);
    }

    /// <summary>
    ///     Reads an action of a list: <c>- text</c> or <c>* text</c>, with stereotypes and an address at the end. As in
    ///     PlantUML, a stereotype gives it colors, but no other shape than the box.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadListAction(SourceStatement statement)
    {
        var text = statement.Text;
        var start = text.Length > 1 && char.IsWhiteSpace(text[1]) ? 2 : 1;
        var end = Math.Max(start, DiagramDetector.EndOfAction(text, out var stereotypes, withSemicolon: false));
        var colors = Stereotype.ReadColors(stereotypes, null, statement, end);
        var label = text[start..end];
        CheckLabel(label, statement.Location);
        Started();
        Add(new ActivityAction(label, colors is null ? null : colors with { Pattern = null }, _lane, TakeNext(), statement.Location));
    }

    /// <summary>
    ///     Creates the exception of an action without an end: at an address without its own, or at what stands wrongly
    ///     after a semicolon.
    /// </summary>
    /// <param name="index">The index of the statement that starts the action.</param>
    /// <param name="stop">The index after the last statement it may hold.</param>
    /// <returns>The exception.</returns>
    private PlantUmlException NotClosed(int index, int stop)
    {
        foreach (var statement in _statements.Skip(index).Take(stop - index))
        {
            var text = statement.Text;
            var address = text.LastIndexOf("[[", StringComparison.Ordinal);
            if (address > 0 && !text[address..].Contains("]]", StringComparison.Ordinal) && text.AsSpan(0, address).TrimEnd() is [.., ';' or '>'])
            {
                return Error("the address is not closed", statement.Locate(address), "close it with ']]'");
            }

            var rest = text[(text.LastIndexOf(';') + 1)..].Trim();
            if (rest.Length < text.Length && (rest.StartsWith("<<", StringComparison.Ordinal) || rest.StartsWith("[[", StringComparison.Ordinal)))
            {
                return Error($"'{Shorten(rest)}' is not expected after an action", statement.Location, "write stereotypes and then one address, for example ':text; <<input>> [[http://a.b]]'");
            }
        }

        return _statements[index].Text.StartsWith("::", StringComparison.Ordinal)
            ? Error("no class stands before '::', and an action would end with ';'", _statements[index].Location, "write the class of the member, 'A::b --> C', or end the action with ';'")
            : Error("the action is not closed", _statements[index].Location, "end the action with ';'");
    }

    /// <summary>
    ///     Finds the outline that the stereotypes of an action choose: the first one that names a shape counts.
    /// </summary>
    /// <param name="stereotypes">The stereotypes.</param>
    /// <returns>The outline.</returns>
    private static ActionShape ShapeOf(IReadOnlyList<string> stereotypes) =>
        stereotypes is [var only] && only.Equals("icon", StringComparison.OrdinalIgnoreCase)
            ? ActionShape.Icon
            : stereotypes.Select(s => ActionShapes.GetValueOrDefault(s.Replace("-", string.Empty, StringComparison.Ordinal))).FirstOrDefault(s => s != ActionShape.Box);

    /// <summary>
    ///     Adds a stop or an end node; right after a while loop without a break at the top level it becomes the loop's
    ///     exit (PlantUML's <c>manageSpecialStopEndAfterEndWhile</c>). In another swimlane, where PlantUML loses the line
    ///     to it, it is a node of its own.
    /// </summary>
    /// <param name="node">The node.</param>
    private void AddStopOrEnd(ActivityInstruction node)
    {
        Started();
        if (Current is ActivityList list && list.Last is ActivityWhile { HasBreak: false } loop && loop.Lane == _lane)
        {
            CountNode(node);
            loop.SpecialOut = node;
            if (HasNewText && loop.OutLink.Label is null)
            {
                loop.OutLink = loop.OutLink with { Label = _next.Label, Location = _next.Location };
            }

            return;
        }

        Add(node);
    }

    /// <summary>
    ///     Reads <c>end</c> and the statements that start with it (<c>end fork</c>, <c>end merge</c>, <c>end split</c>,
    ///     <c>end while</c>, <c>end if</c>, <c>end group</c>, <c>end switch</c>).
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="rest">The text after <c>end</c>.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadEnd(int index, string rest)
    {
        var statement = _statements[index];
        var trimmed = rest.TrimStart();
        var next = DiagramDetector.FirstWord(trimmed).ToLowerInvariant();
        var after = trimmed[next.Length..];
        switch (next)
        {
            case "":
                RequireEnd(statement, rest, "end");
                AddStopOrEnd(new ActivityEnd(_lane, _next, statement.Location));
                return index;
            case "fork" or "merge":
                EndFork(statement, next == "merge" ? ActivityForkStyle.Merge : ActivityForkStyle.Fork, after);
                return index;
            case "split":
                RequireEnd(statement, after, "end split");
                EndSplit(statement);
                return index;
            case "while":
                EndWhile(statement, after);
                return index;
            case "if":
                RequireEnd(statement, after, "end if");
                Endif(statement);
                return index;
            case "group" or "partition":
                RequireEnd(statement, after, "end group");
                CloseGroup(statement);
                return index;
        }

        throw Error($"'{Shorten(statement.Text)}' is not an activity diagram statement", statement.Location, "write 'end', 'end fork', 'end merge', 'end split', 'end while', 'end if' or 'endswitch'");
    }

    /// <summary>
    ///     Ends the flow after the last instruction (<c>kill</c>, <c>detach</c>).
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void Kill(SourceStatement statement)
    {
        if (!Current.Kill())
        {
            throw Error("'kill' or 'detach' cannot be used here", statement.Location, "write it after an action");
        }
    }

    /// <summary>
    ///     Reads <c>if (test) then (label)</c> or <c>if (test) is (value) then</c>. As in PlantUML, a test of several
    ///     lines takes no <c>is</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index after the keyword.</param>
    /// <param name="color">The fill of the diamond, or null.</param>
    private void ReadIf(SourceStatement statement, int start, Rgba32? color)
    {
        var text = statement.Text;
        var i = start;
        SkipSpace(text, ref i);
        string? when = null;
        var (noValueEnd, noLabelEnd) = (false, false);
        var withValue = !text.Contains('\n', StringComparison.Ordinal);
        var test = ReadParenthesized(text, i, rest => TryIfRest(rest, withValue, out when, ref noValueEnd, ref noLabelEnd)) ??
            throw Error($"'{Shorten(text)}' is not a valid if", statement.Location, "write for example 'if (valid?) then (yes)'");
        CheckLabel(test, statement.Location);
        CheckLabel(when, statement.Location);
        Started();
        var block = new ActivityIf(_lane, test, Keep(Label(when, statement.Location)), TakeNext(), StereotypeColor(statement) ?? color, statement.Location);
        Open(block);
    }

    /// <summary>
    ///     Reads what follows the test of an if: <c>then</c>, <c>then (label)</c>, <c>is (value) then</c>, or nothing.
    /// </summary>
    /// <param name="rest">The text after the closing parenthesis of the test.</param>
    /// <param name="withValue">Whether <c>is (value)</c> is read.</param>
    /// <param name="when">Receives the label of the then arrow, or null.</param>
    /// <param name="noValueEnd">Whether no value after <c>is</c> has an end from here on (<see cref="ReadLabel"/>).</param>
    /// <param name="noLabelEnd">The same for a label after <c>then</c>.</param>
    /// <returns>True when the text is valid.</returns>
    private bool TryIfRest(ReadOnlySpan<char> rest, bool withValue, out string? when, ref bool noValueEnd, ref bool noLabelEnd)
    {
        when = null;
        var i = 0;
        SkipSpace(rest, ref i);
        if (withValue && TryIs(rest, ref i))
        {
            SkipSpace(rest, ref i);
            when = ReadLabel(rest, i, after =>
            {
                var j = 0;
                SkipSpace(after, ref j);
                return TryWord(after, ref j, "then") && IsStereotypeEnd(after[j..]);
            }, ref noValueEnd);
            return when is { Length: > 0 };
        }

        if (TryWord(rest, ref i, "then"))
        {
            SkipSpace(rest, ref i);
            if (i < rest.Length && rest[i] == '(')
            {
                when = ReadLabel(rest, i, IsStereotypeEnd, ref noLabelEnd);
                return when is { Length: > 0 };
            }
        }

        return IsStereotypeEnd(rest[i..]);
    }

    /// <summary>
    ///     Decides whether the end of a statement is empty, a semicolon, or a stereotype.
    /// </summary>
    /// <param name="rest">The end of the statement.</param>
    /// <returns>True when nothing else follows.</returns>
    private static bool IsStereotypeEnd(ReadOnlySpan<char> rest)
    {
        var trimmed = rest.Trim().TrimStart(';');
        var i = 0;
        DiagramDetector.ReadStereotypes(trimmed, ref i);
        return i == trimmed.Length;
    }

    /// <summary>
    ///     Reads the fill in the stereotypes at the end of a statement (<c>if (a) then &lt;&lt;#red&gt;&gt;</c>). As in
    ///     PlantUML, the last color counts, and another stereotype has no effect.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>The color, or null.</returns>
    private static Rgba32? StereotypeColor(SourceStatement statement)
    {
        var end = DiagramDetector.EndOfAction(statement.Text, out var stereotypes, withAddress: false, withSemicolon: false);
        return Stereotype.ReadColors(stereotypes, null, statement, end)?.Back;
    }

    /// <summary>
    ///     Reads the word before the value of a test.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the word when it matches.</param>
    /// <returns>True for <c>is</c>, <c>equals</c> or <c>equal</c>.</returns>
    private static bool TryIs(ReadOnlySpan<char> text, ref int index) =>
        TryWord(text, ref index, "is") || TryWord(text, ref index, "equals") || TryWord(text, ref index, "equal");

    /// <summary>
    ///     Reads <c>elseif (test) then (label)</c> or <c>elseif (test) is (value) then</c> (also written <c>else if</c>),
    ///     after an optional incoming label. As in PlantUML, a test of several lines takes no <c>is</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index of the opening parenthesis of the test (or the space before it).</param>
    /// <param name="inLabel">The label of the arrow to the diamond.</param>
    /// <param name="color">The fill of the diamond, or null.</param>
    private void ReadElseIf(SourceStatement statement, int start, ActivityLink inLabel, Rgba32? color)
    {
        var text = statement.Text;
        var i = start;
        SkipSpace(text, ref i);
        var when = ActivityLink.None;
        var noEnd = false;
        var test = text.Contains('\n', StringComparison.Ordinal)
            ? null
            : ReadParenthesized(text, i, rest => TryElseIfValue(rest, statement.Location, out when, ref noEnd));
        noEnd = false;
        test ??= ReadParenthesized(text, i, rest => TryElseIfRest(rest, statement.Location, out when, ref noEnd)) ??
            throw Error($"'{Shorten(text)}' is not a valid elseif", statement.Location, "write for example 'elseif (other?) then (yes)'");
        CheckLabel(test, statement.Location);
        CheckLabel(when.Label, statement.Location);
        if (Current is not ActivityIf block)
        {
            throw Error("'elseif' must be inside an if", statement.Location, "open the if first with 'if (test) then'");
        }

        if (!block.ElseIf(Keep(inLabel), test, Keep(when), TakeNext(), StereotypeColor(statement) ?? color))
        {
            throw Error("'elseif' cannot follow 'else'", statement.Location, "write the elseif branches before the else branch");
        }
    }

    /// <summary>
    ///     Reads the value after the test of an elseif: <c>is (value)</c>, then <c>then</c> or nothing. An arrow in
    ///     parentheses may follow (<c>then (-[#red]-&gt;)</c>).
    /// </summary>
    /// <param name="rest">The text after the closing parenthesis of the test.</param>
    /// <param name="location">The location for the exception.</param>
    /// <param name="when">Receives the then arrow, with the value as its label.</param>
    /// <param name="noValueEnd">Whether no value has an end from here on (<see cref="ReadLabel"/>).</param>
    /// <returns>True when the text is valid.</returns>
    private bool TryElseIfValue(ReadOnlySpan<char> rest, PlantUmlLocation location, out ActivityLink when, ref bool noValueEnd)
    {
        when = ActivityLink.None;
        var i = 0;
        SkipSpace(rest, ref i);
        if (!TryIs(rest, ref i))
        {
            return false;
        }

        SkipSpace(rest, ref i);
        var arrow = ActivityLink.None;
        var value = ReadLabel(rest, i, after =>
        {
            var j = 0;
            SkipSpace(after, ref j);
            if (TryWord(after, ref j, "then"))
            {
                SkipSpace(after, ref j);
                if (after[j..].StartsWith("("))
                {
                    var head = DiagramDetector.EndOfArrowHead(after[(j + 1)..]);
                    if (head < 0 || !after[(j + 1 + head)..].StartsWith(")"))
                    {
                        return false;
                    }

                    TryReadArrowHead(after[(j + 1)..], location, out arrow, out _);
                    j += head + 2;
                }
            }

            return IsStereotypeEnd(after[j..]);
        }, ref noValueEnd);
        when = arrow with { Label = value, Location = location };
        return value is { Length: > 0 };
    }

    /// <summary>
    ///     Reads what follows the test of an elseif: nothing, <c>then</c>, or <c>then (label)</c>.
    /// </summary>
    /// <param name="rest">The text after the closing parenthesis of the test.</param>
    /// <param name="location">The location for the exception.</param>
    /// <param name="when">Receives the then arrow.</param>
    /// <param name="noLabelEnd">Whether no label has an end from here on (<see cref="ReadLabel"/>).</param>
    /// <returns>True when the text is valid.</returns>
    private bool TryElseIfRest(ReadOnlySpan<char> rest, PlantUmlLocation location, out ActivityLink when, ref bool noLabelEnd)
    {
        when = ActivityLink.None;
        var i = 0;
        SkipSpace(rest, ref i);
        if (TryWord(rest, ref i, "then"))
        {
            SkipSpace(rest, ref i);
            if (i < rest.Length && rest[i] == '(')
            {
                var label = ReadLabel(rest, i, IsStereotypeEnd, ref noLabelEnd);
                when = ArrowLabel(label, location);
                return label is not null;
            }
        }

        return IsStereotypeEnd(rest[i..]);
    }

    /// <summary>
    ///     Reads the text in parentheses of the arrow of a branch: a label, which an arrow may start
    ///     (<c>-&gt; label</c>, <c>-[#red]-&gt; label</c>). As in PlantUML, empty parentheses take the space of a blank.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The arrow.</returns>
    private static ActivityLink ArrowLabel(string? text, PlantUmlLocation location) =>
        TryReadArrowHead(text, location, out var link, out var label)
            ? link with { Label = label.Length == 0 ? " " : label }
            : Label(text?.Length == 0 ? " " : text, location);

    /// <summary>
    ///     Reads <c>else</c>, <c>else (label)</c>, or <c>else if (...)</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after <c>else</c>.</param>
    /// <param name="color">The fill of the diamond of an <c>else if</c>, or null.</param>
    private void ReadElse(SourceStatement statement, string rest, Rgba32? color)
    {
        var i = 0;
        SkipSpace(rest, ref i);
        if (TryWord(rest, ref i, "if"))
        {
            ReadElseIf(statement, statement.Text.Length - rest.Length + i, ActivityLink.None, color);
            return;
        }

        if (color is not null)
        {
            throw Error("a color cannot start 'else'", statement.Location, "remove the color");
        }

        string? when = null;
        if (i < rest.Length && rest[i] == '(')
        {
            when = ReadParenthesized(rest, i, IsEnd) ??
                throw Error($"'{Shorten(statement.Text)}' is not a valid else", statement.Location, "write 'else' or 'else (label)'");
        }
        else if (!IsEnd(rest))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid else", statement.Location, "write 'else' or 'else (label)'");
        }

        CheckLabel(when, statement.Location);
        if (Current is not ActivityIf block)
        {
            throw Error("'else' must be inside an if", statement.Location, "open the if first with 'if (test) then'");
        }

        if (!block.SwitchToElse(Keep(ArrowLabel(when, statement.Location)), TakeNext()))
        {
            throw Error("the if already has an else branch", statement.Location, "write one 'else' per if");
        }
    }

    /// <summary>
    ///     Reads <c>endif</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void Endif(SourceStatement statement)
    {
        if (Current is not ActivityIf block)
        {
            throw Error("'endif' must close an if", statement.Location, "remove the 'endif' or open the if first");
        }

        block.Endif(TakeNext(), StereotypeColor(statement));
        Close();
    }

    /// <summary>
    ///     Reads <c>switch (test)</c>; the test may be empty.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index after the keyword.</param>
    /// <param name="color">The fill of the diamonds, or null.</param>
    private void ReadSwitch(SourceStatement statement, int start, Rgba32? color)
    {
        var i = start;
        SkipSpace(statement.Text, ref i);
        var test = ReadParenthesized(statement.Text, i, IsStereotypeEnd) ??
            throw Error($"'{Shorten(statement.Text)}' is not a valid switch", statement.Location, "write for example 'switch (which?)'");
        CheckLabel(test, statement.Location);
        Started();
        Open(new ActivitySwitch(_lane, test, TakeNext(), StereotypeColor(statement) ?? color, statement.Location));
    }

    /// <summary>
    ///     Reads <c>case (label)</c>; the label may be empty.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index after the keyword.</param>
    private void ReadCase(SourceStatement statement, int start)
    {
        var i = start;
        SkipSpace(statement.Text, ref i);
        var label = ReadParenthesized(statement.Text, i, IsEnd) ??
            throw Error($"'{Shorten(statement.Text)}' is not a valid case", statement.Location, "write for example 'case (first)'");
        CheckLabel(label, statement.Location);
        if (Current is not ActivitySwitch block)
        {
            throw Error("'case' must be inside a switch", statement.Location, "open the switch first with 'switch (test)'");
        }

        block.Case(Keep(Label(label, statement.Location)), TakeNext());
    }

    /// <summary>
    ///     Reads <c>endswitch</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void EndSwitch(SourceStatement statement)
    {
        if (Current is not ActivitySwitch block)
        {
            throw Error("'endswitch' must close a switch", statement.Location, "remove the 'endswitch' or open the switch first");
        }

        if (block.Current is null)
        {
            throw Error("the switch has no case", statement.Location, "write for example 'case (first)' before 'endswitch'");
        }

        block.EndSwitch(TakeNext(), StereotypeColor(statement));
        Close();
    }

    /// <summary>
    ///     Reads <c>break</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after the keyword.</param>
    private void ReadBreak(SourceStatement statement, string rest)
    {
        if (!IsEnd(rest))
        {
            throw Error($"'{Shorten(statement.Text)}' has text after 'break'", statement.Location, "write 'break' alone on its line");
        }

        if (!_open.Any(b => b is ActivityWhile or ActivityRepeat or ActivitySwitch))
        {
            throw Error("'break' is outside a loop", statement.Location, "write it inside 'while', 'repeat', or 'switch', or end the flow with 'stop' or 'detach'");
        }

        Started();

        // PlantUML keeps the pending arrow for the next instruction as well
        _point = new ActivityBreak(_lane, _next, statement.Location);
        Add(_point);
        foreach (var loop in _open.OfType<ActivityWhile>())
        {
            loop.HasBreak = true;
        }
    }

    /// <summary>
    ///     Reads <c>label name</c> or <c>goto name</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="word">The keyword in lower case.</param>
    /// <param name="rest">The text after the keyword.</param>
    private void ReadJump(SourceStatement statement, string word, string rest)
    {
        var name = (rest.EndsWith(';') ? rest[..^1] : rest).Trim();
        if (name.Length == 0 || !char.IsWhiteSpace(rest[0]) || !name.All(c => char.IsLetterOrDigit(c) || c is '_' or '.'))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid {word}", statement.Location, $"write for example '{word} again'");
        }

        CheckLabel(name, statement.Location);

        // PlantUML draws no arrow into either of them
        if (word == "label" && HasNewText)
        {
            throw ActivityLayout.NoArrowFor(_next, "write it after the label");
        }

        TakeNext();
        if (word == "label")
        {
            _point = new ActivityLabel(name, _lane, statement.Location);
            _labels.Add(name);
        }
        else
        {
            var jump = new ActivityGoto(name, _lane, statement.Location);
            _point = jump;
            _jumps.Add(jump);
        }

        Add(_point);
    }

    /// <summary>
    ///     Reads <c>while (test)</c> or <c>while (test) is (label)</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index after the keyword.</param>
    /// <param name="color">The fill of the diamond, or null.</param>
    private void ReadWhile(SourceStatement statement, int start, Rgba32? color)
    {
        var text = statement.Text;
        var i = start;
        SkipSpace(text, ref i);
        if (TryWord(text, ref i, "end"))
        {
            EndWhile(statement, text[i..]);
            return;
        }

        string? yes = null;
        var noLabelEnd = false;
        var test = ReadParenthesized(text, i, rest => TryLabeledRest(rest, out yes, ref noLabelEnd)) ??
            throw Error($"'{Shorten(text)}' is not a valid while", statement.Location, "write for example 'while (more?) is (yes)'");
        CheckLabel(test, statement.Location);
        CheckLabel(yes, statement.Location);
        Started();

        Keep(Label(yes, statement.Location));

        // PlantUML keeps the pending arrow for the first instruction of the body as well
        Open(new ActivityWhile(_lane, test, yes, _next, StereotypeColor(statement) ?? color, statement.Location));
    }

    /// <summary>
    ///     Reads what may follow a while test: nothing, or <c>is (label)</c> / <c>equals (label)</c>.
    /// </summary>
    /// <param name="rest">The text after the closing parenthesis of the test.</param>
    /// <param name="label">Receives the label, or null.</param>
    /// <param name="noLabelEnd">Whether no label has an end from here on (<see cref="ReadLabel"/>).</param>
    /// <returns>True when the text is valid.</returns>
    private bool TryLabeledRest(ReadOnlySpan<char> rest, out string? label, ref bool noLabelEnd)
    {
        label = null;
        var i = 0;
        SkipSpace(rest, ref i);
        if (TryIs(rest, ref i))
        {
            SkipSpace(rest, ref i);
            label = ReadLabel(rest, i, IsStereotypeEnd, ref noLabelEnd);
            return label is { Length: > 0 };
        }

        return IsStereotypeEnd(rest[i..]);
    }

    /// <summary>
    ///     Reads <c>endwhile</c> or <c>endwhile (label)</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after the keyword.</param>
    private void EndWhile(SourceStatement statement, string rest)
    {
        var i = 0;
        SkipSpace(rest, ref i);
        string? exit = null;
        if (i < rest.Length && rest[i] == '(')
        {
            exit = ReadParenthesized(rest, i, IsEnd);
            if (exit is not { Length: > 0 })
            {
                throw Error($"'{Shorten(statement.Text)}' is not a valid endwhile", statement.Location, "write 'endwhile' or 'endwhile (label)'");
            }
        }
        else if (!IsEnd(rest))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid endwhile", statement.Location, "write 'endwhile' or 'endwhile (label)'");
        }

        CheckLabel(exit, statement.Location);
        if (Current is not ActivityWhile loop)
        {
            throw Error("'endwhile' must close a while loop", statement.Location, "remove the 'endwhile' or open the loop first");
        }

        var hasNewText = HasNewText;
        loop.SetIncoming(TakeNext(), hasNewText);
        if (exit is not null)
        {
            loop.OutLink = Keep(loop.OutLink with { Label = exit, Location = statement.Location });
        }

        Close();
    }

    /// <summary>
    ///     Reads <c>repeat</c>, <c>repeat :label;</c>, or <c>repeat while ...</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index after the keyword.</param>
    /// <param name="color">The fill of the start, or null.</param>
    private void ReadRepeat(SourceStatement statement, int start, Rgba32? color)
    {
        var text = statement.Text;
        var i = start;
        SkipSpace(text, ref i);
        if (TryWord(text, ref i, "while"))
        {
            RepeatWhile(statement, text[i..]);
            return;
        }

        var hasAction = i < text.Length && text[i] == ':';
        var rest = text[(hasAction ? i + 1 : i)..];
        var end = DiagramDetector.EndOfAction(rest, out var stereotypes, withAddress: false);
        if (hasAction ? end < 0 : !IsStereotypeEnd(rest))
        {
            throw Error($"'{Shorten(text)}' is not a valid repeat", statement.Location, "write 'repeat' or 'repeat :label;'");
        }

        Started();
        color = StereotypeColor(statement) ?? color;
        ActivityAction? action = null;
        if (hasAction)
        {
            CheckLabel(rest[..end], statement.Location);
            action = new ActivityAction(rest[..end], color is null ? null : new ElementColors(color, null, null, null, null), _lane, ActivityLink.None, statement.Location) { Shape = ShapeOf(stereotypes) };
        }

        Open(new ActivityRepeat(_lane, action, TakeNext(), color, statement.Location));
    }

    /// <summary>
    ///     Reads <c>repeat while (test) is (yes) not (no)</c> and its shorter forms, with an optional arrow back.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after <c>repeat while</c>.</param>
    private void RepeatWhile(SourceStatement statement, string rest)
    {
        var i = 0;
        SkipSpace(rest, ref i);
        string? test = null;
        string? yes = null;
        string? exit = null;
        var back = ActivityLink.None;
        if (rest.Contains('\n', StringComparison.Ordinal))
        {
            (test, yes) = SplitLongTest(rest[(i + 1)..rest.LastIndexOf(')')]);
        }
        else if (i < rest.Length && rest[i] == '(')
        {
            test = ReadRepeatTest(rest, i, statement.Location, out yes, out exit, out back) ??
                throw Error($"'{Shorten(statement.Text)}' is not a valid repeat while", statement.Location, "write for example 'repeat while (more?) is (yes) not (no)'");
        }
        else if (!TryArrowEnd(rest.AsSpan(i), statement.Location, out back))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid repeat while", statement.Location, "write for example 'repeat while (more?) is (yes) not (no)'");
        }

        CheckLabel(test, statement.Location);
        CheckLabel(yes, statement.Location);
        CheckLabel(exit, statement.Location);
        Started();
        if (Current is not ActivityRepeat loop)
        {
            throw Error("'repeat while' must close a repeat loop", statement.Location, "open the loop first with 'repeat'");
        }

        Keep(Label(yes, statement.Location));
        Keep(Label(exit, statement.Location));
        loop.SetTest(test, yes, exit, TakeNext(), Keep(back));
        loop.LaneOut = _lane;

        // (a stereotype after an arrow is part of the arrow's text)
        if (back.Label is null && statement.Text.EndsWith(">>", StringComparison.Ordinal))
        {
            loop.ExitColor = StereotypeColor(statement);
        }

        Close();
    }

    /// <summary>
    ///     Reads the test of a <c>repeat while</c> that has several lines. As in PlantUML, all up to the last closing
    ///     parenthesis is the test, but one <c>) is (</c> in it starts the label of the arrow back.
    /// </summary>
    /// <param name="text">The text between the first and the last parenthesis.</param>
    /// <returns>The test, and the label or null.</returns>
    private static (string Test, string? Yes) SplitLongTest(string text)
    {
        // Only the first line may have \n for a new line
        var lines = text.Split('\n').Select((line, n) => n == 0 ? line : SourceStatement.JoinLines([line.Trim()])).ToList();
        if (lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        var splits = lines.Select((line, n) => (Line: n, Span: FindIs(line))).Where(s => s.Span.End > 0).ToList();
        if (splits is not [var (at, (start, end))])
        {
            return (string.Join('\n', lines), null);
        }

        return (
            string.Join('\n', lines.Take(at).Append(lines[at][..start])),
            string.Join('\n', lines.Skip(at + 1).Prepend(lines[at][end..])));

        static (int Start, int End) FindIs(string line)
        {
            for (var close = line.IndexOf(')', StringComparison.Ordinal); close >= 0; close = line.IndexOf(')', close + 1))
            {
                var i = close + 1;
                SkipSpace(line, ref i);
                if (TryIs(line, ref i))
                {
                    SkipSpace(line, ref i);
                    if (i < line.Length && line[i] == '(')
                    {
                        return (close, i + 1);
                    }
                }
            }

            return default;
        }
    }

    /// <summary>
    ///     Reads the test of a repeat loop and what follows it: <c>is (yes)</c>, <c>not (no)</c>, both, or neither, then
    ///     an optional arrow back. As in PlantUML, the form with the most labels counts, with the shortest texts that
    ///     fit; without a label, the test is as long as it can be.
    /// </summary>
    /// <param name="text">The text after <c>repeat while</c>.</param>
    /// <param name="open">The index of the opening parenthesis of the test.</param>
    /// <param name="location">The location for the exception.</param>
    /// <param name="yes">Receives the label of the arrow back.</param>
    /// <param name="exit">Receives the label of the exit arrow.</param>
    /// <param name="back">Receives the arrow back.</param>
    /// <returns>The test, or null when the text is not valid.</returns>
    private string? ReadRepeatTest(string text, int open, PlantUmlLocation location, out string? yes, out string? exit, out ActivityLink back)
    {
        foreach (var (withYes, withExit) in ((bool, bool)[])[(true, true), (false, true), (true, false)])
        {
            string? when = null;
            string? not = null;
            var link = ActivityLink.None;
            var (noWhenEnd, noNotEnd) = (false, false);
            bool IsBack(ReadOnlySpan<char> rest) => TryArrowEnd(rest, location, out link);
            bool IsExit(ReadOnlySpan<char> rest)
            {
                var i = 0;
                SkipSpace(rest, ref i);
                if (!TryWord(rest, ref i, "not"))
                {
                    return false;
                }

                SkipSpace(rest, ref i);
                not = ReadLabel(rest, i, IsBack, ref noNotEnd);
                return not is { Length: > 0 };
            }

            bool IsYes(ReadOnlySpan<char> rest)
            {
                var i = 0;
                SkipSpace(rest, ref i);
                if (!TryIs(rest, ref i))
                {
                    return false;
                }

                SkipSpace(rest, ref i);
                when = ReadLabel(rest, i, withExit ? IsExit : IsBack, ref noWhenEnd);
                return when is { Length: > 0 };
            }

            if (ReadParenthesized(text, open, withYes ? IsYes : IsExit) is { } test)
            {
                (yes, exit, back) = (when, not, link);
                return test;
            }
        }

        (yes, exit, back) = (null, null, ActivityLink.None);
        for (var close = text.LastIndexOf(')'); close > open; close = text.LastIndexOf(')', close - 1))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (TryArrowEnd(text.AsSpan(close + 1), location, out back))
            {
                return text[(open + 1)..close];
            }
        }

        return null;
    }

    /// <summary>
    ///     Reads the optional arrow at the end of <c>repeat while</c>: nothing, <c>-&gt; label</c>, or
    ///     <c>-[#color]-&gt; label</c>.
    /// </summary>
    /// <param name="rest">The end of the statement.</param>
    /// <param name="location">The location for the exception.</param>
    /// <param name="back">Receives the arrow.</param>
    /// <returns>True when the text is valid.</returns>
    private static bool TryArrowEnd(ReadOnlySpan<char> rest, PlantUmlLocation location, out ActivityLink back)
    {
        back = ActivityLink.None;
        var trimmed = rest.Trim();
        if (IsStereotypeEnd(trimmed))
        {
            return true;
        }

        if (!TryReadArrowHead(trimmed, location, out var link, out var after))
        {
            return false;
        }

        var label = after.Trim().TrimEnd(';').Trim();
        back = label.Length == 0 ? link : link with { Label = label };
        return true;
    }

    /// <summary>
    ///     Reads <c>backward :label;</c>, with optional arrow labels in parentheses before and after it. Without those,
    ///     the label may go on over the following lines, up to one that ends an action.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="start">The index after the keyword.</param>
    /// <param name="incoming">The label of the arrow into the backward action.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadBackward(int index, int start, ActivityLink incoming)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var i = start;
        SkipSpace(text, ref i);
        var (semicolon, open) = DiagramDetector.EndOfBackward(text, i, out var stereotypes);
        if (i >= text.Length || text[i] != ':' || (semicolon < 0 && text.StartsWith('(')))
        {
            throw Error($"'{Shorten(text)}' is not a valid backward", statement.Location, "write for example 'backward :retry;'");
        }

        string label;
        var outgoing = ActivityLink.None;
        if (semicolon >= 0)
        {
            label = text[(i + 1)..semicolon];
            outgoing = open < 0 ? outgoing : ArrowLabel(text[(open + 1)..^1], statement.Location);
        }
        else
        {
            var last = index + 1;
            var end = -1;
            while (last < _statements.Count && (end = DiagramDetector.EndOfAction(_statements[last].Text, out stereotypes, withAddress: false)) < 0)
            {
                last++;
            }

            if (last == _statements.Count)
            {
                throw Error("the backward is not closed", statement.Location, "end it with ';'");
            }

            label = JoinText(index, last, text[(i + 1)..].TrimStart(), _statements[last].Text[..end]);
            index = last;
        }

        CheckLabel(label, statement.Location);
        CheckLabel(outgoing.Label, statement.Location);
        Started();
        Keep(incoming);
        Keep(outgoing);
        switch (Current)
        {
            case ActivityRepeat { Backward: null } repeat:
                repeat.SetBackward(Action(_lane), incoming, outgoing);
                break;
            case ActivityWhile { Backward: null } loop:
                // PlantUML loses a text before it
                if (HasNewText)
                {
                    var before = TakeNext();
                    incoming = string.IsNullOrWhiteSpace(incoming.Label) ? before : throw ActivityLayout.NoRoomFor(incoming, before.Label!);
                }

                loop.SetBackward(Action(loop.Lane), incoming, outgoing);
                break;
            case ActivityRepeat or ActivityWhile:
                throw Error("the loop already has a 'backward'", statement.Location, "write one 'backward' per loop");
            default:
                throw Error("'backward' must be inside a repeat or while loop", statement.Location, "write it before 'repeat while' or 'endwhile'");
        }

        return index;

        // (PlantUML reads its colors and draws none of them)
        ActivityAction Action(ActivityLane? lane) => new(label, null, lane, ActivityLink.None, statement.Location) { Shape = ShapeOf(stereotypes) };
    }

    /// <summary>
    ///     Reads <c>fork</c>, <c>fork again</c>, or <c>fork end</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after <c>fork</c>.</param>
    private void ReadFork(SourceStatement statement, string rest)
    {
        var i = 0;
        SkipSpace(rest, ref i);
        if (TryWord(rest, ref i, "again"))
        {
            RequireEnd(statement, rest[i..], "fork again");
            if (Current is not ActivityFork fork)
            {
                throw Error("'fork again' must be inside a fork", statement.Location, "open the fork first with 'fork'");
            }

            fork.Last.OutLink = TakeNext();
            fork.ForkAgain(_lane);
            return;
        }

        if (TryWord(rest, ref i, "end"))
        {
            EndFork(statement, ActivityForkStyle.Fork, rest[i..]);
            return;
        }

        RequireEnd(statement, rest, "fork");
        Started();
        Open(new ActivityFork(_lane, TakeNext(), statement.Location));
    }

    /// <summary>
    ///     Reads <c>end fork</c> or <c>end merge</c> with an optional <c>{label}</c>; the braces are part of the label.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="style">How the fork ends.</param>
    /// <param name="rest">The text after the keywords.</param>
    private void EndFork(SourceStatement statement, ActivityForkStyle style, string rest)
    {
        var trimmed = rest.Trim().TrimEnd(';').Trim();
        string? label = null;
        if (trimmed.StartsWith('{') && trimmed.EndsWith('}') && trimmed.Length > 2)
        {
            label = trimmed;
        }
        else if (trimmed.Length > 0)
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid end of a fork", statement.Location, "write 'end fork', 'end fork {label}' or 'end merge'");
        }

        CheckLabel(label, statement.Location);
        if (Current is not ActivityFork fork)
        {
            throw Error("'end fork' must close a fork", statement.Location, "open the fork first with 'fork'");
        }

        fork.Style = style;
        fork.Label = Keep(Label(label, statement.Location)).Label;
        fork.LaneOut = _lane;
        fork.Finished = true;
        fork.Last.OutLink = TakeNext();
        Close();
    }

    /// <summary>
    ///     Reads <c>split</c>, <c>split again</c>, or <c>split end</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after <c>split</c>.</param>
    private void ReadSplit(SourceStatement statement, string rest)
    {
        var i = 0;
        SkipSpace(rest, ref i);
        if (TryWord(rest, ref i, "again"))
        {
            RequireEnd(statement, rest[i..], "split again");
            if (Current is not ActivitySplit split)
            {
                throw Error("'split again' must be inside a split", statement.Location, "open the split first with 'split'");
            }

            split.Last.OutLink = TakeNext();
            split.SplitAgain();
            return;
        }

        if (TryWord(rest, ref i, "end"))
        {
            RequireEnd(statement, rest[i..], "split end");
            EndSplit(statement);
            return;
        }

        RequireEnd(statement, rest, "split");
        Open(new ActivitySplit(_lane, TakeNext(), statement.Location));
    }

    /// <summary>
    ///     Reads <c>end split</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void EndSplit(SourceStatement statement)
    {
        if (Current is not ActivitySplit split)
        {
            throw Error("'end split' must close a split", statement.Location, "open the split first with 'split'");
        }

        split.Last.OutLink = TakeNext();
        Close();
    }

    /// <summary>
    ///     Reads a group: <c>partition [#color] [Name] [#color] [&lt;&lt;x&gt;&gt;] {</c>, or the same with <c>group</c>,
    ///     <c>package</c>, <c>rectangle</c> or <c>card</c>. The brace may be missing.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="keyword">The keyword.</param>
    /// <param name="rest">The text after the keyword.</param>
    private void ReadGroup(SourceStatement statement, string keyword, string rest)
    {
        var name = rest.TrimStart();
        if (name.EndsWith('{'))
        {
            name = name[..^1];
        }

        // A color before the name counts more than one after it. #red{, #1 and ##red are names: a color has a blank after
        // it and more than one character
        Rgba32? before = null;
        if (name.StartsWith('#') && !name.StartsWith("##", StringComparison.Ordinal) && DiagramDetector.EndOfColor(name, 0) is > 2 and var end && end < name.Length && char.IsWhiteSpace(name[end]))
        {
            var i = 0;
            before = ElementColors.Read(name[..end], ref i, statement.Location)?.Back;
            name = name[end..].TrimStart();
        }

        // PlantUML shows no stereotype here (<<>> is none)
        name = name.TrimEnd();
        var quoted = name.StartsWith('"') ? name.IndexOf('"', 1) : -1;
        if (name.EndsWith(">>", StringComparison.Ordinal) && name.IndexOf("<<", quoted + 1, StringComparison.Ordinal) is var stereotype and >= 0 && name.Length > stereotype + 4)
        {
            name = name[..stereotype].TrimEnd();
        }

        // Colors may be written before or after the name; PlantUML draws the background alone
        Rgba32? fill = null;
        if (DiagramDetector.ColorsAtEnd(name) is var last and > 0)
        {
            var i = last;
            fill = ElementColors.Read(name, ref i, statement.Location)?.Back;
            name = name[..last].TrimEnd();
        }

        // (PlantUML takes the marks of an element away as well: (C), [K], :R:)
        if (name.Length >= 2 && (name[0], name[^1]) is ('"', '"') or ('(', ')') or ('[', ']') or (':', ':'))
        {
            name = name[1..^1];
        }

        // (as in PlantUML, a frame without a name still has a blank after its keyword)
        if (rest.Length == 0 || !char.IsWhiteSpace(rest[0]))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid {keyword}", statement.Location, $"write for example '{keyword} Name {{'");
        }

        CheckLabel(name, statement.Location);
        Started();

        // PlantUML keeps the pending arrow for the first instruction of the group as well
        Open(new ActivityGroup(_lane, Enum.Parse<ActivityFrame>(keyword, ignoreCase: true), name, before ?? fill, _next, statement.Location));
    }

    /// <summary>
    ///     Closes a group (<c>}</c>, <c>end group</c>).
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void CloseGroup(SourceStatement statement)
    {
        if (Current is not ActivityGroup)
        {
            throw Error($"'{Shorten(statement.Text)}' does not close a group", statement.Location, "open the group first with 'partition Name {'");
        }

        Close();
    }

    /// <summary>
    ///     Reads a statement that starts with a parenthesis: a connector <c>(A)</c>, or an elseif or backward with the
    ///     label of the arrow into it (<c>(label) elseif (...)</c>).
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="start">The index of the parenthesis in the statement.</param>
    /// <param name="color">The color written before it, or null.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadParenthesisStatement(int index, int start, Rgba32? color)
    {
        var statement = _statements[index];
        var text = statement.Text;

        // The label ends at the first parenthesis with one of the words after it
        for (var close = text.IndexOf(')', start); close > 0; close = text.IndexOf(')', close + 1))
        {
            var i = close + 1;
            SkipSpace(text, ref i);
            var isBackward = TryWord(text, ref i, "backward");
            if (!isBackward && !TryElseIf(text, ref i))
            {
                continue;
            }

            var inLabel = ArrowLabel(text[(start + 1)..close], statement.Location);
            CheckLabel(inLabel.Label, statement.Location);
            if (isBackward)
            {
                return ReadBackward(index, i, inLabel);
            }

            ReadElseIf(statement, i, inLabel, color);
            return index;
        }

        ReadSpot(statement, start, color);
        return index;

        static bool TryElseIf(string text, ref int index)
        {
            var i = index;
            if (TryWord(text, ref index, "elseif"))
            {
                return true;
            }

            if (!TryWord(text, ref i, "else"))
            {
                return false;
            }

            SkipSpace(text, ref i);
            index = i;
            return TryWord(text, ref index, "if");
        }
    }

    /// <summary>
    ///     Reads a connector <c>(A)</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index of the opening parenthesis.</param>
    /// <param name="color">The fill, or null.</param>
    private void ReadSpot(SourceStatement statement, int start, Rgba32? color)
    {
        var text = statement.Text;
        var body = text[start..].TrimEnd(';').TrimEnd();
        if (body.Length < 3 || body[0] != '(' || body[^1] != ')' || body[1..^1].EnumerateRunes().Count() != 1 || char.IsWhiteSpace(body[1]))
        {
            throw Error($"'{Shorten(text)}' is not a valid connector", statement.Location, "write a connector as one character in parentheses, for example '(A)'");
        }

        Started();
        Add(new ActivitySpot(body[1..^1], color, _lane, TakeNext(), statement.Location));
    }

    /// <summary>
    ///     Reads an arrow (<c>-&gt;</c>, <c>-&gt; label;</c>, <c>-[#color,dashed]-&gt; label;</c>), whose label may have
    ///     several lines. As in PlantUML, any other statement that starts with a dash is an action of a list, also an
    ///     arrow whose label no semicolon ends.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadArrow(int index)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var last = DiagramDetector.EndOfArrowText(_statements, index, ref _semicolon);
        if (!TryReadArrowHead(text, statement.Location, out var link, out var after)
            || after.Trim() is var rest && rest.Length > 0 && last == index && !rest.EndsWith(';'))
        {
            ReadListAction(statement);
            return index;
        }

        var label = last > index ? JoinText(index, last, rest, _statements[last].Text[..^1])
            : rest.Length > 0 ? rest[..^1] : string.Empty;
        CheckLabel(label, statement.Location);

        // A color or style replaces the pending arrow
        if (link.HasRainbow)
        {
            ColorNext(link);
        }

        if (label.Length > 0)
        {
            var written = Keep(Label(label, statement.Location));
            if (Current is ActivityWhile { Body.Last: null } body)
            {
                if (!string.IsNullOrWhiteSpace(body.Yes))
                {
                    throw ActivityLayout.NoRoomFor(written, body.Yes);
                }

                body.Yes = label;
            }
            else
            {
                _next = _next with { Label = label, Location = statement.Location };
            }
        }

        return last;
    }

    /// <summary>
    ///     Reads <c>link #color</c>, the color of the next arrow.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after the keyword.</param>
    private void ReadLinkColor(SourceStatement statement, string rest)
    {
        var text = (rest.EndsWith(';') ? rest[..^1] : rest).Trim();
        var i = 0;
        if (ReadLeadingColor(text, ref i, statement.Location) is not { } color || i < text.Length)
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid link", statement.Location, "write for example 'link #red'");
        }

        ColorNext(new ActivityLink(null, color, ActivityLinkStyle.Normal, statement.Location));
    }

    /// <summary>
    ///     Sets the color and the style of the next arrow, and of the exit of a loop or an if just before (PlantUML's
    ///     <c>setColorNextArrow</c>).
    /// </summary>
    /// <param name="link">The arrow.</param>
    private void ColorNext(ActivityLink link)
    {
        if (LastOf(Current) is ActivityWhile loop)
        {
            loop.OutLink = link with { Label = loop.OutLink.Label, Location = loop.OutLink.Location };
        }
        else if (LastOf(Current) is ActivityIf branches)
        {
            branches.OutLink = link;
        }

        _next = link with { Label = _next.Label, Location = _next.Label is null ? link.Location : _next.Location };
    }

    /// <summary>
    ///     Reads the head of an arrow: <c>-&gt;</c> or <c>-[options]-&gt;</c>.
    /// </summary>
    /// <param name="text">The text, which starts with the arrow.</param>
    /// <param name="location">The location for the exception.</param>
    /// <param name="link">Receives the arrow's colors and styles.</param>
    /// <param name="after">Receives the text after the arrow.</param>
    /// <returns>True when the text starts with an arrow.</returns>
    private static bool TryReadArrowHead(ReadOnlySpan<char> text, PlantUmlLocation location, out ActivityLink link, out string after)
    {
        link = ActivityLink.None with { Location = location };
        after = string.Empty;
        var end = DiagramDetector.EndOfArrowHead(text);
        if (end < 0)
        {
            return false;
        }

        after = text[end..].ToString();
        if (end > 2)
        {
            var parts = text[2..(end - 3)].ToString().Split(';').Select(part => ReadArrowOptions(part, location)).ToList();
            link = link with { Color = parts[0].Color, Style = parts[0].Style, MoreColors = parts[1..] };
        }

        return true;
    }

    /// <summary>
    ///     Reads one color of an arrow with its style, with commas between them. Of two colors, the last counts.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="location">The location for the exception.</param>
    /// <returns>The color, or null for the theme's, and the style.</returns>
    private static (Rgba32? Color, ActivityLinkStyle Style) ReadArrowOptions(string options, PlantUmlLocation location)
    {
        Rgba32? color = null;
        var style = ActivityLinkStyle.Normal;
        foreach (var option in options.Split(','))
        {
            switch (option.ToLowerInvariant())
            {
                case "dashed":
                    style = ActivityLinkStyle.Dashed;
                    break;
                case "dotted":
                    style = ActivityLinkStyle.Dotted;
                    break;
                case "bold":
                    style = ActivityLinkStyle.Bold;
                    break;
                case "hidden":
                    style = ActivityLinkStyle.Hidden;
                    break;
                case "plain":
                    break;
                default:
                    color = SkinParams.TryParseColor(option, out var parsed)
                        ? parsed
                        : throw Unsupported($"the arrow option '{Shorten(option)}' is not drawn", location);
                    break;
            }
        }

        return (color, style);
    }

    /// <summary>
    ///     Reads a swimlane: <c>|Name|</c>, <c>|#color|Name|</c>, or <c>|Name| label</c>. Blanks belong to the name
    ///     and to the label, as in PlantUML: <c>| A |</c> is not <c>|A|</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadSwimlane(SourceStatement statement)
    {
        var parts = statement.Text[1..].Split('|');
        Rgba32? color = null;
        var at = 0;
        if (parts.Length >= 3 && parts[0].StartsWith('#'))
        {
            if (!SkinParams.TryParseColor(parts[0], out var parsed))
            {
                throw Error($"'{Shorten(parts[0])}' is not a color", statement.Location, "write a color such as #LightBlue");
            }

            color = parsed;
            at = 1;
        }

        if (parts.Length < at + 2 || parts[at].Length == 0)
        {
            throw Error($"'{Shorten(statement.Text)}' is not a valid swimlane", statement.Location, "write a swimlane as '|Name|' or '|#color|Name|'");
        }

        var label = string.Join('|', parts[(at + 1)..]);
        SwitchLane(statement, parts[at], color, label.Length == 0 ? null : label);
    }

    /// <summary>
    ///     Reads <c>swimlane Name</c> or <c>swimlane Name as Label</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="rest">The text after the keyword.</param>
    private void ReadSwimlaneKeyword(SourceStatement statement, string rest)
    {
        var text = rest.Trim();
        var i = 0;
        var color = ReadLeadingColor(text, ref i, statement.Location);
        text = text[i..];
        string? label = null;
        var asIndex = text.IndexOf(" as ", StringComparison.OrdinalIgnoreCase);
        if (asIndex > 0)
        {
            label = text[(asIndex + 4)..].Trim();
            text = text[..asIndex].Trim();
        }

        if (text.Length == 0)
        {
            throw Error("the swimlane has no name", statement.Location, "write for example 'swimlane Kitchen'");
        }

        SwitchLane(statement, text, color, label);
    }

    /// <summary>
    ///     Makes a swimlane current, declaring it on first use (PlantUML allows swimlanes only before the first
    ///     instruction or when the diagram started with one).
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="name">The name.</param>
    /// <param name="color">The fill, or null.</param>
    /// <param name="label">The title, or null for the name.</param>
    private void SwitchLane(SourceStatement statement, string name, Rgba32? color, string? label)
    {
        _lanesAllowed ??= true;
        if (_lanesAllowed == false)
        {
            throw Error("a swimlane must be declared at the start of the diagram", statement.Location, "declare the first swimlane before the first instruction");
        }

        CheckLabel(name, statement.Location);
        CheckLabel(label, statement.Location);
        var lane = _lanes.Find(l => l.Name == name);
        if (lane is null)
        {
            if (_lanes.Count >= _limits.MaxNodes)
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.LimitExceeded,
                    string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxNodes} swimlanes"),
                    statement.Location,
                    "split the diagram, or raise PlantUmlLimits.MaxNodes when the source is trusted");
            }

            lane = new ActivityLane(name, _lanes.Count, statement.Location);
            _lanes.Add(lane);
        }

        lane.Fill = color ?? lane.Fill;
        if (label is not null)
        {
            lane.Display = label;
        }

        _lane = lane;
    }

    /// <summary>
    ///     Reads a note: <c>note left|right [&lt;&lt;x&gt;&gt;] [#color] : text</c>, or the same without a colon and the
    ///     text on the following lines up to <c>end note</c>.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="floating">Whether the note is a floating note.</param>
    /// <param name="start">The index after the <c>note</c> keyword.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadNote(int index, bool floating, int start)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var i = start;
        SkipSpace(text, ref i);
        var position = ActivityNotePosition.Left;
        if (TryWord(text, ref i, "right"))
        {
            position = ActivityNotePosition.Right;
        }
        else
        {
            TryWord(text, ref i, "left");
        }

        SkipSpace(text, ref i);

        // (PlantUML shows no stereotype of a note and draws no line style at it)
        Stereotype.ReadNames(text, ref i);
        var colors = ElementColors.Read(text, ref i, statement.Location);
        Stereotype.ReadNames(text, ref i);

        string note;
        if (i < text.Length && text[i] == ':')
        {
            note = text[(i + 1)..].Trim();
        }
        else if (i == text.Length)
        {
            (note, index) = SvekSyntax.ReadBlock(_statements, index, "end note", "the note");
        }
        else
        {
            throw Error($"'{Shorten(text[i..])}' is not expected in a note", statement.Location, "write the text after a colon, or on the next lines up to 'end note'");
        }

        CheckLabel(note, statement.Location);
        _notes.Add(new ActivityNote(note, position, floating, colors is null ? null : colors with { Pattern = null }, _lane, statement.Location));
        if (!Current.AddNote(_notes[^1]))
        {
            // (Only the last instruction read refuses a note, and only when it is one of these)
            var word = _point switch
            {
                ActivityBreak => "break",
                ActivityLabel => "label",
                _ => "goto",
            };
            throw Error(string.Create(CultureInfo.InvariantCulture, $"the '{word}' in line {_point!.Location.Line} takes no note"), statement.Location, "write the note after an action");
        }

        return index;
    }

    /// <summary>
    ///     Reads a floating note: <c>floating note left|right ...</c>.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadFloatingNote(int index)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var i = "floating".Length;
        SkipSpace(text, ref i);
        if (!TryWord(text, ref i, "note"))
        {
            throw Error($"'{Shorten(text)}' is not a valid note", statement.Location, "write for example 'floating note right: text'");
        }

        return ReadNote(index, true, i);
    }

    /// <summary>
    ///     Creates the rendering of an arrow with only a label.
    /// </summary>
    /// <param name="label">The label, or null.</param>
    /// <param name="location">The location of the statement with the label.</param>
    /// <returns>The rendering.</returns>
    private static ActivityLink Label(string? label, PlantUmlLocation location) =>
        label is { Length: > 0 } ? ActivityLink.None with { Label = label, Location = location } : ActivityLink.None;
}
