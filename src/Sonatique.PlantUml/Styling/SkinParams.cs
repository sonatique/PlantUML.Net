// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Styling;

/// <summary>
///     One skin parameter of a diagram: its full name (a block's name and the inner name joined) and its value.
/// </summary>
/// <param name="Name">The full parameter name as written (for example <c>participantBackgroundColor</c>).</param>
/// <param name="Value">The value text, trimmed.</param>
internal sealed record SkinParamEntry(string Name, string Value);

/// <summary>
///     Reads the <c>skinparam</c> statements of a diagram and applies the supported subset to a <see cref="SkinTheme"/>.
/// </summary>
/// <remarks>
///     <para>
///         A skin parameter is written on one line (<c>skinparam participantBackgroundColor #EEE</c>) or as a block whose
///         inner names are joined to the block's name (<c>skinparam participant {</c> ... <c>BackgroundColor #EEE</c>
///         ... <c>}</c>). Names are not case-sensitive. The supported subset is the document settings
///         (<c>backgroundColor</c>, <c>defaultFontName</c>, <c>defaultFontSize</c>, <c>defaultFontColor</c>,
///         <c>roundCorner</c>, <c>shadowing</c>), the width of messages and links
///         (<c>arrowThickness</c>), the sequence settings (<c>sequenceMessageAlign</c>,
///         <c>responseMessageBelowArrow</c>, <c>maxMessageSize</c>, <c>footbox</c>), and the colors,
///         fonts, and line widths of the elements: the eight participant kinds (each also with the <c>sequence</c> prefix
///         in sequence diagrams only, as in <c>sequenceParticipantBackgroundColor</c> or
///         <c>sequenceDatabaseBorderColor</c>, or the block
///         <c>skinparam sequence { ParticipantBackgroundColor ... }</c>), <c>arrow</c> (also with a
///         diagram type before it, as in <c>sequenceArrow</c>, which changes nothing), <c>lifeLine</c>,
///         <c>note</c>, <c>sequenceGroup</c>, <c>sequenceGroupHeader</c>, <c>sequenceGroupBody</c> (its background),
///         <c>sequenceBox</c>, <c>sequenceDivider</c>, <c>activity</c>,
///         <c>activityDiamond</c>, <c>swimlane</c>, <c>partition</c>, <c>title</c>, <c>header</c>, <c>footer</c>,
///         <c>legend</c>, and <c>caption</c>. The diagrams PlantUML lays out with Graphviz (class, object, state, and
///         description diagrams) also read <c>class</c>, <c>classStereotype</c>, <c>classAttribute</c>, <c>object</c>,
///         <c>objectAttribute</c>, <c>objectStereotype</c>, <c>map</c>, <c>package</c>, <c>interface</c> (the circles),
///         <c>state</c>, and <c>stateAttribute</c>, apply <c>arrow</c> to their links, and read
///         <c>classAttributeIconSize</c>, <c>circledCharacterRadius</c>, <c>stateStartColor</c>, and <c>stateEndColor</c>;
///         description diagrams also read <c>component</c>, <c>node</c>, <c>rectangle</c>, <c>folder</c>, <c>frame</c>,
///         <c>cloud</c>, <c>card</c>, <c>artifact</c>, <c>storage</c>, <c>file</c>, <c>stack</c>, <c>agent</c>,
///         <c>hexagon</c>, <c>person</c>, <c>label</c>, <c>usecase</c>, and <c>archimate</c> (and draw their actors,
///         databases, queues, boundaries, controls, entities, and collections with the shared prefixes). Every other
///         parameter, a stereotyped parameter, and a value that cannot be read has no effect. A <c>&lt;style&gt;</c>
///         block is refused.
///     </para>
///     <para>
///         The class is stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class SkinParams
{
    /// <summary>
    ///     The skin parameters that PlantUML hands on to a nested diagram and to the next page of a graph. The ones that set
    ///     a style, such as colors and fonts, stay with the diagram that has them.
    /// </summary>
    private static readonly HashSet<string> HandedOn = new(StringComparer.OrdinalIgnoreCase)
    {
        "circledCharacterRadius", "classAttributeIconSize", "footbox", "linetype", "maxMessageSize", "nodesep", "ranksep", "responseMessageBelowArrow",
    };

    /// <summary>The largest font size that is accepted, in pixels.</summary>
    private const double MaxFontSize = 500;

    /// <summary>The largest line width that is accepted, in pixels.</summary>
    private const double MaxLineWidth = 100;

    /// <summary>The largest wrapping width that is accepted, in pixels.</summary>
    private const double MaxWrapWidth = 100_000;

    /// <summary>The element prefixes of the parameter names, with the elements each one styles.</summary>
    private static readonly (string Prefix, SkinElement[] Elements)[] Prefixes =
    [
        ("participant", [SkinElement.Participant]),
        ("actor", [SkinElement.Actor]),
        ("boundary", [SkinElement.Boundary]),
        ("control", [SkinElement.Control]),
        ("entity", [SkinElement.Entity]),
        ("database", [SkinElement.Database]),
        ("collections", [SkinElement.Collections]),
        ("queue", [SkinElement.Queue]),
        ("note", [SkinElement.Note]),
        ("sequenceGroupHeader", [SkinElement.GroupHeader]),
        ("sequenceGroupBody", [SkinElement.GroupBody]),
        ("sequenceGroup", [SkinElement.Group, SkinElement.GroupHeader]),
        ("sequenceBox", [SkinElement.Box]),
        ("sequenceReferenceHeader", [SkinElement.ReferenceHeader]),
        ("sequenceReference", [SkinElement.Reference, SkinElement.ReferenceHeader]),
        ("sequenceDivider", [SkinElement.Separator]),
        ("sequenceDelay", [SkinElement.Delay]),
        ("sequenceLifeLine", [SkinElement.LifeLine]),
        ("lifeLine", [SkinElement.LifeLine]),
        ("arrow", [SkinElement.Arrow, SkinElement.ActivityArrow]),
        ("activityDiamond", [SkinElement.ActivityDiamond]),
        ("activity", [SkinElement.Activity]),
        ("swimlaneTitle", [SkinElement.Swimlane]),
        ("swimlane", [SkinElement.Swimlane]),
        ("partition", [SkinElement.Partition]),
        ("title", [SkinElement.Title]),
        ("header", [SkinElement.Header]),
        ("footer", [SkinElement.Footer]),
        ("legend", [SkinElement.Legend]),
        ("caption", [SkinElement.Caption]),
    ];

    /// <summary>The elements whose text inherits the document's default font size.</summary>
    private static readonly SkinElement[] RootSizedElements =
    [
        SkinElement.Participant, SkinElement.Actor, SkinElement.Boundary, SkinElement.Control, SkinElement.Entity,
        SkinElement.Database, SkinElement.Collections, SkinElement.Queue, SkinElement.Legend, SkinElement.Caption,
        SkinElement.Class, SkinElement.ClassAttribute, SkinElement.Object, SkinElement.Map, SkinElement.Json, SkinElement.Package, SkinElement.Container,
        SkinElement.State, SkinElement.StateAttribute, SkinElement.StatePseudo, SkinElement.Component, SkinElement.Interface,
        SkinElement.Node, SkinElement.Rectangle, SkinElement.Folder, SkinElement.Frame, SkinElement.Cloud, SkinElement.Card,
        SkinElement.Artifact, SkinElement.Storage, SkinElement.File, SkinElement.Stack, SkinElement.Agent,
        SkinElement.Hexagon, SkinElement.Person, SkinElement.Label, SkinElement.UseCase, SkinElement.Action,
        SkinElement.Process, SkinElement.Archimate, SkinElement.Port, SkinElement.EmptyPackage, SkinElement.Lollipop,
    ];

    /// <summary>
    ///     The diagram types whose arrow parameters (<c>classArrowColor</c>) are those of the arrows of every type (PlantUML's
    ///     <c>patternCleanArrow</c>).
    /// </summary>
    private static readonly string[] ArrowTypes = ["activity", "class", "component", "object", "sequence", "state", "usecase"];

    /// <summary>
    ///     The element prefixes that only sequence diagrams read (the <c>sequence</c> forms of the eight participant
    ///     kinds), with the elements each one styles. Other diagram types draw actors too, so the prefix keeps these
    ///     parameters from changing them.
    /// </summary>
    private static readonly (string Prefix, SkinElement[] Elements)[] SequencePrefixes =
    [
        ("sequenceParticipant", [SkinElement.Participant]),
        ("sequenceActor", [SkinElement.Actor]),
        ("sequenceBoundary", [SkinElement.Boundary]),
        ("sequenceControl", [SkinElement.Control]),
        ("sequenceEntity", [SkinElement.Entity]),
        ("sequenceDatabase", [SkinElement.Database]),
        ("sequenceCollections", [SkinElement.Collections]),
        ("sequenceQueue", [SkinElement.Queue]),
    ];

    /// <summary>
    ///     The element prefixes that only the diagrams PlantUML lays out with Graphviz read (class, object, state, use case,
    ///     component, and deployment diagrams), with the elements each one styles; <c>arrow</c> also styles their links.
    /// </summary>
    private static readonly (string Prefix, SkinElement[] Elements)[] GraphPrefixes =
    [
        ("classStereotype", [SkinElement.ClassStereotype]),
        ("classAttribute", [SkinElement.ClassAttribute]),
        ("class", [SkinElement.Class]),
        ("objectStereotype", [SkinElement.ObjectStereotype]),
        ("objectAttribute", [SkinElement.Object]),
        ("object", [SkinElement.Object]),
        ("map", [SkinElement.Map]),
        ("package", [SkinElement.Package, SkinElement.EmptyPackage]),
        ("interface", [SkinElement.Interface]),
        ("stateAttribute", [SkinElement.StateAttribute]),
        ("state", [SkinElement.State]),
        ("arrow", [SkinElement.Arrow, SkinElement.ActivityArrow, SkinElement.SvekArrow]),
    ];

    /// <summary>
    ///     The element prefixes that only description diagrams read (use case, component, and deployment diagrams),
    ///     with the elements each one styles.
    /// </summary>
    private static readonly (string Prefix, SkinElement[] Elements)[] DescriptionPrefixes =
    [
        ("component", [SkinElement.Component]),
        ("node", [SkinElement.Node]),
        ("rectangle", [SkinElement.Rectangle]),
        ("folder", [SkinElement.Folder]),
        ("frame", [SkinElement.Frame]),
        ("cloud", [SkinElement.Cloud]),
        ("card", [SkinElement.Card]),
        ("artifact", [SkinElement.Artifact]),
        ("storage", [SkinElement.Storage]),
        ("file", [SkinElement.File]),
        ("stack", [SkinElement.Stack]),
        ("agent", [SkinElement.Agent]),
        ("hexagon", [SkinElement.Hexagon]),
        ("person", [SkinElement.Person]),
        ("label", [SkinElement.Label]),
        ("usecase", [SkinElement.UseCase]),
        ("archimate", [SkinElement.Archimate]),
    ];

    /// <summary>
    ///     Reads a <c>skinparam</c> statement (one line, or a block up to its closing brace), and refuses a
    ///     <c>&lt;style&gt;</c> block, the other way to set the look.
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the statement; advanced to the last statement read.</param>
    /// <param name="entries">The list that receives the parameters.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <returns>True when the statement is a <c>skinparam</c> statement.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the statement opens a <c>&lt;style&gt;</c> block, or a block is not closed, nests too deep or holds
    ///     a line that starts with <c>!</c>, or a name is too long.
    /// </exception>
    public static bool TryRead(IReadOnlyList<SourceStatement> statements, ref int index, List<SkinParamEntry> entries, PlantUmlLimits limits)
    {
        ArgumentNullException.ThrowIfNull(statements);
        ArgumentNullException.ThrowIfNull(entries);
        var statement = statements[index];
        var text = statement.Text;
        if (text.StartsWith("<style", StringComparison.OrdinalIgnoreCase))
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.StyleUnsupported,
                "<style> blocks are not supported",
                statement.Location,
                "set the look with 'skinparam' statements");
        }

        if (!IsSkinParam(text))
        {
            return false;
        }

        // skinparam name value, or skinparam name { ... } whose lines may open nested blocks ('element {'), as in
        // PlantUML, where the names of the open blocks prefix each parameter
        var rest = text["skinparam".Length..].Trim();
        if (rest.EndsWith('{'))
        {
            var prefixes = new Stack<string>();
            prefixes.Push(Named(string.Empty, rest[..^1].Trim(), statement));
            while (prefixes.Count > 0)
            {
                if (++index == statements.Count)
                {
                    throw NotClosed(statement);
                }

                var inner = statements[index];
                var innerText = inner.Text.Trim();
                if (innerText == "}")
                {
                    prefixes.Pop();
                }
                else if (innerText.StartsWith('!'))
                {
                    throw SvekSyntax.Error($"'{DiagramDetector.Shorten(innerText)}' is not a skin parameter", inner.Location, "write it before or after the block");
                }
                else if (innerText.EndsWith('{'))
                {
                    if (prefixes.Count >= limits.MaxNestingDepth)
                    {
                        throw new PlantUmlException(
                            PlantUmlDiagnosticCodes.LimitExceeded,
                            string.Create(CultureInfo.InvariantCulture, $"the skinparam blocks nest more than {limits.MaxNestingDepth} deep"),
                            inner.Location,
                            "nest fewer blocks, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");
                    }

                    prefixes.Push(Named(prefixes.Peek(), innerText[..^1].Trim(), inner));
                }
                else if (NestedDiagrams.HasMark(innerText))
                {
                    throw SvekSyntax.Error($"'{NestedDiagrams.Shown(innerText)}' is not a skin parameter", inner.Location, "move the diagram into a text, such as a note");
                }
                else if (innerText.Length > 0)
                {
                    var (name, value) = Split(innerText);
                    entries.Add(new SkinParamEntry(Named(prefixes.Peek(), name, inner), value));
                }
            }

            return true;
        }

        var (single, singleValue) = Split(rest);
        entries.Add(new SkinParamEntry(Named(string.Empty, single, statement), singleValue));
        return true;
    }

    /// <summary>
    ///     Creates the exception of a block without its closing brace, which would hide the rest of the diagram.
    /// </summary>
    /// <param name="statement">The statement that opens the block.</param>
    /// <returns>The exception.</returns>
    internal static PlantUmlException NotClosed(SourceStatement statement) =>
        new(PlantUmlDiagnosticCodes.SyntaxError, "the skinparam block is not closed", statement.Location, "close it with a line '}'");

    /// <summary>
    ///     Puts the names of the open blocks before a name. A block of many lines would repeat a long name on every line,
    ///     so the length has a limit.
    /// </summary>
    /// <param name="prefix">The names of the open blocks.</param>
    /// <param name="name">The name.</param>
    /// <param name="statement">The statement that holds the name.</param>
    /// <returns>The whole name.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is longer than <see cref="PlantUmlLimits.MaxSkinParamNameLength"/>.</exception>
    private static string Named(string prefix, string name, SourceStatement statement)
    {
        if (prefix.Length + name.Length > PlantUmlLimits.MaxSkinParamNameLength)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the name of a skinparam parameter is longer than the limit of {PlantUmlLimits.MaxSkinParamNameLength} characters"),
                statement.Location,
                "shorten the name");
        }

        return prefix + name;
    }

    /// <summary>
    ///     Decides whether a statement sets skin parameters: the word <c>skinparam</c> with a name or a brace after it.
    ///     (<c>skinparam : x</c> and <c>skinparam --&gt; A</c> are about an element of that name.)
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    internal static bool IsSkinParam(string text)
    {
        const string Word = "skinparam";
        if (!text.StartsWith(Word, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = text.AsSpan(Word.Length);
        var next = rest.TrimStart();
        return next.Length > 0 && (next[0] == '{' || (next.Length < rest.Length && (next.StartsWith("<<") || next[0] is '_' or '.' || char.IsLetterOrDigit(next[0]))));
    }

    /// <summary>
    ///     Applies skin parameters to a theme in order (a later value wins).
    /// </summary>
    /// <param name="theme">The theme to start from.</param>
    /// <param name="entries">The parameters.</param>
    /// <param name="graph">
    ///     Whether the diagram is one that PlantUML lays out with Graphviz (a class, object, state, or description
    ///     diagram), which also reads the <c>class</c>, <c>object</c>, <c>map</c>, <c>package</c>, <c>state</c>, and
    ///     <c>stateAttribute</c> prefixes and the settings <c>classAttributeIconSize</c>, <c>circledCharacterRadius</c>, <c>stateStartColor</c>,
    ///     and <c>stateEndColor</c>; false by default.
    /// </param>
    /// <param name="description">
    ///     Whether the diagram is a description diagram (use case, component, or deployment), which also reads the
    ///     prefixes of its symbols: <c>component</c>, <c>interface</c>, <c>node</c>, <c>rectangle</c>, <c>folder</c>,
    ///     <c>frame</c>, <c>cloud</c>, and <c>card</c> (and <c>database</c>, shared with sequence diagrams); false by
    ///     default.
    /// </param>
    /// <param name="sequence">
    ///     Whether the diagram is a sequence diagram, which also reads the <c>sequence</c> prefixes of the eight participant
    ///     kinds (<c>sequenceParticipant</c>, <c>sequenceActor</c>, <c>sequenceBoundary</c>, <c>sequenceControl</c>,
    ///     <c>sequenceEntity</c>, <c>sequenceDatabase</c>, <c>sequenceCollections</c>, and <c>sequenceQueue</c>) and
    ///     <c>sequenceArrow</c>; false by default.
    /// </param>
    /// <returns>The theme with the parameters applied.</returns>
    public static SkinTheme Apply(SkinTheme theme, IEnumerable<SkinParamEntry> entries, bool graph = false, bool description = false, bool sequence = false)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(entries);
        foreach (var entry in entries)
        {
            theme = TryApply(theme, entry, graph, description, sequence) ?? theme;
        }

        var handedOn = entries.Where(e => HandedOn.Contains(e.Name)).GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()).ToList();
        return handedOn.Count > 0 ? theme with { HandedOn = handedOn } : theme;
    }

    /// <summary>
    ///     The document and sequence settings.
    /// </summary>
    private enum Setting
    {
        /// <summary><c>backgroundColor</c>.</summary>
        BackgroundColor,

        /// <summary><c>defaultFontName</c>.</summary>
        DefaultFontName,

        /// <summary><c>defaultFontSize</c>.</summary>
        DefaultFontSize,

        /// <summary><c>defaultFontColor</c>.</summary>
        DefaultFontColor,

        /// <summary><c>roundCorner</c>.</summary>
        RoundCorner,

        /// <summary><c>shadowing</c>.</summary>
        Shadowing,

        /// <summary><c>arrowThickness</c>.</summary>
        ArrowThickness,

        /// <summary><c>sequenceMessageAlign</c>.</summary>
        MessageAlign,

        /// <summary><c>responseMessageBelowArrow</c>.</summary>
        ResponseBelowArrow,

        /// <summary><c>maxMessageSize</c>.</summary>
        MaxMessageSize,

        /// <summary><c>footbox</c>.</summary>
        Footbox,
    }

    /// <summary>
    ///     The properties of an element.
    /// </summary>
    private enum Property
    {
        /// <summary>The fill (<c>BackgroundColor</c>).</summary>
        Fill,

        /// <summary>The line (<c>BorderColor</c>, <c>Color</c>, <c>LineColor</c>).</summary>
        Line,

        /// <summary>The text color (<c>FontColor</c>).</summary>
        FontColor,

        /// <summary>The text size (<c>FontSize</c>).</summary>
        FontSize,

        /// <summary>The text family (<c>FontName</c>).</summary>
        FontName,

        /// <summary>The text style (<c>FontStyle</c>).</summary>
        FontStyle,

        /// <summary>The line width (<c>BorderThickness</c>, <c>Thickness</c>).</summary>
        LineWidth,
    }

    /// <summary>The setting names, without regard to case.</summary>
    private static readonly Dictionary<string, Setting> Settings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["backgroundColor"] = Setting.BackgroundColor,
        ["defaultFontName"] = Setting.DefaultFontName,
        ["defaultFontSize"] = Setting.DefaultFontSize,
        ["defaultFontColor"] = Setting.DefaultFontColor,
        ["roundCorner"] = Setting.RoundCorner,
        ["shadowing"] = Setting.Shadowing,
        ["arrowThickness"] = Setting.ArrowThickness,
        ["sequenceMessageAlign"] = Setting.MessageAlign,
        ["responseMessageBelowArrow"] = Setting.ResponseBelowArrow,
        ["maxMessageSize"] = Setting.MaxMessageSize,
        ["footbox"] = Setting.Footbox,
    };

    /// <summary>The property names, without regard to case.</summary>
    private static readonly Dictionary<string, Property> Properties = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BackgroundColor"] = Property.Fill,
        ["BorderColor"] = Property.Line,
        ["Color"] = Property.Line,
        ["LineColor"] = Property.Line,
        ["FontColor"] = Property.FontColor,
        ["FontSize"] = Property.FontSize,
        ["FontName"] = Property.FontName,
        ["FontStyle"] = Property.FontStyle,
        ["BorderThickness"] = Property.LineWidth,
        ["Thickness"] = Property.LineWidth,
    };

    /// <summary>The message alignments, in their canonical spelling.</summary>
    private static readonly string[] MessageAlignments = ["left", "center", "right", "direction", "reverseDirection"];

    /// <summary>
    ///     Applies one parameter.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="entry">The parameter.</param>
    /// <param name="graph">Whether the diagram also reads the graph prefixes and settings.</param>
    /// <param name="description">Whether the diagram also reads the prefixes of the description symbols.</param>
    /// <param name="sequence">Whether the diagram also reads the <c>sequence</c> prefixes.</param>
    /// <returns>The new theme, or null when the parameter has no effect.</returns>
    private static SkinTheme? TryApply(SkinTheme theme, SkinParamEntry entry, bool graph, bool description, bool sequence)
    {
        var type = ArrowTypes.FirstOrDefault(t => entry.Name.StartsWith(t + "arrow", StringComparison.OrdinalIgnoreCase));
        var name = entry.Name[(type?.Length ?? 0)..];
        var value = Unquote(entry.Value);
        if (name.Contains("<<", StringComparison.Ordinal))
        {
            return null;
        }

        // The document and sequence settings
        if (Settings.TryGetValue(name, out var setting))
        {
            return ApplySetting(theme, setting, value);
        }

        // The class settings of the graph diagrams
        if (graph && name.Equals("classAttributeIconSize", StringComparison.OrdinalIgnoreCase))
        {
            return Number(value, 0, 100) is { } iconSize ? theme with { ClassAttributeIconSize = iconSize } : null;
        }

        // (A participant with a stereotype may have a circle too)
        if ((graph || sequence) && name.Equals("circledCharacterRadius", StringComparison.OrdinalIgnoreCase))
        {
            return Number(value, 1, 100) is { } radius ? theme with { CircledCharacterRadius = radius } : null;
        }

        // The start and end circles of a state diagram: one color for the fill and the line
        if (graph && (name.Equals("stateStartColor", StringComparison.OrdinalIgnoreCase) || name.Equals("stateEndColor", StringComparison.OrdinalIgnoreCase)))
        {
            var circle = name.StartsWith("stateStart", StringComparison.OrdinalIgnoreCase) ? SkinElement.StateStart : SkinElement.StateEnd;
            return Color(value) is { } color ? theme.With(circle, s => s with { Fill = color, Line = color }) : null;
        }

        // An element property: the longest element prefix whose rest is a property name (a description prefix
        // replaces a graph one, and a graph prefix the shared one of the same name)
        (string Prefix, SkinElement[] Elements)[] prefixes = description ? DescriptionPrefixes : [];
        if (sequence)
        {
            prefixes = [.. prefixes, .. SequencePrefixes];
        }
        if (graph)
        {
            prefixes = [.. prefixes, .. GraphPrefixes.Where(g => !prefixes.Any(p => p.Prefix == g.Prefix))];
        }

        prefixes = [.. prefixes, .. Prefixes.Where(s => !prefixes.Any(p => p.Prefix == s.Prefix))];
        foreach (var (prefix, elements) in prefixes.OrderByDescending(p => p.Prefix.Length))
        {
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && Properties.TryGetValue(name[prefix.Length..], out var property))
            {
                return ApplyProperty(theme, Targets(prefix, elements, property), property, value);
            }
        }

        return null;
    }

    /// <summary>
    ///     Applies a document or sequence setting.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="setting">The setting.</param>
    /// <param name="value">The value.</param>
    /// <returns>The new theme, or null.</returns>
    private static SkinTheme? ApplySetting(SkinTheme theme, Setting setting, string value)
    {
        switch (setting)
        {
            case Setting.BackgroundColor:
                return Color(value) is { } background
                    ? AllElements(theme, s => s with { Page = Visible(background) ?? SkinTheme.White }).With(SkinElement.Legend, s => s with { Fill = Visible(background) })
                        with { Background = Visible(background) }
                    : null;
            case Setting.DefaultFontName:
                return AllElements(theme, s => s with { FontFamily = value });
            case Setting.DefaultFontSize:
                return Number(value, 1, MaxFontSize) is { } size
                    ? RootSizedElements.Aggregate(theme, (t, e) => t.With(e, s => s with { FontSize = size }))
                    : null;
            case Setting.DefaultFontColor:
                return TextColor(value) is { } fontColor ? AllElements(theme, s => s with { FontColor = fontColor }) : null;
            case Setting.RoundCorner:
                return Number(value, 0, MaxWrapWidth) is { } corner
                    ? SkinTheme.ParticipantElements.Append(SkinElement.MainFrame).Aggregate(theme, (t, e) => t.With(e, s => s with { RoundCorner = corner }))
                    : null;
            case Setting.Shadowing:
                return Flag(value) is { } shadowing ? theme with { Shadowing = shadowing } : null;
            case Setting.ArrowThickness:
                return Number(value, 0, MaxLineWidth) is { } thickness ? theme with { ArrowThickness = thickness } : null;
            case Setting.MessageAlign:
                var align = MessageAlignments.FirstOrDefault(a => a.Equals(value, StringComparison.OrdinalIgnoreCase));
                if (align is not null)
                {
                    return theme with { MessageAlign = align };
                }

                return null;
            case Setting.ResponseBelowArrow:
                return Flag(value) is { } below ? theme with { ResponseBelowArrow = below } : null;
            case Setting.MaxMessageSize:
                return Number(value, 1, MaxWrapWidth) is { } wrap ? theme with { MaxMessageSize = wrap } : null;
            default:
                var footbox = value.ToLowerInvariant();
                if (footbox is "show" or "true" or "hide" or "false")
                {
                    return theme with { Footbox = footbox is "show" or "true" };
                }

                return null;
        }
    }

    /// <summary>
    ///     Gets the elements a property of a prefix styles: a group's background is its header's, its font its
    ///     condition's, and a life line's background is its activation boxes'.
    /// </summary>
    /// <param name="prefix">The element prefix.</param>
    /// <param name="elements">The elements of the prefix.</param>
    /// <param name="property">The property.</param>
    /// <returns>The elements to change.</returns>
    private static SkinElement[] Targets(string prefix, SkinElement[] elements, Property property)
    {
        if (prefix == "sequenceGroup" && property == Property.Fill)
        {
            return [SkinElement.GroupHeader];
        }

        if (prefix == "sequenceReference" && property == Property.Fill)
        {
            return [SkinElement.Reference];
        }

        if (prefix == "sequenceGroup" && property is Property.FontSize or Property.FontColor or Property.FontName or Property.FontStyle)
        {
            return [SkinElement.Group];
        }

        // PlantUML gives the colors of packages to every frame
        if (prefix == "package" && property is Property.Fill or Property.Line)
        {
            return [.. elements, SkinElement.Container];
        }

        // PlantUML gives the font of the members to the whole box of a class, and has one font for a state
        if (property is Property.FontSize or Property.FontColor or Property.FontName or Property.FontStyle)
        {
            switch (prefix)
            {
                case "classAttribute":
                    return [SkinElement.Class, SkinElement.ClassStereotype, SkinElement.ClassAttribute];
                case "state" or "stateAttribute":
                    return [SkinElement.State, SkinElement.StateAttribute];
            }
        }

        return prefix is "lifeLine" or "sequenceLifeLine" && property == Property.Fill ? [SkinElement.ActivationBox] : elements;
    }

    /// <summary>
    ///     Applies a property to elements.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="elements">The elements.</param>
    /// <param name="property">The property.</param>
    /// <param name="value">The value.</param>
    /// <returns>The new theme, or null.</returns>
    private static SkinTheme? ApplyProperty(SkinTheme theme, SkinElement[] elements, Property property, string value)
    {
        Func<ElementStyle, ElementStyle>? change = property switch
        {
            Property.Fill => Color(value) is { } fill ? s => s with { Fill = Visible(fill) } : null,
            Property.Line => Color(value) is { } line ? s => s with { Line = Visible(line) } : null,
            Property.FontColor => TextColor(value) is { } font ? s => s with { FontColor = font } : null,
            Property.FontSize => Number(value, 1, MaxFontSize) is { } size ? s => s with { FontSize = size } : null,
            Property.FontName => s => s with { FontFamily = value },
            Property.FontStyle => FontStyle(value) is { } style ? s => s with { Bold = style.Bold, Italic = style.Italic } : null,
            _ => Number(value, 0, MaxLineWidth) is { } width ? s => s with { LineWidth = width } : null,
        };

        return change is null ? null : elements.Aggregate(theme, (t, e) => t.With(e, change));
    }
    /// <summary>
    ///     Changes the style of every element.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <param name="change">The change.</param>
    /// <returns>The new theme.</returns>
    private static SkinTheme AllElements(SkinTheme theme, Func<ElementStyle, ElementStyle> change) =>
        Enum.GetValues<SkinElement>().Aggregate(theme, (t, e) => t.With(e, change));

    /// <summary>
    ///     Maps a fully transparent color to no paint.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The color, or null when it is fully transparent.</returns>
    private static Rgba32? Visible(Rgba32 color) => color.A == 0 ? null : color;

    /// <summary>
    ///     Reads a color value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The color, or null.</returns>
    private static Rgba32? Color(string value)
    {
        if (TryParseColor(value, out var color))
        {
            return color;
        }

        return null;
    }

    /// <summary>
    ///     Reads the color of a text: a color, or <c>automatic</c>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The color, or null.</returns>
    private static Rgba32? TextColor(string value) =>
        value.TrimStart('#').Equals("automatic", StringComparison.OrdinalIgnoreCase) ? ElementStyle.AutomaticText : Color(value);

    /// <summary>
    ///     Reads a number within a range.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="minimum">The smallest accepted value.</param>
    /// <param name="maximum">The largest accepted value.</param>
    /// <returns>The number, or null.</returns>
    private static double? Number(string value, double minimum, double maximum)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
            double.IsFinite(number) && number >= minimum && number <= maximum)
        {
            return number;
        }

        return null;
    }

    /// <summary>
    ///     Reads a boolean value (<c>true</c>, <c>false</c>, <c>on</c>, <c>off</c>, <c>yes</c>, <c>no</c>).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The flag, or null.</returns>
    private static bool? Flag(string value)
    {
        switch (value.ToLowerInvariant())
        {
            case "true" or "on" or "yes":
                return true;
            case "false" or "off" or "no":
                return false;
            default:
                return null;
        }
    }

    /// <summary>
    ///     Reads a font style (<c>plain</c>, <c>bold</c>, <c>italic</c>, or both).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The style, or null.</returns>
    private static (bool Bold, bool Italic)? FontStyle(string value)
    {
        var words = value.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0 && words.All(w => w is "plain" or "normal" or "bold" or "italic"))
        {
            return (words.Contains("bold"), words.Contains("italic"));
        }

        return null;
    }

    /// <summary>
    ///     Splits a parameter text into its name and value.
    /// </summary>
    /// <param name="text">The text after <c>skinparam</c> (or a line of a block).</param>
    /// <returns>The name and the trimmed value.</returns>
    private static (string Name, string Value) Split(string text)
    {
        var end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        return (text[..end], text[end..].Trim());
    }

    /// <summary>
    ///     Removes the double quotes around a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value without its quotes.</returns>
    private static string Unquote(string value) =>
        value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;

    /// <summary>
    ///     Checks whether a statement starts with a keyword followed by white space or its end.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="keyword">The keyword.</param>
    /// <returns>True when it does.</returns>
    internal static bool IsKeyword(string text, string keyword) =>
        text.StartsWith(keyword, StringComparison.OrdinalIgnoreCase) &&
        (text.Length == keyword.Length || char.IsWhiteSpace(text[keyword.Length]));
}
