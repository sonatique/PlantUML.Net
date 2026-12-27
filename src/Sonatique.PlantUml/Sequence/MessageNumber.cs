// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;

namespace Sonatique.PlantUml.Sequence;

/// <summary>
///     The numbers of the messages (<c>autonumber</c>): one number in a format, or several with signs between them
///     (<c>1.2.3</c>), of which every message counts the last one up.
/// </summary>
internal sealed class MessageNumber
{
    /// <summary>The format without one in the text: a bold number.</summary>
    private const string BoldFormat = "<b>0";

    /// <summary>The next number, level by level; empty before the first <c>autonumber</c>.</summary>
    private long[] _levels = [];

    /// <summary>The signs between the levels.</summary>
    private string[] _signs = [];

    /// <summary>How much every message adds to the last level.</summary>
    private int _step = 1;

    /// <summary>The format of a number with one level.</summary>
    private string _format = BoldFormat;

    /// <summary>Whether the messages are numbered now.</summary>
    private bool _running;

    /// <summary>
    ///     Gets the number of the last numbered message as plain text (for <c>%autonumber%</c>), or an empty text.
    /// </summary>
    public string Last { get; private set; } = string.Empty;

    /// <summary>
    ///     Starts to number the messages.
    /// </summary>
    /// <param name="first">The first number (<c>5</c>, <c>1.1.1</c>, <c>2;1-7</c>).</param>
    /// <param name="step">How much every message adds to the last level.</param>
    /// <param name="format">The format of a number with one level, or null for bold.</param>
    /// <returns>True when <paramref name="first"/> is a number.</returns>
    public bool TryStart(string first, int step, string? format)
    {
        var (levels, signs) = (new List<long>(), new List<string>());
        for (var i = 0; i < first.Length;)
        {
            var start = i;
            var digits = char.IsAsciiDigit(first[i]);
            while (i < first.Length && char.IsAsciiDigit(first[i]) == digits)
            {
                if (!digits && char.IsLetterOrDigit(first[i]))
                {
                    return false;
                }

                i++;
            }

            if (!digits)
            {
                signs.Add(first[start..i]);
            }
            else if (int.TryParse(first.AsSpan(start, i - start), NumberStyles.None, CultureInfo.InvariantCulture, out var level))
            {
                levels.Add(level);
            }
            else
            {
                return false;
            }
        }

        // (it starts and ends with a digit)
        if (levels.Count != signs.Count + 1)
        {
            return false;
        }

        (_levels, _signs, _step, _format, _running) = ([.. levels], [.. signs], step, format ?? BoldFormat, true);
        return true;
    }

    /// <summary>
    ///     Stops to number the messages.
    /// </summary>
    public void Stop() => _running = false;

    /// <summary>
    ///     Goes on with the numbers where they stopped.
    /// </summary>
    /// <param name="step">The new step, or null to keep it.</param>
    /// <param name="format">The new format, or null to keep it.</param>
    public void Resume(int? step, string? format)
    {
        if (_levels.Length == 0)
        {
            _levels = [1];
        }

        (_step, _format, _running) = (step ?? _step, format ?? _format, true);
    }

    /// <summary>
    ///     Counts one level up and starts the levels after it at 1 (<c>autonumber inc A</c>).
    /// </summary>
    /// <param name="level">The letter of the level, from A, or null for the last but one.</param>
    /// <returns>False when there is no such level.</returns>
    public bool Increment(char? level)
    {
        var index = level is { } letter ? char.ToLowerInvariant(letter) - 'a' : Math.Max(0, _levels.Length - 2);
        if (index < 0 || index >= _levels.Length)
        {
            return false;
        }

        _levels[index]++;
        Array.Fill(_levels, 1, index + 1, _levels.Length - index - 1);
        return true;
    }

    /// <summary>
    ///     Gets the number of the next message and counts on.
    /// </summary>
    /// <returns>The number with its marks, or null when the messages are not numbered.</returns>
    public string? Next()
    {
        if (!_running)
        {
            return null;
        }

        var texts = _levels.Select(l => l.ToString(CultureInfo.InvariantCulture)).ToArray();
        var number = texts.Length == 1 ? Format(texts[0]) : "<b>" + texts[0] + string.Concat(_signs.Zip(texts.Skip(1), string.Concat));
        _levels[^1] += _step;
        Last = number.Replace("<b>", string.Empty, StringComparison.Ordinal).Replace("</b>", string.Empty, StringComparison.Ordinal);
        return number;
    }

    /// <summary>
    ///     Writes a number in the format, where the zeros say how many digits it has at least (<c>"&lt;b&gt;[000]"</c>).
    /// </summary>
    /// <param name="digits">The number.</param>
    /// <returns>The text.</returns>
    private string Format(string digits)
    {
        // The first run of 0 and # outside a markup tag is the number
        var inTag = false;
        for (var i = 0; i < _format.Length; i++)
        {
            var c = _format[i];
            inTag = c == '<' || (inTag && c != '>');
            if (!inTag && c is '0' or '#')
            {
                var end = i;
                while (end < _format.Length && _format[end] is '0' or '#')
                {
                    end++;
                }

                var zeros = _format[i..end].Count(ch => ch == '0');
                return string.Concat(_format.AsSpan(0, i), digits.PadLeft(zeros, '0'), _format.AsSpan(end));
            }
        }

        return _format + digits;
    }
}
