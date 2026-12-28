using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Tests of JSON values as texts of the preprocessor. The paths into a value are tested with the expressions that
///     use them.
/// </summary>
public class JsonTextTests
{
    /// <summary>
    ///     Validates that a value is written without blanks, with each of two equal keys, with numbers as they were, and
    ///     with the escapes of PlantUML; and that its length and depth are known.
    /// </summary>
    /// <param name="text">The JSON as it is read.</param>
    /// <param name="expected">The JSON as it is written.</param>
    /// <param name="depth">The depth.</param>
    [Theory]
    [InlineData("{ \"a\" : [ 1 , 2 ] }", "{\"a\":[1,2]}", 2)]
    [InlineData("{\"a\": 1, \"a\": 2}", "{\"a\":1,\"a\":2}", 1)]
    [InlineData("[true, false, null, -0, 1.50e+3]", "[true,false,null,-0,1.50e+3]", 1)]
    [InlineData("[{}, [], \"\"]", "[{},[],\"\"]", 2)]
    [InlineData("\"\\u00e9\\t\\n\\r\\b\\f\\/\\u0001\\u001F\\u2028\\u2029\\\"\\\\\"", "\"\u00e9\\t\\n\\r\\u0008\\u000c/\\u0001\\u001f\\u2028\\u2029\\\"\\\\\"", 0)]
    [InlineData("{\"a\\nb\": \"\\uD83D\\uDE00\"}", "{\"a\\nb\":\"\U0001F600\"}", 1)]
    [InlineData("{ // one\n\"a\": 1 // two\r\n, // three\n\"b\": \"//\"}", "{\"a\":1,\"b\":\"//\"}", 1)]
    public void JsonText_Write_IsThatOfPlantUml(string text, string expected, int depth)
    {
        var value = JsonText.Read(text, default)!;
        Assert.Equal((expected, expected.Length, depth), (JsonText.Write(value), JsonText.Length(value), JsonText.Depth(value)));
    }

    /// <summary>
    ///     Validates that a text that is not one JSON value has none, and that one that nests too deep is refused at the
    ///     place that the caller names.
    /// </summary>
    [Fact]
    public void JsonText_Read_OtherText_IsNull()
    {
        Assert.All(
            ["", " ", "x", "nullx", "1.2.3", "5.x", "[1", "[1] 2", "{a: 1}", "{\"a\": 1 // x}", "[1 // x\n]", "\"a\nb\"", "\"a\" // x\n"],
            text => Assert.Null(JsonText.Read(text, default)));

        var error = Assert.Throws<PlantUmlException>(() => JsonText.Read(new string('[', 33), new PlantUmlLocation(3, 4)));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 3, 4), (error.Code, error.Line, error.Column));
    }

    /// <summary>
    ///     Validates the members and the items: the last one of two equal keys, and nothing for what is not there.
    /// </summary>
    [Fact]
    public void JsonText_MemberAndItem_AreNullWhenTheyAreNotThere()
    {
        var o = JsonText.Read("{\"a\": 1, \"b\": null, \"a\": 2}", default)!;
        var a = JsonText.Read("[1, null]", default)!;

        Assert.Equal("2", JsonText.Write(JsonText.Member(o, "a")!));
        Assert.Equal("null", JsonText.Write(JsonText.Member(o, "b")!));
        Assert.Equal("null", JsonText.Write(JsonText.Item(a, 1)!));
        Assert.All(
            [JsonText.Member(o, "A"), JsonText.Member(a, "a"), JsonText.Item(a, 2), JsonText.Item(a, -1), JsonText.Item(o, 0)],
            Assert.Null);
    }

    /// <summary>
    ///     Validates that a list and an object do not change with the list that they were made from.
    /// </summary>
    [Fact]
    public void JsonValue_ListThatChangesLater_ChangesNothing()
    {
        var items = new List<JsonValue>();
        var array = new JsonArray(items);
        items.Add(array);
        var members = new List<(JsonScalar, JsonValue)>();
        var o = new JsonObject(members);
        members.Add((new JsonScalar("a", true, default), o));

        Assert.Equal(("[]", "{}"), (JsonText.Write(array), JsonText.Write(o)));
    }

    /// <summary>
    ///     Validates that a value that is not written in the text of the diagram has no place in it.
    /// </summary>
    [Fact]
    public void JsonText_Read_Values_HaveNoPlace()
    {
        var o = Assert.IsType<JsonObject>(JsonText.Read("{\"a\": 1, \"b\": true}", default));
        Assert.All(o.Members, m => Assert.Equal((default, default), (m.Key.Location, ((JsonScalar)m.Value).Location)));
    }

    /// <summary>
    ///     Validates that a text which starts as a number and is none, such as a date, is found without an exception, whose
    ///     time a loop would need again and again, and that only a text which starts as JSON is charged for one.
    /// </summary>
    [Fact]
    public void JsonText_Read_NoNumber_ThrowsNoException()
    {
        var thrown = 0;
        var thread = Environment.CurrentManagedThreadId;
        AppDomain.CurrentDomain.FirstChanceException += Count;
        try
        {
            Assert.All(["5.x", "1.2.3", "2026-12-28", "-", "--", "01", "1.", ".5", "1e", "1 2", "5\u00a0", "\u0661", "abc", ""], text => Assert.Null(JsonText.Read(text, default)));
            Assert.All([" 5\t", "-0", "-12.50", "1e5", "0.1E-7\r\n"], text => Assert.Equal((text.Trim(), false), Assert.IsType<JsonScalar>(JsonText.Read(text, default)) is var n ? (n.Text, n.IsString) : default));
            Assert.Equal(0, thrown);
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Count;
        }

        Assert.Null(JsonText.Read(" [x", default));
        Assert.Equal((10, 80), (JsonText.UnitsOf("2026-12-28"), JsonText.UnitsOf(" [ 1, 2 ]x")));
        Assert.Equal((0, 1_200), (JsonText.UnitsOfNoValue("2026-12-28"), JsonText.UnitsOfNoValue(" [ 1, 2 ]x")));

        void Count(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e) => thrown += Environment.CurrentManagedThreadId == thread ? 1 : 0;
    }

    /// <summary>
    ///     Validates that in a line, too, a full stop before a bracket is refused, and that other full stops are text.
    /// </summary>
    [Fact]
    public void JsonText_Follow_FullStop_EndsThePath()
    {
        var value = JsonText.Read("{\"a\": {\"b\": \"x\"}}", default)!;
        foreach (var (text, end) in new[] { ("$o.a. Then", 4), ("$o.a...", 4), ("$o.a..b", 4), ("$o.", 2) })
        {
            var index = 2;
            JsonText.Follow(value, Statement(text), 0, ref index, s => s.Text);
            Assert.Equal(end, index);
        }

        var start = 2;
        var error = Assert.Throws<PlantUmlException>(() => JsonText.Follow(value, Statement("$o.a.[b]"), 0, ref start, s => s.Text));
        Assert.Equal((1, 5), (error.Line, error.Column));

        static SourceStatement Statement(string text) => new(text, [.. Enumerable.Range(0, text.Length + 1)], new SourceLines(text));
    }

    /// <summary>
    ///     Validates that a value that holds itself twice, thirty times over, is refused without being written.
    /// </summary>
    [Fact]
    public void JsonText_ValueInItself_IsRefusedAtTheLimit()
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        JsonValue value = new JsonScalar("1", false, default);
        for (var i = 0; i < 30; i++)
        {
            value = new JsonObject([(new JsonScalar("a", true, default), value), (new JsonScalar("b", true, default), value)]);
        }

        var error = Assert.Throws<PlantUmlException>(() => PreprocessorValue.Of(value));

        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, error.Code);
        Assert.Equal(30, JsonText.Depth(value));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 10_000_000);
    }
}
