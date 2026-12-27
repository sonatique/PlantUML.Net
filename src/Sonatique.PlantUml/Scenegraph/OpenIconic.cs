// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>
///     The icons that a text can hold by their name: Open Iconic, as PlantUML has them.
/// </summary>
internal static class OpenIconic
{
    /// <summary>The width and the height of every icon.</summary>
    private const double Side = 8;

    /// <summary>
    ///     The icons by name: where the origin of the path is, and the path in the form of SVG. The origin of <c>euro</c>
    ///     is not moved to the left, as in PlantUML.
    /// </summary>
    private static readonly Lazy<Dictionary<string, (double X, double Y, string Path)>> Icons = new(Load);

    /// <summary>
    ///     Gets an icon.
    /// </summary>
    /// <param name="name">The name; uppercase and lowercase are different, as in PlantUML.</param>
    /// <param name="outline">Receives the closed shapes of the icon, with its top left corner at zero.</param>
    /// <param name="width">Receives the width.</param>
    /// <param name="height">Receives the height.</param>
    /// <returns>False when there is no icon of this name.</returns>
    public static bool TryGet(string name, out IReadOnlyList<SceneSegment> outline, out double width, out double height)
    {
        var isKnown = Icons.Value.TryGetValue(name, out var icon);
        (outline, width, height) = isKnown ? (Read(icon.Path, icon.X, icon.Y), Side, Side) : ([], 0, 0);
        return isKnown;
    }

    private static Dictionary<string, (double X, double Y, string Path)> Load()
    {
        using var reader = new StreamReader(typeof(OpenIconic).Assembly.GetManifestResourceStream("icons.txt")!);
        var icons = new Dictionary<string, (double X, double Y, string Path)>();
        while (reader.ReadLine()?.Split(' ', 4) is [var name, var x, var y, var path])
        {
            icons.Add(name, (double.Parse(x, CultureInfo.InvariantCulture), double.Parse(y, CultureInfo.InvariantCulture), path));
        }

        return icons;
    }

    /// <summary>
    ///     Reads a path in the part of SVG's form that the icons use: every place is relative to the one before it.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="x">The x of its origin.</param>
    /// <param name="y">The y of its origin.</param>
    /// <returns>The segments.</returns>
    private static List<SceneSegment> Read(string path, double x, double y)
    {
        var segments = new List<SceneSegment>();
        var (startX, startY, controlX, controlY) = (x, y, x, y);
        var (at, command, isCurved) = (0, 'M', false);
        while (at < path.Length)
        {
            // A command goes on with the next numbers until there is another letter
            command = char.IsAsciiLetter(path[at]) ? path[at++] : command;
            var (fromX, fromY) = (x, y);
            switch (command)
            {
                case 'M' or 'm':
                    // The capital letter is only at the start, where it means the same
                    (x, y) = (x + Next(), y + Next());
                    (startX, startY) = (x, y);
                    segments.Add(SceneSegment.Move(x, y));
                    break;
                case 'z':
                    (x, y) = (startX, startY);
                    segments.Add(SceneSegment.Close());
                    break;
                case 'a':
                    var radius = Next();
                    _ = (Next(), Next());
                    var isLarge = Next() != 0;
                    _ = Next();
                    (x, y) = (x + Next(), y + Next());
                    segments.AddRange(Arc(fromX, fromY, x, y, radius, isLarge));
                    break;
                case 'c' or 's':
                    // The first control point of s mirrors the last one of the curve before it. Without a curve before it,
                    // PlantUML takes the second one twice, where SVG takes the current place.
                    var (x1, y1) = command == 'c' ? (x + Next(), y + Next()) : ((2 * x) - controlX, (2 * y) - controlY);
                    (controlX, controlY) = (x + Next(), y + Next());
                    (x1, y1) = command == 'c' || isCurved ? (x1, y1) : (controlX, controlY);
                    (x, y) = (x + Next(), y + Next());
                    segments.Add(SceneSegment.Cubic(x1, y1, controlX, controlY, x, y));
                    break;
                default:
                    (x, y) = (command == 'v' ? x : x + Next(), command == 'h' ? y : y + Next());
                    segments.Add(SceneSegment.Line(x, y));
                    break;
            }

            isCurved = command is 'c' or 's';
        }

        return segments;

        double Next()
        {
            var start = at += path[at] == ' ' ? 1 : 0;
            var hasPoint = false;
            for (; at < path.Length && (at == start || char.IsAsciiDigit(path[at]) || (path[at] == '.' && !hasPoint)); at++)
            {
                hasPoint |= path[at] == '.';
            }

            return double.Parse(path.AsSpan(start, at - start), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    ///     Draws the arc of a circle between two places, against the clock as all arcs of the icons.
    /// </summary>
    /// <param name="x1">The x of the start.</param>
    /// <param name="y1">The y of the start.</param>
    /// <param name="x2">The x of the end.</param>
    /// <param name="y2">The y of the end.</param>
    /// <param name="radius">The radius; as in SVG, a circle that is too small for the two places grows.</param>
    /// <param name="isLarge">Whether the arc is the longer one of the two.</param>
    /// <returns>The curves.</returns>
    private static IEnumerable<SceneSegment> Arc(double x1, double y1, double x2, double y2, double radius, bool isLarge)
    {
        var (halfX, halfY) = ((x2 - x1) / 2, (y2 - y1) / 2);
        var half = Math.Sqrt((halfX * halfX) + (halfY * halfY));
        radius = Math.Max(radius, half);
        var side = Math.Sqrt((radius * radius) - (half * half)) / half * (isLarge ? -1 : 1);
        var (centerX, centerY) = (x1 + halfX + (side * halfY), y1 + halfY - (side * halfX));
        var start = Math.Atan2(y1 - centerY, x1 - centerX);
        var sweep = Math.Atan2(y2 - centerY, x2 - centerX) - start;
        return SvekGeometry.Arc(centerX, centerY, radius, start, sweep > 0 ? sweep - (2 * Math.PI) : sweep).Skip(1);
    }
}
