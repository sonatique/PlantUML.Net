using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>
///     Writes a <see cref="Scene"/> as SVG text: its items in paint order.
/// </summary>
/// <remarks>
///     <para>
///         The items keep their scene units inside one group whose <c>transform</c> is the placement: the view box moved to
///         the origin and enlarged by the diagram's own scale.
///     </para>
///     <para>
///         Every string goes through the escaping of <see cref="XmlWriter"/>, never as raw markup, because the text of a
///         diagram is not trusted. A character that XML cannot carry is written as U+FFFD.
///     </para>
///     <para>Numbers are the shortest text that reads back to the same <see cref="float"/>, in the invariant culture.</para>
/// </remarks>
internal static class SceneSvgWriter
{
    /// <summary>The longest side of a picture in pixels.</summary>
    internal const int MaxSide = 8_192;

    /// <summary>The largest magnitude, in pixels, of a coordinate, size or font size that is drawn.</summary>
    private const double MaxMagnitude = 32_768;

    /// <summary>The position of the underline bar below the baseline, as a fraction of the font size.</summary>
    private const double UnderlineOffset = 0.1;

    /// <summary>The position of the strike bar above the baseline, as a fraction of the font size.</summary>
    private const double StrikeOffset = 0.3;

    /// <summary>The thickness of an underline or strike bar, as a fraction of the font size (at least half a pixel).</summary>
    private const double BarThickness = 0.07;

    /// <summary>The width of a half wave, as a fraction of the font size: three pixels at the usual size.</summary>
    private const double WaveStep = 0.23;

    /// <summary>The height of a wave, as a fraction of the font size.</summary>
    private const double WaveHeight = 0.12;

    /// <summary>The smallest dash pattern period in pixels that is written as dashes; a finer pattern is solid.</summary>
    private const double MinDashPeriod = 0.25;

    /// <summary>The largest estimated number of dashes on one path; a pattern that would make more is solid.</summary>
    private const double MaxDashSegments = 50_000;

    /// <summary>
    ///     Writes a scene.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <param name="title">The text alternative of the diagram, or null for none.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The SVG text, without an XML declaration or indentation.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    /// <exception cref="PlantUmlException">Thrown when the size cannot be drawn.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an item has no SVG form, or a number is not finite.
    /// </exception>
    public static string Write(Scene scene, string? title, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (width, height) = Size(scene);

        // The view box goes to the origin, enlarged by the diagram's own scale
        var scale = scene.Scale;
        var (offsetX, offsetY) = (-scene.ViewBox.X * scale, -scene.ViewBox.Y * scale);

        var text = new StringBuilder();
        var settings = new XmlWriterSettings { OmitXmlDeclaration = true, NewLineHandling = NewLineHandling.Replace, NewLineChars = "\n" };
        using (var xml = XmlWriter.Create(text, settings))
        {
            xml.WriteStartElement("svg", "http://www.w3.org/2000/svg");
            xml.WriteAttributeString("xmlns", "xlink", null, "http://www.w3.org/1999/xlink");
            Attribute(xml, "width", width);
            Attribute(xml, "height", height);
            xml.WriteAttributeString("viewBox", string.Create(CultureInfo.InvariantCulture, $"0 0 {width} {height}"));

            var safeTitle = XmlSafe(title ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(safeTitle))
            {
                xml.WriteElementString("title", safeTitle);
            }

            if (scene.Background is { A: > 0 } background)
            {
                xml.WriteStartElement("rect");
                Attribute(xml, "width", width);
                Attribute(xml, "height", height);
                xml.WriteAttributeString("fill", Color(background));
                xml.WriteEndElement();
            }

            xml.WriteStartElement("g");
            if (scale is not 1 || offsetX is not 0 || offsetY is not 0)
            {
                xml.WriteAttributeString("transform", Transform(new Matrix3x2((float)scale, 0, 0, (float)scale, (float)offsetX, (float)offsetY)));
            }

            foreach (var item in scene.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                switch (item)
                {
                    case ScenePath path:
                        WritePath(xml, path, scale, offsetX, offsetY);
                        break;
                    case SceneText line:
                        WriteText(xml, line, scale, offsetX, offsetY);
                        break;
                    default:
                        throw new InvalidOperationException($"the SVG export cannot draw a scene item of kind {item.GetType().Name}");
                }
            }

            xml.WriteEndElement();
            xml.WriteEndElement();
        }

        return text.ToString();
    }

    /// <summary>
    ///     Gets the size of the picture: the view box rounded up to whole pixels, times the diagram's own scale.
    /// </summary>
    private static (int Width, int Height) Size(Scene scene)
    {
        double Side(double value) =>
            double.IsFinite(value) ? Math.Round(Scene.WholeSide(value) * scene.Scale, MidpointRounding.AwayFromZero) : double.NaN;

        var (width, height) = (Side(scene.ViewBox.Width), Side(scene.ViewBox.Height));
        if (!double.IsFinite(width) || !double.IsFinite(height))
        {
            throw new InvalidOperationException("the diagram has no finite size");
        }

        if (width is < 1 or > MaxSide || height is < 1 or > MaxSide)
        {
            throw WrongSize(width, height, scene.ScaleLocation);
        }

        return ((int)width, (int)height);
    }

    /// <summary>
    ///     Creates the exception of a picture that is too small or too large.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="location">The location of its scale.</param>
    /// <returns>The exception.</returns>
    internal static PlantUmlException WrongSize(double width, double height, PlantUmlLocation location) => new(
        PlantUmlDiagnosticCodes.RenderFailed,
        string.Create(CultureInfo.InvariantCulture, $"the diagram is {width} by {height} pixels; each side must be between 1 and {MaxSide}"),
        location);

    /// <summary>
    ///     Writes the <c>path</c> of a path item, when it draws anything.
    /// </summary>
    private static void WritePath(XmlWriter xml, ScenePath item, double scale, double offsetX, double offsetY)
    {
        if (item.Segments.Count == 0 || !SegmentsBounded(item.Segments, scale, offsetX, offsetY))
        {
            return;
        }

        var fill = item.Fill is { A: > 0 } color ? color : (Rgba32?)null;
        var stroke = item.Stroke is { } s && DeviceStrokeWidth(s, scale) > 0 ? s : null;
        if (fill is null && stroke is null)
        {
            return;
        }

        xml.WriteStartElement("path");
        xml.WriteAttributeString("class", RoleClass(item.Role));
        xml.WriteAttributeString("d", PathData(item.Segments));
        xml.WriteAttributeString("fill", fill is { } f ? Color(f) : "none");
        if (stroke is not null)
        {
            xml.WriteAttributeString("stroke", Color(stroke.Color));
            Attribute(xml, "stroke-width", stroke.Width);

            // Butt caps, miter joins and the nonzero fill rule are the defaults of SVG; only the miter limit differs
            xml.WriteAttributeString("stroke-miterlimit", "10");
            if (stroke.Dash is { Count: > 0 } dash && IsDashed(dash, scale, item.Segments))
            {
                xml.WriteAttributeString("stroke-dasharray", string.Join(' ', dash.Select(Number)));
            }
        }

        xml.WriteEndElement();
    }

    /// <summary>
    ///     Writes the <c>text</c> of a text item, the boxes behind its runs, and the bars and waves of its underlined or
    ///     struck runs, when it draws anything.
    /// </summary>
    private static void WriteText(XmlWriter xml, SceneText item, double scale, double offsetX, double offsetY)
    {
        var box = item.Box;
        if (item.Runs.Count == 0 || !IsBounded(
            (item.X * scale) + offsetX,
            (item.Baseline * scale) + offsetY,
            (box.X * scale) + offsetX,
            (box.Y * scale) + offsetY,
            (box.Right * scale) + offsetX,
            (box.Bottom * scale) + offsetY))
        {
            return;
        }

        // Each run starts where the run before it ended, at the advance the text layout measured; a run that is not
        // drawn still takes its advance
        var runs = new List<(SceneTextRun Run, double X)>(item.Runs.Count);
        var runX = item.X;
        foreach (var run in item.Runs)
        {
            var size = run.Font.Size * scale;
            if (run.Text.Length > 0 && (float)size > 0 && IsBounded(size, run.Width * scale) && run.Color.A > 0)
            {
                runs.Add((run, runX));
            }

            runX += run.Width;
        }

        if (runs.Count == 0)
        {
            return;
        }

        foreach (var (run, start) in runs)
        {
            if (run.Background is { A: > 0 } background)
            {
                var (height, descent) = TextLayout.MetricsOf(run.Font);
                var (x, width) = Inked(run, start);
                Bar(xml, x, width, item.Baseline - run.Rise + descent - height, height, background);
            }
        }

        var single = runs.Count == 1;
        xml.WriteStartElement("text");
        xml.WriteAttributeString("class", RoleClass(item.Role));
        Attribute(xml, "x", single ? runs[0].X : item.X);
        Attribute(xml, "y", single ? item.Baseline - runs[0].Run.Rise : item.Baseline);
        xml.WriteAttributeString("xml", "space", null, "preserve");
        if (single)
        {
            TextStyle(xml, runs[0].Run);
            xml.WriteString(XmlSafe(runs[0].Run.Text));
        }
        else
        {
            foreach (var (run, start) in runs)
            {
                xml.WriteStartElement("tspan");
                Attribute(xml, "x", start);
                Attribute(xml, "y", item.Baseline - run.Rise);
                TextStyle(xml, run);
                xml.WriteString(XmlSafe(run.Text));
                xml.WriteEndElement();
            }
        }

        xml.WriteEndElement();

        // Bars, not text-decoration, whose position is the consumer's choice
        foreach (var (run, start) in runs)
        {
            var size = run.Font.Size;
            var half = Math.Max(0.5 / scale, BarThickness * size) / 2;
            var baseline = item.Baseline - run.Rise;
            var color = run.MarkColor ?? run.Color;
            var (x, width) = Inked(run, start);
            if (color.A == 0)
            {
                continue;
            }

            if (run.Underline)
            {
                Bar(xml, x, width, baseline + (UnderlineOffset * size) - half, 2 * half, color);
            }

            if (run.Strike)
            {
                Bar(xml, x, width, baseline - (StrikeOffset * size) - half, 2 * half, color);
            }

            if (run.Wave)
            {
                Wave(xml, x, width, baseline + (UnderlineOffset * size), size, 2 * half, color);
            }
        }
    }

    /// <summary>
    ///     Gets the part of a run that its box and its bars cover: without the blanks at its ends, as in PlantUML, unless
    ///     it has only blanks.
    /// </summary>
    private static (double X, double Width) Inked(SceneTextRun run, double start)
    {
        var text = run.Text.Trim(' ');
        return text.Length == run.Text.Length || text.Length == 0
            ? (start, run.Width)
            : (start + TextLayout.WidthOf(run.Text[..^run.Text.TrimStart(' ').Length], run.Font), TextLayout.WidthOf(text, run.Font));
    }

    private static void Bar(XmlWriter xml, double x, double width, double y, double height, Rgba32 color)
    {
        xml.WriteStartElement("rect");
        AttributeUnlessZero(xml, "x", x);
        AttributeUnlessZero(xml, "y", y);
        AttributeUnlessZero(xml, "width", width);
        AttributeUnlessZero(xml, "height", height);
        xml.WriteAttributeString("fill", Color(color));
        xml.WriteEndElement();
    }

    /// <summary>
    ///     Writes a wave below a run, as in PlantUML's bitmaps a line that goes down and up again. Its steps grow with the
    ///     font, so that a line of large letters has no more of them.
    /// </summary>
    private static void Wave(XmlWriter xml, double x, double width, double y, double size, double thickness, Rgba32 color)
    {
        var steps = Math.Max(1, (int)Math.Round(width / (WaveStep * size)));
        var segments = new List<SceneSegment> { SceneSegment.Move(x, y) };
        for (var i = 1; i <= steps; i++)
        {
            segments.Add(SceneSegment.Line(x + (width * i / steps), y + (i % 2 == 0 ? 0 : WaveHeight * size)));
        }

        xml.WriteStartElement("path");
        xml.WriteAttributeString("d", PathData(segments));
        xml.WriteAttributeString("fill", "none");
        xml.WriteAttributeString("stroke", Color(color));
        Attribute(xml, "stroke-width", thickness);
        xml.WriteEndElement();
    }

    private static void TextStyle(XmlWriter xml, SceneTextRun run)
    {
        xml.WriteAttributeString("fill", Color(run.Color));

        // The font the text was measured with, then the installed fonts with its metrics, then the CSS generic family
        xml.WriteAttributeString("font-family", TextLayout.CssFamily(run.Font.Family) switch
        {
            FontKind.Mono => "'Liberation Mono', 'Courier New', Courier, monospace",
            FontKind.Serif => "'Liberation Serif', 'Times New Roman', Times, serif",
            _ => "'Liberation Sans', Arial, Helvetica, sans-serif",
        });
        Attribute(xml, "font-size", run.Font.Size);
        xml.WriteAttributeString("font-weight", run.Font.Bold ? "700" : "400");
        xml.WriteAttributeString("font-style", run.Font.Italic ? "italic" : "normal");
    }

    private static string PathData(IReadOnlyList<SceneSegment> segments)
    {
        // A drawing command without a current point starts at the origin
        var data = new StringBuilder(segments[0].Kind is SceneSegmentKind.LineTo or SceneSegmentKind.CubicTo ? "M0 0" : string.Empty);
        void Command(char letter, params ReadOnlySpan<double> values)
        {
            if (data.Length > 0)
            {
                data.Append(' ');
            }

            data.Append(letter);
            for (var i = 0; i < values.Length; i++)
            {
                data.Append(i == 0 ? string.Empty : " ").Append(Number(values[i]));
            }
        }

        foreach (var s in segments)
        {
            switch (s.Kind)
            {
                case SceneSegmentKind.MoveTo:
                    Command('M', s.X, s.Y);
                    break;
                case SceneSegmentKind.LineTo:
                    Command('L', s.X, s.Y);
                    break;
                case SceneSegmentKind.CubicTo:
                    Command('C', s.X1, s.Y1, s.X2, s.Y2, s.X, s.Y);
                    break;
                default:
                    Command('Z');
                    break;
            }
        }

        return data.ToString();
    }

    /// <summary>
    ///     Gets the class name of a role: <c>plantuml-{role}</c>, with white space replaced.
    /// </summary>
    private static string RoleClass(string role) => "plantuml-" + string.Concat(role.Select(c => char.IsWhiteSpace(c) ? '-' : c));

    private static string Number(double value)
    {
        var single = (float)value;
        if (!float.IsFinite(single))
        {
            throw new InvalidOperationException("the diagram holds a number that is not finite");
        }

        return single == 0 ? "0" : single.ToString("R", CultureInfo.InvariantCulture);
    }

    private static void Attribute(XmlWriter xml, string name, double value) => xml.WriteAttributeString(name, Number(value));

    private static void AttributeUnlessZero(XmlWriter xml, string name, double value)
    {
        if ((float)value != 0)
        {
            Attribute(xml, name, value);
        }
    }

    private static string Color(Rgba32 color) =>
        color.A == 255
            ? string.Create(CultureInfo.InvariantCulture, $"#{color.R:x2}{color.G:x2}{color.B:x2}")
            : string.Create(CultureInfo.InvariantCulture, $"#{color.R:x2}{color.G:x2}{color.B:x2}{color.A:x2}");

    /// <summary>
    ///     Formats a placement (no shear) in its shortest form: <c>translate</c>, <c>scale</c> or <c>matrix</c>.
    /// </summary>
    private static string Transform(Matrix3x2 m)
    {
        var unscaled = m.M11 == 1 && m.M22 == 1;
        var unmoved = m.M31 == 0 && m.M32 == 0;
        if (unscaled && !unmoved)
        {
            return $"translate({Number(m.M31)} {Number(m.M32)})";
        }

        return unmoved && !unscaled
            ? $"scale({Number(m.M11)} {Number(m.M22)})"
            : $"matrix({Number(m.M11)} {Number(m.M12)} {Number(m.M21)} {Number(m.M22)} {Number(m.M31)} {Number(m.M32)})";
    }

    /// <summary>
    ///     Gets the width in pixels a stroke is drawn with, or zero when it is not drawn.
    /// </summary>
    private static float DeviceStrokeWidth(SceneStroke stroke, double scale)
    {
        if (stroke.Color.A == 0)
        {
            return 0;
        }

        var width = (float)(stroke.Width * scale);
        return width > 0 && float.IsFinite(width) && width <= MaxMagnitude ? width : 0;
    }

    /// <summary>
    ///     Says whether a dash pattern is written. An invalid one, one finer than a pixel fraction, or one that would make
    ///     too many dashes gives a solid line.
    /// </summary>
    private static bool IsDashed(IReadOnlyList<double> dash, double scale, IReadOnlyList<SceneSegment> segments)
    {
        var period = 0.0;
        foreach (var d in dash)
        {
            if (!double.IsFinite(d) || d < 0 || d * scale > MaxMagnitude)
            {
                return false;
            }

            period += d * scale;
        }

        return period >= MinDashPeriod && EstimateLength(segments) * scale / period <= MaxDashSegments;
    }

    /// <summary>
    ///     Estimates the length of a path from its control polygon (an upper bound of the curve length).
    /// </summary>
    private static double EstimateLength(IReadOnlyList<SceneSegment> segments)
    {
        static double Distance(double x1, double y1, double x2, double y2) => Math.Sqrt(((x2 - x1) * (x2 - x1)) + ((y2 - y1) * (y2 - y1)));

        double length = 0, x = 0, y = 0, startX = 0, startY = 0;
        foreach (var s in segments)
        {
            switch (s.Kind)
            {
                case SceneSegmentKind.MoveTo:
                    (startX, startY) = (s.X, s.Y);
                    break;
                case SceneSegmentKind.CubicTo:
                    length += Distance(x, y, s.X1, s.Y1) + Distance(s.X1, s.Y1, s.X2, s.Y2) + Distance(s.X2, s.Y2, s.X, s.Y);
                    break;
                case SceneSegmentKind.Close:
                    length += Distance(x, y, startX, startY);
                    (x, y) = (startX, startY);
                    continue;
                default:
                    length += Distance(x, y, s.X, s.Y);
                    break;
            }

            (x, y) = (s.X, s.Y);
        }

        return length;
    }

    /// <summary>
    ///     Checks that every coordinate of a path is finite and within <see cref="MaxMagnitude"/> once placed.
    /// </summary>
    private static bool SegmentsBounded(IReadOnlyList<SceneSegment> segments, double scale, double offsetX, double offsetY)
    {
        foreach (var s in segments)
        {
            if (!IsBounded((s.X * scale) + offsetX, (s.Y * scale) + offsetY) ||
                (s.Kind == SceneSegmentKind.CubicTo &&
                 !IsBounded((s.X1 * scale) + offsetX, (s.Y1 * scale) + offsetY, (s.X2 * scale) + offsetX, (s.Y2 * scale) + offsetY)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsBounded(params ReadOnlySpan<double> values)
    {
        foreach (var v in values)
        {
            if (!double.IsFinite(v) || Math.Abs(v) > MaxMagnitude)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Replaces the characters that XML cannot carry.
    /// </summary>
    private static string XmlSafe(string text)
    {
        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                builder.Append(c).Append(text[++i]);
            }
            else
            {
                builder.Append(!char.IsSurrogate(c) && XmlConvert.IsXmlChar(c) ? c : '\uFFFD');
            }
        }

        return builder.ToString();
    }
}
