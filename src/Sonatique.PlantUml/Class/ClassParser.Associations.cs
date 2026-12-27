// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <content>
///     The reader of the association classes: <c>(A, B) .. C</c> puts a point in the middle of the link between
///     <c>A</c> and <c>B</c>, and a line from there to <c>C</c>. And the reader of the constraints between two links.
/// </content>
internal sealed partial class ClassParser
{
    /// <summary>The association classes read so far.</summary>
    private readonly List<Association> _associations = [];

    /// <summary>The constraints between links, in order.</summary>
    private readonly List<ClassConstraint> _constraints = [];

    /// <summary>The points in the middle of links, in order.</summary>
    private readonly List<ClassPoint> _points = [];

    /// <summary>
    ///     Reads a link of which one end, or both, is the link between two elements (PlantUML's <c>associationClass</c>).
    /// </summary>
    /// <remarks>
    ///     As in PlantUML, the lengths and the sides only depend on the link between the two elements and on the number of
    ///     their association classes: a direction and a length at the arrow change nothing.
    /// </remarks>
    /// <param name="statement">The statement.</param>
    /// <param name="read">The link statement.</param>
    /// <param name="from">The two names of the first end, or null when it is one name.</param>
    /// <param name="to">The two names of the second end, or null when it is one name.</param>
    /// <exception cref="PlantUmlException">Thrown when an element does not exist, or two elements have too many association classes.</exception>
    private void ReadAssociation(SourceStatement statement, SvekLinkStatement read, (string First, string Second)? from, (string First, string Second)? to)
    {
        var location = statement.Location;
        ClassNode Known(string name) => _names.Get(CurrentPlace, name)
            ?? throw SvekSyntax.Error($"there is no element '{Shorten(name)}'", location, "declare both elements before the statement that joins their link", nextKindMayDraw: true);
        (ClassNode First, ClassNode Second)? Couple((string First, string Second)? names) => names is { } n ? (Known(n.First), Known(n.Second)) : null;
        List<Association> Of((ClassNode First, ClassNode Second) couple) => _associations.FindAll(a => IsBetween(a.First, a.Second, couple));

        // (as in PlantUML, only the text after the colon as it is written, and what stands at the arrow)
        ClassLink Joined(ClassNode first, ClassNode second, int length)
        {
            var link = LinkFrom(read with { Label = read.LabelText is null ? null : SvekSyntax.Guillemets(read.LabelText.Trim()), LabelArrow = LinkLabelArrow.None, TailLabel = read.HasLabelAtArrow ? read.TailLabel : null, HeadLabel = read.HasLabelAtArrow ? read.HeadLabel : null }, first, second);
            (link.Length, link.Direction, link.NoRank) = (length, LinkDirection.None, false);
            return link;
        }

        var (first, second) = (Couple(from), Couple(to));
        if (first is { } a && second is { } b)
        {
            if (Of(a).Count + Of(b).Count > 0)
            {
                throw SvekSyntax.Error("a link with an association class cannot be joined to another link", location, "join the two links first, or use a class between them", nextKindMayDraw: true);
            }

            var (start, _, _, _) = Split(a, CurrentPackage, location);
            var (end, _, _, _) = Split(b, CurrentPackage, location);
            AddLink(Joined(start, end, 1));
            return;
        }

        var couple = (first ?? second)!.Value;
        var known = Of(couple);
        if (known.Count > 1)
        {
            throw SvekSyntax.Error("the link has two association classes already", location, "use a class between the two elements", nextKindMayDraw: true);
        }

        var associated = ResolveEnd(first is null ? read.From : read.To, statement);
        var other = known.FirstOrDefault();
        var package = couple.First.Package == couple.Second.Package ? couple.First.Package : CurrentPackage;
        var (point, half1, half2, length) = Split(couple, package, location, other is null ? null : 2);

        // The class stands beside the point, but below it when the two elements stand side by side
        var isLoop = couple.First == couple.Second;
        var link = first is null
            ? Joined(associated, point, 1)
            : Joined(point, associated, 1);
        link.Length = other is null && ((length == 1 && !isLoop) || (length == 2 && isLoop)) ? 2 : 1;
        if (other is not null)
        {
            // Both points in one row, the first class before them and the second after them
            if (other.Length == 1)
            {
                (other.Half1.Length, other.Half2.Length, other.Link.Length) = (2, 2, 1);
            }

            other.Link.Direction = other.Link.From is ClassPoint ? LinkDirection.Left : LinkDirection.Right;
            link.Direction = link.From is ClassPoint ? LinkDirection.Right : LinkDirection.Left;
            AddLink(new ClassLink(NextLinkId(), other.Point, point, location) { Length = 1, Style = LinkStyle.Hidden });
        }

        AddLink(link);
        _associations.Add(new Association(couple.First, couple.Second, point, half1, half2, link, length));
    }

    /// <summary>
    ///     Puts a point in the middle of the last link between two elements, or of a new plain one: the link becomes two.
    /// </summary>
    /// <param name="couple">The two elements.</param>
    /// <param name="package">The package of the point, or null.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="length">The length of the halves, or null for the length of the link.</param>
    /// <returns>The point, the two halves, and the length of the link.</returns>
    private (ClassPoint Point, ClassLink Half1, ClassLink Half2, int Length) Split((ClassNode First, ClassNode Second) couple, ClassPackage? package, PlantUmlLocation location, int? length = null)
    {
        var at = _links.FindLastIndex(l => IsBetween(l.From, l.To, couple));
        var whole = at < 0 ? new ClassLink(NextLinkId(), couple.First, couple.Second, location) : _links[at];
        if (at >= 0)
        {
            _links.RemoveAt(at);
        }

        CountNode(location);
        var point = new ClassPoint("point\"" + (_points.Count + 1).ToString(CultureInfo.InvariantCulture), location)
        {
            Package = package,
            Together = package == CurrentPackage ? CurrentTogether : null,
            KnownName = _names.PrefixIn(CurrentPlace) + "apoint",
        };
        _points.Add(point);
        _lastNode = point;

        // (as in PlantUML, both lines are drawn when the link is hidden, and take their place when it is 'norank')
        ClassLink Half(ClassNode from, ClassNode to, string? fromMember, string? toMember) => new(NextLinkId(), from, to, whole.Location)
        {
            FromMember = fromMember,
            ToMember = toMember,
            Middle = whole.Middle,
            Style = whole.Style == LinkStyle.Hidden ? LinkStyle.Solid : whole.Style,
            Thickness = whole.Thickness,
            Color = whole.Color,
            Colors = whole.Colors,
            TextColor = whole.TextColor,
            Length = length ?? whole.Length,
            Direction = whole.Direction,
            Weight = whole.Weight,
        };
        var half1 = Half(whole.From, point, whole.FromMember, null);
        (half1.TailDecor, half1.TailLabel, half1.TailRole, half1.TailQualifier) = (whole.TailDecor, whole.TailLabel, whole.TailRole, whole.TailQualifier);
        (half1.Label, half1.LabelArrow) = (whole.Label, whole.LabelArrow);
        var half2 = Half(point, whole.To, null, whole.ToMember);
        (half2.HeadDecor, half2.HeadLabel, half2.HeadRole, half2.HeadQualifier) = (whole.HeadDecor, whole.HeadLabel, whole.HeadRole, whole.HeadQualifier);
        foreach (var note in _notes.Where(n => n.OnLink == whole))
        {
            note.OnLink = half1;
        }

        foreach (var constraint in _constraints)
        {
            (constraint.First, constraint.Second) = (constraint.First == whole ? half1 : constraint.First, constraint.Second == whole ? half1 : constraint.Second);
        }

        AddLink(half1);
        AddLink(half2);
        return (point, half1, half2, whole.Length);
    }

    /// <summary>
    ///     Reads a constraint between the two links before it; a link with a note does not count (PlantUML's
    ///     <c>getTwoLastLinks</c>).
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="text">The text of the constraint.</param>
    /// <param name="colorAt">The index of its color, or null.</param>
    /// <exception cref="PlantUmlException">Thrown when there are no two links, or PlantUML would lose a part without a word.</exception>
    private void ReadConstraint(SourceStatement statement, string text, int? colorAt)
    {
        var location = statement.Location;
        var last = Enumerable.Reverse(_links).Where(l => !l.TouchesNote && l is not { From: ClassPoint, To: ClassPoint, Style: LinkStyle.Hidden }).Take(2).ToList();
        if (last.Count < 2)
        {
            throw Error("a constraint needs two links before it", location, "write 'constraint on links : text' after the two links");
        }

        if (colorAt is { } at)
        {
            throw Unsupported("the color of a constraint is not drawn", statement.Locate(at));
        }

        if (last.Exists(l => l.Style == LinkStyle.Hidden))
        {
            throw Unsupported("a constraint on a hidden link is not drawn", location);
        }

        // PlantUML draws the last one only
        if (_constraints.Exists(c => last.Contains(c.First) || last.Contains(c.Second)))
        {
            throw Unsupported("a second constraint on the same link is not drawn", location);
        }

        CheckLabel(text, location);
        _constraints.Add(new ClassConstraint(last[1], last[0], text, location));
    }

    /// <summary>
    ///     Decides whether two ends are the two elements of a couple, in any order.
    /// </summary>
    /// <param name="from">The first end.</param>
    /// <param name="to">The second end.</param>
    /// <param name="couple">The couple.</param>
    /// <returns>True when they are.</returns>
    private static bool IsBetween(ClassNode from, ClassNode to, (ClassNode First, ClassNode Second) couple) =>
        (from == couple.First && to == couple.Second) || (from == couple.Second && to == couple.First);

    /// <summary>
    ///     An association class: a class that hangs on the link between two elements.
    /// </summary>
    /// <param name="First">The first element.</param>
    /// <param name="Second">The second element.</param>
    /// <param name="Point">The point in the middle of their link.</param>
    /// <param name="Half1">The link from an element to the point.</param>
    /// <param name="Half2">The link from the point to the other element.</param>
    /// <param name="Link">The link between the point and the association class.</param>
    /// <param name="Length">The length of the link between the two elements.</param>
    private sealed record Association(ClassNode First, ClassNode Second, ClassPoint Point, ClassLink Half1, ClassLink Half2, ClassLink Link, int Length);
}
