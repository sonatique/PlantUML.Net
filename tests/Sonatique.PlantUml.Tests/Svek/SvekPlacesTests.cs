using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Measures drawings whose texts and lines could be on each other, for all diagrams of elements and links.
/// </summary>
public class SvekPlacesTests
{
    /// <summary>
    ///     Validates that the label of a link and the note on it go to a free place beside the line, wherever that is, when
    ///     nothing is free next to the place that they were made for: under each text a line, an element, a label or a note
    ///     was in the way.
    /// </summary>
    /// <param name="body">The diagram.</param>
    [Theory]
    [InlineData("class C0\nclass C1\nC1 \"0..*\" --> C0\nC0 --> C1 : 0..1 per day\nC1 --> C0")]
    [InlineData("state S1\nstate S2\nS1 --> S2 : previous\nS2 --> S1 : a label\nnote right of S1 : a note")]
    [InlineData("rectangle \"a longer name\" as D1\n[D2]\nactor D3\nD3 -left-> D1\nD2 -> D1 : previous\nD3 --> D1 : uses")]
    [InlineData("class C0\nclass C1\nclass C2\nclass C3\nC0 [key] -> \"many\" C3 : previous\nC3 -> C1 : uses\nC3 -> C3 : a label\nC1 --> C1")]
    [InlineData("interface D1\nnode D2\nD2 -[norank]-> D1 : go\nD1 -> \"1\" D2\nD2 --> D1 : sends a message")]
    [InlineData("[D1]\nusecase D2\nD1 ..> D2\nnote on link : on it\nD2 --> D1 : sends a message")]
    [InlineData("skinparam linetype ortho\nrectangle \"a longer name\" as D1\ninterface D2\nD1 -> D2\nD1 \"0..*\" --> D1 : 0..1 per day")]
    [InlineData("skinparam linetype polyline\ninterface D1\ncomponent D2\nD1 ---> D2\nD1 ---> D1 : go\nD1 -- D1\nnote on link : on it")]
    [InlineData("[Queue]\nnode Worker\n[Scheduler]\nQueue ..> Worker : events\nQueue -> Scheduler\nQueue --> Scheduler : reads")]
    [InlineData("actor Customer\n(Log in)\n(Place order)\n(Pay)\n(Cancel order)\nCustomer --> (Log in) : then\nCustomer -> (Place order) : uses\n(Place order) ..> (Pay)\nCustomer -> (Cancel order)\n(Log in) --> (Pay)")]
    [InlineData("left to right direction\n[*] --> Closed\nClosed --> Paused : belongs to\nClosed --> Loading : timeout\nLoading --> Locked : timeout\nPaused --> Closed : pause\nPaused --> Closed : reads\nLocked --> [*]\nnote on link : async")]
    [InlineData("class Oven\nOven -- Tray : holds\nOven \"1\" -- \"0..*\" Tray : heats\nDough -> Tray : lies on\nnote right\na note in braces\nwith two lines\nend note\nDough -> Oven : goes into\nDough --> Loaf\nnote \"A note alone\" as N\nN .. Oven")]
    public void PlantUmlSvekLayout_Run_LabelsAndNotesOfLinks_AreClear(string body) => Assert.Empty(HiddenTexts(Placed(body)));

    /// <summary>
    ///     Validates that a label with too little room on both sides of its line goes on its own line and not on the next
    ///     one, whose label it would seem to be.
    /// </summary>
    /// <param name="body">The diagram.</param>
    /// <param name="link">The link with that label.</param>
    [Theory]
    [InlineData("actor Customer\n(Log in)\n(Place order)\nCustomer --> (Place order)\nCustomer ..> (Log in) : <<extend>>\n(Log in) ..> Customer\n(Log in) -- (Place order)", "Customer to Log in")]
    [InlineData("component API\ncomponent Billing\nnode Search\nBilling --> API : sends\nAPI ..> Billing : stores\nAPI -- Search : pause\nAPI --> Billing : creates", "API to Billing")]
    public void PlantUmlSvekLayout_Run_LabelsWithoutRoom_StayWithTheirLine(string body, string link) =>
        Assert.Equal([$"the line {link} runs through a text of {link}"], HiddenTexts(Placed(body)));

    /// <summary>
    ///     Validates that a label whose first place is covered comes back between its line and the next one, when it would
    ///     else go past that one: every label is within 5 pixels of its own line.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LabelsBetweenNearLines_StayBesideTheirLine()
    {
        // Act
        var placement = Placed("left to right direction\nqueue Queue\nnode API\ndatabase Logger\nnode Scheduler\nQueue -- API\nQueue -- Logger : HTTPS\nAPI -- Scheduler : notifies\nAPI --> Scheduler : writes\nAPI ..> Scheduler");

        // Assert
        Assert.DoesNotContain(placement.Links, l => l.Label is { } label && Gap(l, label.Box) > 5);
    }

    /// <summary>
    ///     Validates that a label is not crossed out by its own line when it finds no free place: it rather stays away from it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LabelWithoutRoom_IsNotCrossedOut()
    {
        // Act
        var placement = Placed("left to right direction\n[*] --> Ready\nReady --> Error : reads\nReady --> Locked\nError --> Ready : on error\nError --> Ready : timeout\nError --> Ready\nLocked --> [*]\nnote bottom of Locked : check this");

        // Assert
        Assert.DoesNotContain(placement.Links, l => l.Label is { Text.Text: "timeout" } label && Samples(l).Any(p => IsInside(label.Box, p)));
    }

    /// <summary>
    ///     Validates that several links between the same two elements are apart when dagre has the same line for them: when
    ///     one of the elements is in a package, and when one link starts at a row of its element.
    /// </summary>
    /// <param name="body">The diagram.</param>
    [Theory]
    [InlineData("package P {\nclass A\n}\nA -> B\nA -> B")]
    [InlineData("package P {\nclass A\n}\nA -> B : one\nA -> B : two\nB -> A : three")]
    [InlineData("left to right direction\nstate K1 {\nstate S2\nstate S3\n[*] --> S2\n}\nstate S4\n[*] -> S2\nS3 -> S4\nS3 -> S4 : 0..1 per day")]
    [InlineData("class A {\nx\ny\n}\nclass B\nA::x -> B\nA -> B\nA -> B")]
    public void PlantUmlSvekLayout_Run_LinksBetweenTheSameElements_AreApart(string body)
    {
        // Act
        var lines = Placed(body).Links.Where(l => l.Drawn).GroupBy(l => string.Join(' ', new[] { l.Link.From.Id, l.Link.To.Id }.Order())).ToList();

        // Assert: at most a third of the points of a line are within two pixels of another line
        Assert.Contains(lines, g => g.Count() > 1);
        Assert.All(lines.SelectMany(g => g.SelectMany(a => g.Where(b => a != b).Select(b => (A: Samples(a).ToList(), B: Samples(b).ToList())))), pair =>
            Assert.True(pair.A.Count(p => pair.B.Exists(q => Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) < 2)) < pair.A.Count / 3));
    }

    /// <summary>
    ///     Validates that a link from an element to itself goes to a side of the element where no line runs through it and
    ///     where its label is on no neighbor.
    /// </summary>
    /// <param name="body">The diagram.</param>
    [Theory]
    [InlineData("class A\nA -> Item\nA --> A : previous")]
    [InlineData("class A\nItem -> A\nA -> Next\nA --> A : previous\nA --> A : again")]
    [InlineData("left to right direction\nclass A\nA -> Item\nA --> A : previous\nA --> Next\nItem --> A")]
    [InlineData("left to right direction\npackage P {\ncomponent A\ncomponent B\n}\nA --> B\nA --> A : previous\nB --> B")]
    [InlineData("usecase U\nactor V\nU -> V\nU --> U : previous\nV --> V\nV -> [Item]\nV --> [Next]")]
    [InlineData("[*] --> Idle\nIdle --> Ready\nIdle --> Failed\nFailed -> Running\nFailed --> Failed : previous")]
    [InlineData("class Order\nclass Customer\nclass Cart\nclass Address\nOrder --> Customer\nOrder --> Cart\nCart -> Address\nCart --> Cart : parent")]
    public void PlantUmlSvekLayout_Run_LinksToTheSameElement_AreClear(string body)
    {
        // Act
        var placement = Placed(body);

        // Assert
        var loops = placement.Links.ToLookup(l => l.Link.From == l.Link.To, l => (Name: NameOf(l), Points: Samples(l).ToList()));
        Assert.Empty(from loop in loops[true] from line in loops[false] where loop.Points.Exists(p => line.Points.Exists(q => Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) < 1)) select $"{line.Name} through {loop.Name}");
        Assert.Empty(HiddenTexts(placement));
    }

    /// <summary>
    ///     Validates that a link between two ports on one side of a frame goes round the names between them, in a left to
    ///     right diagram, and that its label is on no port and no name.
    /// </summary>
    /// <param name="side">The kind of the ports.</param>
    /// <param name="links">The links.</param>
    [Theory]
    [InlineData("portin", "p0 --> p3 : a label")]
    [InlineData("portin", "p0 --> p1\np0 --> p2 : a label")]
    [InlineData("portout", "p0 --> p3\np1 --> p2 : go\np3 --> p0")]
    public void PlantUmlSvekLayout_Run_LinksBetweenPortsOfOneSide_AreClearOfNames(string side, string links)
    {
        // Act
        var ports = string.Concat(new[] { "first", "second", "third", "fourth" }.Select((name, i) => $"{side} \"{name} name\" as p{i}\n"));
        var placement = Placed($"left to right direction\ncomponent C {{\n{ports}component X\n}}\n{links}");

        // Assert
        var names = placement.Entities.Where(e => e.Name is not null).Select(e => e.Name!.Value).ToList();
        Assert.Equal(4, names.Count);
        Assert.All(placement.Links, l => Assert.DoesNotContain(Samples(l), p => names.Exists(n => IsInside(n, p))));
        Assert.All(placement.Links.Where(l => l.Label is not null), l => Assert.DoesNotContain(names, n => Overlap(n, l.Label!.Box)));
        Assert.Empty(HiddenTexts(placement));
    }

    /// <summary>
    ///     Validates that the cardinalities and roles at the ends of links go along their line, or to its other side, when a
    ///     line runs through their first place or another text is there.
    /// </summary>
    /// <param name="body">The diagram.</param>
    [Theory]
    [InlineData("A \"1\" -- \"0..*\" B\nB \"2\" --> \"3\" A")]
    [InlineData("class A {\nx\ny\n}\nclass B {\nk\nl\n}\nA::x \"1\" --> \"0..*\" B::l\nA::y \"1\" --> B::k\nB --> A")]
    [InlineData("A \"1\"/+owner --> \"0..*\"/item B\nA --> C\nB --> A")]
    [InlineData("[D1]\nactor D2\nD1 -> \"many\" D2 : uses\nD2 ..> D1\nD2 ---> D1\nnote left of D1 : a note")]
    [InlineData("class Address {\n+name : String\n+save()\n}\nclass User\nclass Customer\nAddress \"0..1\" --> User\nUser ..> Customer : uses\nAddress ..> User\nnote right of User : check this")]
    [InlineData("[D1]\nactor D2\nD2 -up-> \"many\" D2\nD2 -> D1 : on error\nD2 -> D1")]
    [InlineData("[D1]\ndatabase D2\nnode D3\nnode D4\nD4 -up-> \"many\" D1\nD4 ..> \"1\" D1\nnote on link : on it")]
    [InlineData("skinparam linetype ortho\ndatabase D1\ninterface D2\nactor D3\nD3 --> D2\nD3 --> \"0..*\" D3 : go\nD3 -> D1\nD2 --> \"1\" D3")]
    public void PlantUmlSvekLayout_Run_TextsAtTheEndsOfLinks_AreClear(string body) => Assert.Empty(HiddenTexts(Placed(body)));

    /// <summary>
    ///     Lays the diagram of a text out.
    /// </summary>
    /// <param name="body">The lines between the first and the last.</param>
    /// <returns>The placement.</returns>
    private static SvekPlacement Placed(string body) => Place(PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml").Diagram switch
    {
        ClassModel model => model.Lower(Context()),
        DescriptionModel model => model.Lower(Context()),
        var model => ((StateModel)model).Lower(Context()),
    });

    /// <summary>
    ///     Finds the texts and notes on links with something on them, and those that the line of another link is nearer to
    ///     than their own, by more than a pixel: a reader takes them for the texts of that link. Two loops of one
    ///     element lie in each other, so the label of the inner one can be nearer to the outer one.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <returns>What is on what.</returns>
    private static List<string> HiddenTexts(SvekPlacement placement)
    {
        var drawn = placement.Links.Where(l => l.Drawn).ToList();
        var onLinks = drawn.SelectMany(l => new[] { l.Label, l.TailLabel, l.HeadLabel, l.TailRole, l.HeadRole }.Where(t => t is not null).Select(t => (Link: l, t!.Box))).ToList();
        var notes = placement.Notes.Where(n => n.Note.Link is not null).Select(n => (Name: "a note on a link", n.Box)).ToList();
        var texts = onLinks.Select(t => (Name: $"a text of {NameOf(t.Link)}", t.Box)).Concat(notes).ToList();
        var boxes = placement.Entities.Select(e => (Name: e.Entity.Id, e.Box)).Concat(placement.Notes.Where(n => n.Note.Link is null).Select(n => (Name: n.Note.Id, n.Box))).ToList();
        return
        [
            .. from line in drawn from text in texts where Samples(line).Any(p => IsInside(text.Box, p)) select $"the line {NameOf(line)} runs through {text.Name}",
            .. from box in boxes.Concat(notes) from text in texts where box != text && Overlap(box.Box, Smaller(text.Box)) select $"{text.Name} is on {box.Name}",
            .. from other in onLinks from text in onLinks where other != text && Overlap(Letters(other.Box), Letters(text.Box)) select $"a text of {NameOf(text.Link)} is on a text of {NameOf(other.Link)}",
            .. from text in onLinks
               from line in drawn where line != text.Link && !(line.Link.From == line.Link.To && NameOf(line) == NameOf(text.Link)) && Gap(line, text.Box) < Gap(text.Link, text.Box) - 1
               select $"a text of {NameOf(text.Link)} is nearer to the line {NameOf(line)}",
        ];

        static SceneRect Smaller(SceneRect box) => new(box.X + 1, box.Y + 1, box.Width - 2, box.Height - 2);

        // (above the letters of a line of text its box is empty, 2.5 pixels at the size of 13)
        static SceneRect Letters(SceneRect box) => new(box.X + 1, box.Y + 3.5, box.Width - 2, box.Height - 4.5);
    }

    /// <summary>
    ///     Gets the distance between the points of a line and a box.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="box">The box.</param>
    /// <returns>The distance; 0 when the line runs through the box.</returns>
    private static double Gap(PlacedLink line, SceneRect box) =>
        Samples(line).Min(p => Math.Sqrt(Math.Pow(Math.Max(Math.Max(box.X - p.X, p.X - box.Right), 0), 2) + Math.Pow(Math.Max(Math.Max(box.Y - p.Y, p.Y - box.Bottom), 0), 2)));

    /// <summary>
    ///     Names a link in a message.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <returns>Its two ends.</returns>
    private static string NameOf(PlacedLink link) => $"{link.Link.From.Id} to {link.Link.To.Id}";
}
