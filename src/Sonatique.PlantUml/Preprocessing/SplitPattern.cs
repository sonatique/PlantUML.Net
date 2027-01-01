using System.Globalization;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The regular expression of <c>%splitstr_regex</c>, in the syntax of Java and with its order: the first way that fits
///     is taken, and not the longest.
/// </summary>
/// <remarks>
///     The engines of .NET read this syntax in another way, and either have no bound for their work or miss matches. Here
///     the pattern becomes a list of steps, and each step that is taken charges the budget. So a pattern that tries
///     very many ways ends there, on every computer at the same step.
/// </remarks>
internal sealed class SplitPattern
{
    /// <summary>The most steps that are made for a pattern. Its counts are written out, and a group copies its steps once more.</summary>
    private const int MostSteps = 10_000;

    /// <summary>The most ways that are kept to be tried later; one takes 8 bytes.</summary>
    private const int MostWays = 1_000_000;

    /// <summary>The most forks that are remembered, 6 for each character of the longest text; one takes about 30 bytes.</summary>
    private const int MostTried = 320_000;

    /// <summary>The units to remember a fork, on top of one for 8 groups that repeat, whose places are looked at.</summary>
    private const int UnitsOfTried = 2;

    /// <summary>The units of a character of the pattern, for which a letter in any case takes 300 bytes and 400 ns.</summary>
    private const long UnitsOfElement = 10;

    /// <summary>The units of a step, which has 32 bytes and is copied while the lists grow.</summary>
    private const long UnitsOfStep = 3;

    /// <summary>The names of the kinds of characters (<c>\p{Lu}</c>), in the order of <see cref="UnicodeCategory"/>.</summary>
    private static readonly string[] Categories =
    [
        "Lu", "Ll", "Lt", "Lm", "Lo", "Mn", "Mc", "Me", "Nd", "Nl", "No", "Zs", "Zl", "Zp", "Cc", "Cf", "Cs", "Co", "Pc", "Pd", "Ps", "Pe", "Pi", "Pf",
        "Po", "Sm", "Sc", "Sk", "So", "Cn",
    ];

    /// <summary>The pattern.</summary>
    private readonly string _pattern;

    /// <summary>Charges work to the budget of the call.</summary>
    private readonly Action<long> _charge;

    /// <summary>The steps; a match ends behind the last one.</summary>
    private readonly List<Step> _steps;

    /// <summary>
    ///     The ways to try later: a step and the place in the text. A negative number is no step but the complement of a
    ///     slot, which gets its old place back.
    /// </summary>
    private readonly Stack<(int Step, int Place)> _ways = new();

    /// <summary>The place where the last turn of each repetition began.</summary>
    private readonly int[] _slots;

    /// <summary>
    ///     The forks that were reached: the step, the place in the text, and a bit for each slot with that place. No other
    ///     slot can end a repetition from there on, so the same three lead to the same end.
    /// </summary>
    private readonly HashSet<(int Step, int Place, uint Slots, uint HigherSlots)> _tried = [];

    /// <summary>The index of the next character of the pattern.</summary>
    private int _index;

    /// <summary>The number of steps made so far, also of those that a count <c>{0}</c> leaves out again.</summary>
    private long _made;

    /// <summary>The number of repetitions with a slot.</summary>
    private int _slotCount;

    /// <summary>The number of groups around the next character.</summary>
    private int _depth;

    /// <summary>Whether <c>(?i)</c> holds.</summary>
    private bool _ignoresCase;

    /// <summary>
    ///     Reads a pattern.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <exception cref="PlantUmlException">Thrown, without a place, when the pattern is wrong, too large, or not supported.</exception>
    public SplitPattern(string pattern, Action<long> charge)
    {
        _pattern = pattern;
        _charge = charge;
        charge(UnitsOfElement * pattern.Length);
        _steps = ReadChoice();
        if (_index < pattern.Length)
        {
            throw Error(_index, "')' closes nothing");
        }

        _slots = new int[_slotCount];
    }

    /// <summary>
    ///     What a step does.
    /// </summary>
    private enum Kind
    {
        /// <summary>Takes a character.</summary>
        Character,

        /// <summary>Goes on at the start of the text only.</summary>
        Start,

        /// <summary>Goes on at the end of the text only.</summary>
        End,

        /// <summary>Goes on at the end of the text, or before a line end there.</summary>
        LastLineEnd,

        /// <summary>Goes on where a word starts or ends.</summary>
        WordBorder,

        /// <summary>Goes on where no word starts or ends.</summary>
        NoWordBorder,

        /// <summary>Goes to <see cref="Step.Next"/>, and to <see cref="Step.Other"/> when that leads nowhere.</summary>
        Fork,

        /// <summary>Goes to <see cref="Step.Next"/>.</summary>
        Jump,

        /// <summary>Notes where a turn of a repetition begins.</summary>
        Turn,

        /// <summary>Leaves a repetition, to <see cref="Step.Other"/>, when its turn took no character.</summary>
        TurnEnd,
    }

    /// <summary>
    ///     Cuts a text at each match, as Java's <c>String.split</c>. An emoji stays whole, which Java cuts in two at an
    ///     empty match.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The pieces, without the empty ones at the end.</returns>
    /// <exception cref="PlantUmlException">Thrown, without a place, when too many ways are open.</exception>
    public List<string> Split(string text)
    {
        var pieces = new List<string>();
        var (start, from) = (0, 0);
        while (from <= text.Length)
        {
            var end = Match(text, from);

            // An empty match at the start cuts nothing
            if (end > 0)
            {
                pieces.Add(text[start..from]);
                start = end;
            }

            from = end > from ? end : from + WidthAt(text, from);
        }

        // The empty pieces at the end are left out, but not the only one
        pieces.Add(text[start..]);
        while (start > 0 && pieces.Count > 0 && pieces[^1].Length == 0)
        {
            pieces.RemoveAt(pieces.Count - 1);
        }

        return pieces;
    }

    /// <summary>
    ///     Goes over the steps from one place of the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index of the first character.</param>
    /// <returns>The index behind the match, or -1 when there is none.</returns>
    private int Match(string text, int start)
    {
        _ways.Clear();
        var place = start;
        var index = 0;
        while (index < _steps.Count)
        {
            var step = _steps[index];
            _charge(step.Work);
            var fits = true;
            var next = step.Next;
            switch (step.Kind)
            {
                case Kind.Character:
                    fits = place < text.Length && step.Accepts!(CodeAt(text, place));
                    place += fits ? WidthAt(text, place) : 0;
                    break;
                case Kind.Start:
                    fits = place == 0;
                    break;
                case Kind.End:
                    fits = place == text.Length;
                    break;
                case Kind.LastLineEnd:
                    fits = text.AsSpan(place) is "" or "\r\n" or "\r" or "\u0085" or "\u2028" or "\u2029" || (text.AsSpan(place) is "\n" && !text.EndsWith("\r\n", StringComparison.Ordinal));
                    break;
                case Kind.WordBorder:
                    fits = IsWordBorder(text, place);
                    break;
                case Kind.NoWordBorder:
                    fits = !IsWordBorder(text, place);
                    break;
                case Kind.Fork when !IsNew(index, place, start):
                    fits = false;
                    break;
                case Kind.Fork:
                    Keep(index + step.Other, place);
                    break;
                case Kind.Turn:
                    Keep(~step.Slot, _slots[step.Slot]);
                    _slots[step.Slot] = place;
                    break;
                case Kind.TurnEnd when _slots[step.Slot] == place:
                    next = step.Other;
                    break;
            }

            index += next;
            while (!fits)
            {
                if (!_ways.TryPop(out var way))
                {
                    return -1;
                }

                fits = way.Step >= 0;
                if (fits)
                {
                    (index, place) = way;
                }
                else
                {
                    _slots[~way.Step] = way.Place;
                }
            }
        }

        return place;
    }

    /// <summary>
    ///     Checks whether a fork is reached for the first time at a place. If not, both its ways have failed there. Without
    ///     this, the work of <c>(\w+ ?)+:</c> doubles with each letter, and that of <c>.*:</c> grows with the square.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="place">The place in the text.</param>
    /// <param name="start">The place where this search began.</param>
    /// <returns>True when it is new, or when nothing is known about it.</returns>
    private bool IsNew(int step, int place, int start)
    {
        // A bit is there for 64 slots only
        if (_slots.Length > 64)
        {
            return true;
        }

        _charge(UnitsOfTried + (_slots.Length / 8));
        var slots = 0UL;
        for (var i = 0; i < _slots.Length; i++)
        {
            slots |= _slots[i] == place ? 1UL << i : 0;
        }

        // The search before may have ended here with a match, so what it reached here has not failed. All behind it has
        // (the hash of a number of 64 bits would be the same for many sets of slots that a pattern can choose)
        var key = (step, place == start ? ~place : place, (uint)slots, (uint)(slots >> 32));
        return _tried.Count < MostTried ? _tried.Add(key) : !_tried.Contains(key);
    }

    /// <summary>
    ///     Keeps a way for later.
    /// </summary>
    /// <param name="step">The step, or the complement of a slot.</param>
    /// <param name="place">The place in the text.</param>
    private void Keep(int step, int place)
    {
        if (_ways.Count == MostWays)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                $"the regular expression '{DiagramDetector.Shorten(_pattern)}' has too many ways to fit the text",
                default,
                "use fewer *, +, ?, and | in it, or a shorter text");
        }

        _ways.Push((step, place));
    }

    /// <summary>
    ///     Checks whether a word starts or ends at a place.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="place">The place.</param>
    /// <returns>True when it does.</returns>
    private bool IsWordBorder(string text, int place)
    {
        var before = place > 1 && char.IsSurrogatePair(text, place - 2) ? place - 2 : place - 1;
        return (before >= 0 && IsInWord(text, before)) != (place < text.Length && IsInWord(text, place));
    }

    /// <summary>
    ///     Checks whether a character belongs to a word: a letter, a digit, <c>_</c>, or an accent on a letter.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the character.</param>
    /// <returns>True when it does.</returns>
    private bool IsInWord(string text, int index)
    {
        var letter = index;
        while (letter > 0 && CharUnicodeInfo.GetUnicodeCategory(text, letter) == UnicodeCategory.NonSpacingMark)
        {
            _charge(1);
            letter--;
        }

        return char.IsLetterOrDigit(text, letter) || text[index] == '_';
    }

    /// <summary>
    ///     Reads ways with <c>|</c> between them, up to the end of the group or of the pattern.
    /// </summary>
    /// <returns>The steps.</returns>
    private List<Step> ReadChoice()
    {
        var first = ReadSequence();
        if (CharAt(_index) != '|')
        {
            return first;
        }

        List<List<Step>> ways = [first];
        while (CharAt(_index) == '|')
        {
            _index++;
            ways.Add(ReadSequence());
        }

        var end = Count(ways.Sum(way => way.Count + 2L) - 2);
        var steps = new List<Step>(end);
        foreach (var way in ways.SkipLast(1))
        {
            steps.Add(new Step(Kind.Fork, Other: way.Count + 2));
            steps.AddRange(way);
            steps.Add(new Step(Kind.Jump, end - steps.Count));
        }

        steps.AddRange(ways[^1]);
        return steps;
    }

    /// <summary>
    ///     Reads parts that follow each other, up to <c>|</c>, <c>)</c>, or the end.
    /// </summary>
    /// <returns>The steps.</returns>
    private List<Step> ReadSequence()
    {
        var steps = new List<Step>();
        while (CharAt(_index) is not (null or '|' or ')'))
        {
            if (ReadPart() is { } part)
            {
                AddRepeated(steps, part);
            }
        }

        return steps;
    }

    /// <summary>
    ///     Reads one part: a character, a set, a place, or a group.
    /// </summary>
    /// <returns>The steps, or null for <c>(?i)</c>, which has none.</returns>
    private List<Step>? ReadPart()
    {
        var c = _pattern[_index];
        var place = (c, CharAt(_index + 1)) switch
        {
            ('^', _) or ('\\', 'A') => Kind.Start,
            ('$', _) or ('\\', 'Z') => Kind.LastLineEnd,
            ('\\', 'z') => Kind.End,
            ('\\', 'b') => Kind.WordBorder,
            ('\\', 'B') => Kind.NoWordBorder,
            _ => Kind.Character,
        };
        if (place != Kind.Character)
        {
            _index += c == '\\' ? 2 : 1;
            return [new Step(place)];
        }

        switch (c)
        {
            case '(':
                return ReadGroup();
            case '[':
                return [ReadClass()];
            case '*' or '+' or '?' or '{':
                throw Error(_index, $"'{c}' has nothing to repeat");
            case '.':
                _index++;
                return [new Step(Kind.Character, Accepts: code => code is not ('\n' or '\r' or 0x85 or 0x2028 or 0x2029))];
            default:
                var (set, single) = ReadMember();
                return [new Step(Kind.Character, Accepts: set ?? Range(single, single))];
        }
    }

    /// <summary>
    ///     Reads a group in parentheses.
    /// </summary>
    /// <returns>The steps, or null for <c>(?i)</c>, which holds up to the end of the group around it.</returns>
    private List<Step>? ReadGroup()
    {
        var start = _index;
        var ignoredCase = _ignoresCase;
        var rest = _pattern.AsSpan(start);
        if (rest.StartsWith("(?"))
        {
            if (!rest.StartsWith("(?:") && !rest.StartsWith("(?i:") && !rest.StartsWith("(?i)"))
            {
                throw Error(start, $"'{rest[..Math.Min(3, rest.Length)]}' is not supported");
            }

            _ignoresCase |= rest[2] == 'i';
            _index += rest[2] == 'i' ? 3 : 2;
        }

        _index++;
        if (rest.StartsWith("(?i)"))
        {
            return null;
        }

        if (++_depth > PlantUmlLimits.Default.MaxNestingDepth)
        {
            throw Error(start, "the groups nest too deep");
        }

        var steps = ReadChoice();
        if (CharAt(_index) != ')')
        {
            throw Error(start, "'(' is not closed");
        }

        _index++;
        _depth--;
        _ignoresCase = ignoredCase;
        return steps;
    }

    /// <summary>
    ///     Reads how often a part repeats, and writes it out that often.
    /// </summary>
    /// <param name="steps">The steps before; receives the new ones.</param>
    /// <param name="part">The steps of the part.</param>
    private void AddRepeated(List<Step> steps, List<Step> part)
    {
        var start = _index;
        var (least, most) = ReadCount();
        if (_index == start)
        {
            Count(part.Count);
            steps.AddRange(part);
            return;
        }

        var isLazy = CharAt(_index) == '?';
        _index += isLazy ? 1 : 0;
        if (CharAt(_index) is '+' or '{')
        {
            throw Error(_index, $"'{_pattern[_index]}' after a repetition is not supported");
        }

        // A turn that takes no character would go on without an end. One character always takes one
        var slot = part is [{ Kind: Kind.Character }] ? -1 : _slotCount++;
        var length = part.Count + (slot < 0 ? 0 : 2);
        var copies = most ?? Math.Max(least, 1);
        var end = steps.Count + Count(((long)copies * length) + Math.Max(copies - least, 0) + (most is null ? 1 : 0));
        for (var i = 0; i < copies; i++)
        {
            if (i >= least)
            {
                steps.Add(Fork(1, end - steps.Count));
            }

            if (slot >= 0)
            {
                steps.Add(new Step(Kind.Turn, Slot: slot));
            }

            steps.AddRange(part);
            if (slot >= 0)
            {
                steps.Add(new Step(Kind.TurnEnd, Other: end - steps.Count, Slot: slot));
            }
        }

        if (most is null)
        {
            steps.Add(Fork(-length, 1));
        }

        Step Fork(int again, int on) => isLazy ? new Step(Kind.Fork, on, again) : new Step(Kind.Fork, again, on);
    }

    /// <summary>
    ///     Reads <c>?</c>, <c>*</c>, <c>+</c>, or a count in braces.
    /// </summary>
    /// <returns>The least and the most times; null for no end, and 1 and 1 when there is none of them.</returns>
    private (int Least, int? Most) ReadCount()
    {
        var start = _index;
        _index++;
        switch (CharAt(start))
        {
            case '?':
                return (0, 1);
            case '*':
                return (0, null);
            case '+':
                return (1, null);
            case '{':
                var close = _pattern.IndexOf('}', start);
                var numbers = close < 0 ? [] : _pattern[(start + 1)..close].Split(',');
                _index = close + 1;
                if (numbers.Length is 1 or 2 && ToNumber(numbers[0]) is { } least)
                {
                    int? most = numbers is [_, ""] ? null : ToNumber(numbers[^1]) ?? -1;
                    if (most is null || most >= least)
                    {
                        return (least, most);
                    }
                }

                throw Error(start, "'{' is no count such as {2}, {2,}, or {2,5}");
            default:
                _index = start;
                return (1, 1);
        }

        static int? ToNumber(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    /// <summary>
    ///     Reads a set in square brackets.
    /// </summary>
    /// <returns>The step.</returns>
    private Step ReadClass()
    {
        var start = _index++;
        var isNegated = CharAt(_index) == '^';
        _index += isNegated ? 1 : 0;
        var members = new List<Func<int, bool>>();

        // A ']' that comes first is a character of the set
        while (CharAt(_index) != ']' || members.Count == 0)
        {
            var at = _index;
            switch (CharAt(at), CharAt(at + 1))
            {
                case (null, _):
                    throw Error(start, "'[' is not closed");
                case ('[', _):
                    throw Error(at, "'[' inside [ ] is not supported");
                case ('&', '&'):
                    throw Error(at, "'&&' is not supported");
            }

            var (set, from) = ReadMember();
            var to = from;
            if (set is null && CharAt(_index) == '-' && CharAt(_index + 1) is not (null or '[' or ']'))
            {
                _index++;
                (var other, to) = ReadMember();
                if (other is not null || to < from)
                {
                    throw Error(at, $"the range '{_pattern[at.._index]}' does not go from one character to a later one");
                }
            }

            members.Add(set ?? Range(from, to));
        }

        _index++;
        return new Step(Kind.Character, Accepts: Accepts, Work: 1 + (members.Count / 6));

        bool Accepts(int code)
        {
            foreach (var member in members)
            {
                if (member(code))
                {
                    return !isNegated;
                }
            }

            return isNegated;
        }
    }

    /// <summary>
    ///     Reads a character, or a short form of a set such as <c>\d</c>. The short forms know ASCII only, as in Java.
    /// </summary>
    /// <returns>The set, or null and the character.</returns>
    private (Func<int, bool>? Set, int Code) ReadMember()
    {
        var start = _index;
        var c = CharAt(start + 1);
        if (_pattern[start] != '\\' || c is not (null or < (char)128) || (c is { } sign && !char.IsAsciiLetterOrDigit(sign)))
        {
            // The character itself, or the one behind a backslash that is no letter
            start += _pattern[start] == '\\' ? 1 : 0;
            _index = start + WidthAt(_pattern, start);
            return (null, CodeAt(_pattern, start));
        }

        _index += 2;
        return c switch
        {
            'd' => (IsDigit, 0),
            'D' => (code => !IsDigit(code), 0),
            's' => (IsSpace, 0),
            'S' => (code => !IsSpace(code), 0),
            'w' => (IsWord, 0),
            'W' => (code => !IsWord(code), 0),
            'p' => (ReadCategory(start, true), 0),
            'P' => (ReadCategory(start, false), 0),
            't' => (null, '\t'),
            'n' => (null, '\n'),
            'r' => (null, '\r'),
            'f' => (null, '\f'),
            'a' => (null, '\a'),
            'e' => (null, '\e'),
            'x' => (null, ReadHexadecimal(start, 2)),
            'u' => (null, ReadHexadecimal(start, 4)),
            _ => throw Error(start, $"'\\{c}' is not supported"),
        };

        static bool IsDigit(int code) => code is >= '0' and <= '9';
        static bool IsSpace(int code) => code is ' ' or (>= '\t' and <= '\r');
        static bool IsWord(int code) => code < 128 && (char.IsAsciiLetterOrDigit((char)code) || code == '_');
    }

    /// <summary>
    ///     Reads the name of a kind of characters: <c>{Lu}</c>, <c>{L}</c>, or <c>L</c>.
    /// </summary>
    /// <param name="start">The index of the backslash.</param>
    /// <param name="isIn">Whether the set has the characters of that kind, and not all others.</param>
    /// <returns>The set.</returns>
    private Func<int, bool> ReadCategory(int start, bool isIn)
    {
        var isLong = CharAt(_index) == '{';
        var end = isLong ? _pattern.IndexOf('}', _index) + 1 : Math.Min(_index + 1, _pattern.Length);
        var name = end <= _index ? string.Empty : isLong ? _pattern[(_index + 1)..(end - 1)] : _pattern[_index..end];
        var kinds = Array.ConvertAll(Categories, category => category.StartsWith(name, StringComparison.Ordinal));
        if (name.Length == 0 || !kinds.Contains(true))
        {
            throw Error(start, $"'{DiagramDetector.Shorten(_pattern[start..Math.Max(end, _index)])}' is not supported");
        }

        _index = end;
        return code => kinds[(int)CharUnicodeInfo.GetUnicodeCategory(code)] == isIn;
    }

    /// <summary>
    ///     Reads the number of a character.
    /// </summary>
    /// <param name="start">The index of the backslash.</param>
    /// <param name="length">The number of its digits.</param>
    /// <returns>The character.</returns>
    private int ReadHexadecimal(int start, int length)
    {
        var digits = _pattern.AsSpan(_index, Math.Min(length, _pattern.Length - _index));
        _index += digits.Length;
        return digits.Length == length && int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code) && code is < 0xD800 or > 0xDFFF
            ? code
            : throw Error(start, $"'{_pattern.AsSpan(start, 2)}' needs {length} hexadecimal digits of a whole character");
    }

    /// <summary>
    ///     Makes the set of the characters from one to another. Without the difference of upper and lower case, Java looks
    ///     at the letters of ASCII only.
    /// </summary>
    /// <param name="from">The first character.</param>
    /// <param name="to">The last character.</param>
    /// <returns>The set.</returns>
    private Func<int, bool> Range(int from, int to)
    {
        return _ignoresCase ? code => IsIn(code) || (code < 128 && char.IsAsciiLetter((char)code) && IsIn(code ^ 0x20)) : IsIn;

        bool IsIn(int code) => code >= from && code <= to;
    }

    /// <summary>
    ///     Counts and charges new steps before they are made.
    /// </summary>
    /// <param name="steps">Their number.</param>
    /// <returns>The number.</returns>
    private int Count(long steps)
    {
        _made += steps;
        if (_made > MostSteps)
        {
            throw SvekSyntax.Error($"the regular expression '{DiagramDetector.Shorten(_pattern)}' is too large", default, "use smaller counts in { }, or a shorter pattern");
        }

        _charge(UnitsOfStep * steps);
        return (int)steps;
    }

    /// <summary>
    ///     Creates the refusal of a character of the pattern.
    /// </summary>
    /// <param name="index">The index of the character.</param>
    /// <param name="reason">The reason.</param>
    /// <returns>The error.</returns>
    private PlantUmlException Error(int index, string reason) => SvekSyntax.Error(
        $"character {index + 1} of the regular expression '{DiagramDetector.Shorten(_pattern)}': {reason}",
        default,
        @"write it with [ ], ( ), |, ., *, +, ?, { }, ^, $, \b, \d, \s, and \w, and a backslash before a sign that stands for itself");

    /// <summary>
    ///     Gets a character of the pattern.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <returns>The character, or null behind the end.</returns>
    private char? CharAt(int index) => index < _pattern.Length ? _pattern[index] : null;

    /// <summary>
    ///     Gets the number of a character, which may be a pair of surrogates.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the character.</param>
    /// <returns>The number.</returns>
    private static int CodeAt(string text, int index) => WidthAt(text, index) == 2 ? char.ConvertToUtf32(text[index], text[index + 1]) : text[index];

    /// <summary>
    ///     Gets the length of a character: 2 for a pair of surrogates.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the character, or the end.</param>
    /// <returns>The length.</returns>
    private static int WidthAt(string text, int index) => index + 1 < text.Length && char.IsSurrogatePair(text[index], text[index + 1]) ? 2 : 1;

    /// <summary>
    ///     A step of a pattern. The numbers of other steps count from this one.
    /// </summary>
    /// <param name="Kind">What it does.</param>
    /// <param name="Next">The step after it.</param>
    /// <param name="Other">The other step after it.</param>
    /// <param name="Slot">The slot of its repetition.</param>
    /// <param name="Accepts">Checks a character.</param>
    /// <param name="Work">The units that it charges.</param>
    private readonly record struct Step(Kind Kind, int Next = 1, int Other = 0, int Slot = 0, Func<int, bool>? Accepts = null, int Work = 1);
}
