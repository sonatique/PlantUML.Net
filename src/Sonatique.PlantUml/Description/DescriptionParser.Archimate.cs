// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Description;

/// <summary>
///     The <c>archimate</c> statement of <see cref="DescriptionParser"/>, whose color comes before the name and tells the
///     layer (<c>#Business</c>, <c>#Application</c>, <c>#Technology</c>, ...).
/// </summary>
internal sealed partial class DescriptionParser
{
    /// <summary>The stereotypes that PlantUML draws as an icon: the names of its ArchiMate sprites.</summary>
    private static readonly HashSet<string> ArchimateIcons = new(StringComparer.Ordinal)
    {
        "access", "activity", "actor", "aggregation", "application-collaboration", "application-component",
        "application-data-object", "application-dataobject", "application-event", "application-function",
        "application-interaction", "application-interface", "application-process", "application-service", "assessment",
        "assessment-filled", "assignment", "association", "association-unidirect", "business-activity",
        "business-actor", "business-collaboration", "business-contract", "business-event", "business-function",
        "business-interaction", "business-interface", "business-location", "business-meaning", "business-object",
        "business-process", "business-product", "business-representation", "business-role", "business-service",
        "business-value", "collaboration", "communication-path", "component", "composition", "constraint",
        "constraint-filled", "contract", "deliverable", "deliverable-filled", "device", "driver", "driver-filled",
        "equipment", "event", "facility", "flow", "function", "gap", "gap-filled", "goal", "goal-filled",
        "implementation-deliverable", "implementation-event", "implementation-gap", "implementation-plateau",
        "implementation-workpackage", "influence", "interaction", "interface", "interface-required",
        "interface-symmetric", "junction", "junction-and", "junction-or", "location", "material", "meaning",
        "motivation-assessment", "motivation-constraint", "motivation-driver", "motivation-goal", "motivation-meaning",
        "motivation-outcome", "motivation-principle", "motivation-requirement", "motivation-stakeholder",
        "motivation-value", "network", "node", "object", "other-grouping", "other-location", "physical-equipment",
        "physical-facility", "physical-material", "plateau", "principle", "principle-filled", "process", "product",
        "realisation", "representation", "requirement", "requirement-filled", "role", "service", "serving",
        "specialisation", "specialization", "stakeholder", "stakeholder-filled", "strategy-capability",
        "strategy-course-of-action", "strategy-courseofaction", "strategy-resource", "strategy-valuestream",
        "system-software", "technology-artifact", "technology-collaboration", "technology-communication-network",
        "technology-communication-path", "technology-communicationnetwork", "technology-device",
        "technology-distribution-network", "technology-distributionnetwork", "technology-equipment", "technology-event",
        "technology-facility", "technology-function", "technology-interaction", "technology-interface",
        "technology-material", "technology-node", "technology-path", "technology-process", "technology-service",
        "technology-system-software", "technology-systemsoftware", "triggering", "used-by", "value", "workpackage",
        "workpackage-filled",
    };

    /// <summary>
    ///     Reads <c>archimate [#color] names [&lt;&lt;S&gt;&gt;]</c>, followed by nothing, the opener <c>{</c> of a
    ///     container, or, after one name, <c>[</c> and the lines of its text.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    /// <exception cref="PlantUmlException">Thrown when the statement cannot be read, or has an icon.</exception>
    private int ReadArchimate(int index)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var i = "archimate".Length;
        SvekSyntax.SkipSpaces(text, ref i);
        if (text[i] != '#' && i == "archimate".Length + 1)
        {
            // PlantUML wants white space before and after the color, also when no color is written
            throw Error("the archimate element needs a color", statement.Locate(i), "write for example 'archimate #Technology \"Web server\" as web'");
        }

        var colors = new DescriptionElement(string.Empty, string.Empty, DescriptionSymbol.Archimate, statement.Location);
        ReadColors(statement, ref i, colors);
        var (code, display, _, _, early) = ReadNames(statement, ref i, null, false);
        var stereotypes = early.Select(Stereotype.Shown).Concat(Stereotype.ReadNames(text, ref i)).ToList();
        if (stereotypes.Count > 1 || stereotypes.Exists(s => !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
        {
            throw Error("an archimate element takes one stereotype of letters, digits, '-', and '_'", statement.Location, "write for example 'archimate #Business \"Sales\" as sales <<front-office>>'");
        }

        if (stereotypes.Exists(ArchimateIcons.Contains))
        {
            throw Unsupported($"the icon '{stereotypes[0]}' of an archimate element is not drawn", statement.Location);
        }

        // (as in PlantUML, only the form over several lines may have an address)
        var at = i;
        SvekSyntax.SkipAddress(text, ref at);
        var opener = text[at..].TrimEnd();
        var multiline = display is null && opener.StartsWith('[') && !opener.EndsWith(']');
        var rest = multiline ? opener : text[i..].TrimEnd();
        var container = rest == "{";
        if (multiline)
        {
            (display, index) = ReadMultiline(_statements, index, string.Empty, DiagramDetector.BracketCloser, _limits);

            // Only here PlantUML drops the blanks around the lines, so a tree has one level (the carriage return before a
            // mark is no blank: see JoinLines)
            display = string.Join('\n', display.Split('\n', StringSplitOptions.TrimEntries)
                .Select(line => line.Length > 0 && LineMarks.IsLineEnd(line[0]) ? '\r' + line : line));
            if (rest != "[" || _statements[index].Text.Trim() != "]")
            {
                // PlantUML draws the element without this text
                throw Unsupported("the text beside the brackets of an archimate element is not drawn", (rest == "[" ? _statements[index] : statement).Location);
            }
        }

        // PlantUML changes an element that has the name already, wherever it is; only a text over several lines makes a new one
        var place = PlaceOf(code, reuse: !multiline, statement.Location);
        if (place.Data is DescriptionNote)
        {
            throw Error($"the name '{Shorten(code)}' is already used by a note", statement.Location, "give the element another name");
        }

        var element = place.Data as DescriptionElement;
        if (element is not null && multiline)
        {
            throw Error($"the element '{Shorten(code)}' is already defined as {Article(element)}", statement.Location, "give this one another name");
        }

        // The form over several lines has the look of a rectangle in PlantUML, also for the skin parameters
        element ??= Create(place, multiline ? DescriptionSymbol.Rectangle : DescriptionSymbol.Archimate, statement.Location, isContainer: container);
        if (container)
        {
            (element.IsContainer, element.Symbol) = (true, DescriptionSymbol.Archimate);
        }

        _implied.Remove(element);
        element.Display = display;
        element.Colors = colors.Colors;
        if (stereotypes.Count > 0)
        {
            SetStereotypes(element, stereotypes, statement);
        }

        if (!multiline)
        {
            ReadOpener(statement, i, element, place, DescriptionSymbol.Archimate);
        }

        return index;
    }
}
