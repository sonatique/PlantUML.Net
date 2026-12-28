using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Tests of the built-in functions of the preprocessor. The expected values are those that PlantUML 1.2026.10 gives
///     for the same call, but where a test says that it differs.
/// </summary>
public class BuiltInFunctionsTests
{
    /// <summary>The variables of the tests.</summary>
    private static readonly Dictionary<string, PreprocessorValue> Variables = new()
    {
        ["$o"] = PreprocessorValue.Of(JsonText.Read("""{"a": 1, "b": {"x": 1, "y": [1]}, "a": 2, "t": true}""", default)!),
        ["$q"] = PreprocessorValue.Of(JsonText.Read("""{"b": {"y": 5}, "c": 7}""", default)!),
        ["$l"] = PreprocessorValue.Of(JsonText.Read("""[1, "a", {"k": 1, "m": 2}]""", default)!),
    };

    /// <summary>
    ///     Validates the result of a call.
    /// </summary>
    /// <param name="call">The call, as an expression.</param>
    /// <param name="expected">The text of its value.</param>
    [Theory]
    // True and false
    [InlineData("%true()", "1")]
    [InlineData("%false()", "0")]
    [InlineData("%not(1)", "0")]
    [InlineData("%not(\"0\")", "0")]
    [InlineData("%not(\"\")", "1")]
    [InlineData("%and(1, 1, 0)", "0")]
    [InlineData("%and(\"a\", \"0\")", "1")]
    [InlineData("%or(0, 0, 1)", "1")]
    [InlineData("%or(0, \"\")", "0")]
    [InlineData("%xor(1, 0, 0)", "1")]
    [InlineData("%xor(1, 1, 1)", "0")]
    [InlineData("%nand(1, 1)", "0")]
    [InlineData("%nand(1, 0)", "1")]
    [InlineData("%nor(0, 0)", "1")]
    [InlineData("%nor(0, 1)", "0")]
    [InlineData("%nxor(1, 0)", "0")]
    [InlineData("%nxor(0, 0)", "1")]
    [InlineData("%nxor(1, 1, 1)", "1")]
    [InlineData("%boolval(\"TRUE\")", "1")]
    [InlineData("%boolval(1)", "1")]
    [InlineData("%boolval(\"0\")", "0")]
    [InlineData("%boolval(\"False\")", "0")]
    // Numbers
    [InlineData("%intval(\"12\") + 1", "13")]
    [InlineData("%intval(\"+5\")", "5")]
    [InlineData("%intval(\"-2147483648\") - 1", "2147483647")]
    [InlineData("%intval(\"\uff15\u0663\")", "53")]
    [InlineData("%string(12) + 1", "121")]
    [InlineData("%mod(7, 3)", "1")]
    [InlineData("%mod(-7, 3)", "-1")]
    [InlineData("%mod(\"7\", 3)", "0")]
    [InlineData("%dec2hex(255)", "ff")]
    [InlineData("%dec2hex(\"z\")", "0")]
    [InlineData("%dec2hex(-1)", "ffffffff")]
    [InlineData("%hex2dec(\"fF\") + 1", "256")]
    [InlineData("%hex2dec(\"-ff\")", "-255")]
    [InlineData("%hex2dec(\"0x1f\")", "0")]
    [InlineData("%hex2dec(\"80000000\")", "0")]
    [InlineData("%hex2dec(\"\")", "0")]
    // Texts, in UTF-16 units
    [InlineData("%strlen(\"abc\")", "3")]
    [InlineData("%strlen(\"a\\nb\")", "4")]
    [InlineData("%strlen(\"\U0001F600\")", "2")]
    [InlineData("%strlen(12)", "2")]
    [InlineData("%substr(\"hello\", 1, 2)", "el")]
    [InlineData("%substr(\"hello\", 1)", "ello")]
    [InlineData("%substr(\"hello\", 1, 99)", "ello")]
    [InlineData("%substr(\"hello\", 5)", "")]
    [InlineData("%substr(\"hello\", 9, -1)", "")]
    [InlineData("%substr(\"hello\", \"1\")", "hello")]
    [InlineData("%strpos(\"hello\", \"l\")", "2")]
    [InlineData("%strpos(\"hello\", \"L\")", "-1")]
    [InlineData("%strpos(\"hello\", \"\")", "0")]
    [InlineData("%upper(\"a\u00e9i\")", "A\u00c9I")]
    [InlineData("%upper(\"stra\u00dfe \u0131\")", "STRASSE I")]
    [InlineData("%lower(\"A\u00c9I\")", "a\u00e9i")]
    [InlineData("%lower(\"\u0130\")", "i\u0307")]
    [InlineData("%lower(\"\u039f\u03a3 \u03a3\u0391 \u03a3\")", "\u03bf\u03c2 \u03c3\u03b1 \u03c3")]
    [InlineData("%splitstr(\"a-b--c\", \"-\")", "[\"a\",\"b\",\"c\"]")]
    [InlineData("%splitstr(\"-a-b,c\", \",-\")", "[\"a\",\"b\",\"c\"]")]
    [InlineData("%splitstr(\"a b\", \"\")", "[\"a b\"]")]
    [InlineData("%splitstr(\"\", \"-\")", "[]")]
    [InlineData("%splitstr(\"a\U0001F600b\U0001F601\", \"\U0001F600\")", "[\"a\",\"b\U0001F601\"]")]
    [InlineData("%chr(65)", "A")]
    [InlineData("%chr(128512)", "\U0001F600")]
    [InlineData("%chr(0)", "\0")]
    [InlineData("%chr(\"65\")", "\0")]
    [InlineData("%strlen(%chr(55357))", "1")]
    [InlineData("%ord(\"AB\")", "65")]
    [InlineData("%ord(\"\U0001F600\")", "128512")]
    [InlineData("%ord(%chr(55357))", "55357")]
    [InlineData("%ord(\"\")", "0")]
    [InlineData("%dollar() + \"com\"", "$com")]
    [InlineData("%percent() + \"true()\"", "%true()")]
    // Texts cut by a regular expression: empty pieces at the end are left out
    [InlineData("%splitstr_regex(\"a1b22c\", \"[0-9]+\")", "[\"a\",\"b\",\"c\"]")]
    [InlineData("%splitstr_regex(\"1a11\", \"[0-9]\")", "[\"\",\"a\"]")]
    [InlineData("%splitstr_regex(\",,\", \",\")", "[]")]
    [InlineData("%splitstr_regex(\"\", \",\")", "[\"\"]")]
    [InlineData("%splitstr_regex(\"a\U0001F600b\", \"\")", "[\"a\",\"\U0001F600\",\"b\"]")]
    [InlineData("%splitstr_regex(\"a\U0001F600b\", \"\\W\")", "[\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"a\U0001F600b\", \"[^a-z]\")", "[\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"a\U0001F600\U0001F600b\", \"\U0001F600+\")", "[\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"a\U0001F600b\U0001F60Ec\U0001F64Fd\", \"[\U0001F600-\U0001F60E]\")", "[\"a\",\"b\",\"c\U0001F64Fd\"]")]
    [InlineData("%splitstr_regex(\"aB1C2\", \"\\P{L}+\")", "[\"aB\",\"C\"]")]
    [InlineData("%splitstr_regex(\"aB1C2\", \"[^\\p{Lu}]\")", "[\"\",\"B\",\"C\"]")]
    [InlineData("%splitstr_regex(\"snake_case-Kebab Other\", \"[\\s-_]+\")", "[\"snake\",\"case\",\"Kebab\",\"Other\"]")]
    [InlineData("%splitstr_regex(\"Order 66 - Knight\", \"[\\s-:]+\")", "[\"Order\",\"66\",\"Knight\"]")]
    [InlineData("%splitstr_regex(\"a1-_B\", \"[\\d-_]+\")", "[\"a\",\"B\"]")]
    [InlineData("%splitstr_regex(\"a-b.c d\", \"[\\w-.]+\")", "[\"\",\" \"]")]
    [InlineData("%splitstr_regex(\"truck and book\", \"(?i)\\W+and\\W+\")", "[\"truck\",\"book\"]")]
    [InlineData("%splitstr_regex(\"make tea\", \"(?i)\\W+\")", "[\"make\",\"tea\"]")]
    [InlineData("%splitstr_regex(\"a\u00c9b\", \"(?i)\u00e9\")", "[\"a\u00c9b\"]")]
    [InlineData("%splitstr_regex(\"aBc\", \"(?i)\\p{Lu}\")", "[\"a\",\"c\"]")]
    [InlineData("%splitstr_regex(\"aBC aBc\", \"(a(?i)b)c\")", "[\"aBC \"]")]
    [InlineData("%splitstr_regex(\"Team A,B,C\", \"\\s?,\\s?\")", "[\"Team A\",\"B\",\"C\"]")]
    [InlineData("%splitstr_regex(\"a,b  c\", \",?\\s\")", "[\"a,b\",\"\",\"c\"]")]
    [InlineData("%splitstr_regex(\"a 2026-12-27 10:30 b\", \"\\d{4}-\\d{2}-\\d{2} \\d{2}:\\d{2}\")", "[\"a \",\" b\"]")]
    [InlineData("%splitstr_regex(\"at 10.0.0.255, x\", \"\\d{1,3}\\.\\d{1,3}\\.\\d{1,3}\\.\\d{1,3}\")", "[\"at \",\", x\"]")]
    [InlineData("%splitstr_regex(\"1 ab_9 2\", \"[A-Za-z_][A-Za-z0-9_]{0,63}\")", "[\"1 \",\" 2\"]")]
    [InlineData("%splitstr_regex(\"a , b;c |d\", \"\\s*[,;|]\\s*\")", "[\"a\",\"b\",\"c\",\"d\"]")]
    [InlineData("%splitstr_regex(\"a-b.c?d@e\", \"[\\--?]\")", "[\"a\",\"b\",\"c\",\"d@e\"]")]
    [InlineData("%splitstr_regex(\"xaabby\", \"a.*?b\")", "[\"x\",\"by\"]")]
    [InlineData("%splitstr_regex(\"aab\", \"^a\")", "[\"\",\"ab\"]")]
    [InlineData("%splitstr_regex(\"abab\", \"b$\")", "[\"aba\"]")]
    [InlineData("%splitstr_regex(\"a foo foob\", \"\\bfoo\\b\")", "[\"a \",\" foob\"]")]
    [InlineData("%splitstr_regex(\"abc\", \"\\B\")", "[\"a\",\"b\",\"c\"]")]
    [InlineData("%splitstr_regex(\"aaab\", \"(|a){3}\")", "[\"a\",\"a\",\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"aab\", \"(a|){2}b\")", "[]")]
    [InlineData("%splitstr_regex(\"bab\", \"a{1}?\")", "[\"b\",\"b\"]")]
    [InlineData("%splitstr_regex(\"a\", \"(a?)*a\")", "[]")]
    [InlineData("%splitstr_regex(\"a\", \"($)+\")", "[\"a\"]")]
    [InlineData("%splitstr_regex(\"a\", \"a??\")", "[\"a\"]")]
    [InlineData("%splitstr_regex(\"aba\", \"(\\b(a|)){2}\")", "[\"aba\"]")]
    [InlineData("%splitstr_regex(\"b\", \"(.((a?))??){2,}\")", "[\"b\"]")]
    [InlineData("%splitstr_regex(\"ab\", \"(a*)+\")", "[\"\",\"\",\"b\"]")]
    [InlineData("%splitstr_regex(\"aab\", \"(a??(\\B|b))*\")", "[\"\",\"\",\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"bab\", \"|a\")", "[\"b\",\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"x]a\", \"[^]a]\")", "[\"\",\"]a\"]")]
    [InlineData("%splitstr_regex(\"xa]b}y\", \"a]b}\")", "[\"x\",\"y\"]")]
    [InlineData("%splitstr_regex(\"1a2\", \"\\pL\")", "[\"1\",\"2\"]")]
    [InlineData("%splitstr_regex(\"a😀b\", \"\\p{So}\")", "[\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"baac\", \"a*\")", "[\"b\",\"\",\"c\"]")]
    [InlineData("%splitstr_regex(\"a1b\", \"(1)\")", "[\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"a.b\", \"\\.\")", "[\"a\",\"b\"]")]
    [InlineData("%splitstr_regex(\"a and b And c\", \"(?i) and \")", "[\"a\",\"b\",\"c\"]")]
    [InlineData("%splitstr_regex(\"a--b-c---d\", \"-{2,}\")", "[\"a\",\"b-c\",\"d\"]")]
    [InlineData("%splitstr_regex(\"a]b.c\", \"[].]\")", "[\"a\",\"b\",\"c\"]")]
    // The short forms know ASCII only, as in Java
    [InlineData("%splitstr_regex(\"a\u0663b1c\", \"\\d\")", "[\"a\u0663b\",\"c\"]")]
    [InlineData("%splitstr_regex(\"a\u00a0b \tc\", \"\\s+\")", "[\"a\u00a0b\",\"c\"]")]
    [InlineData("%splitstr_regex(\"a\u00e9b_c\", \"[\\W_]\")", "[\"a\",\"b\",\"c\"]")]
    // JSON values: %json_set and %json_merge replace the last one of equal keys, %json_remove takes it out
    [InlineData("%size($o)", "4")]
    [InlineData("%size($l)", "3")]
    [InlineData("%size(\"abc\")", "3")]
    [InlineData("%size(12)", "0")]
    [InlineData("%size($l[0])", "0")]
    [InlineData("%str2json('{\"a\": [1, 2]}')", "{\"a\":[1,2]}")]
    [InlineData("%str2json('\"x\"')", "x")]
    [InlineData("%str2json(\"{a}\")", "")]
    [InlineData("%get_json_keys($o)", "[\"a\",\"b\",\"a\",\"t\"]")]
    [InlineData("%get_json_keys($l)", "[\"k\",\"m\"]")]
    [InlineData("%get_json_keys(%str2json(\"[1]\"))", "[]")]
    [InlineData("%get_json_type($o)", "object")]
    [InlineData("%get_json_type($l)", "array")]
    [InlineData("%get_json_type($l[1])", "string")]
    [InlineData("%get_json_type(\"5\")", "string")]
    [InlineData("%get_json_type(5)", "number")]
    [InlineData("%get_json_type($o.a)", "number")]
    [InlineData("%get_json_type(%str2json(\"true\"))", "boolean")]
    [InlineData("%get_json_type(%str2json(\"null\"))", "json")]
    [InlineData("%json_key_exists($o, \"a\")", "1")]
    [InlineData("%json_key_exists($o, \"x\")", "0")]
    [InlineData("%json_key_exists($l, \"k\")", "0")]
    [InlineData("%json_key_exists(\"a\", \"a\")", "0")]
    [InlineData("%json_key_exists(%str2json('{\"1\": 2}'), 1)", "0")]
    [InlineData("%json_add($q, \"z\", \"1\")", "{\"b\":{\"y\":5},\"c\":7,\"z\":\"1\"}")]
    [InlineData("%json_add($q, \"c\", $l[0])", "{\"b\":{\"y\":5},\"c\":7,\"c\":1}")]
    [InlineData("%json_add($l, \"x\")", "[1,\"a\",{\"k\":1,\"m\":2},\"x\"]")]
    [InlineData("%json_add($l[0], \"x\")", "1")]
    [InlineData("%json_set($o, \"a\", 9)", "{\"a\":1,\"b\":{\"x\":1,\"y\":[1]},\"a\":9,\"t\":true}")]
    [InlineData("%json_set($q, \"z\", 1)", "{\"b\":{\"y\":5},\"c\":7,\"z\":1}")]
    [InlineData("%json_set($o, $q)", "{\"a\":1,\"b\":{\"x\":1,\"y\":5},\"a\":2,\"t\":true,\"c\":7}")]
    [InlineData("%json_set($q, 5)", "{\"b\":{\"y\":5},\"c\":7}")]
    [InlineData("%json_set($l, 1, $q)", "[1,{\"b\":{\"y\":5},\"c\":7},{\"k\":1,\"m\":2}]")]
    [InlineData("%json_set($l, 3, 0)", "[1,\"a\",{\"k\":1,\"m\":2}]")]
    [InlineData("%json_set($l, \"1\", 0)", "[1,\"a\",{\"k\":1,\"m\":2}]")]
    [InlineData("%json_remove($o, \"a\")", "{\"a\":1,\"b\":{\"x\":1,\"y\":[1]},\"t\":true}")]
    [InlineData("%json_remove($q, \"z\")", "{\"b\":{\"y\":5},\"c\":7}")]
    [InlineData("%json_remove($l, 0)", "[\"a\",{\"k\":1,\"m\":2}]")]
    [InlineData("%json_remove($l, -1)", "[1,\"a\",{\"k\":1,\"m\":2}]")]
    [InlineData("%json_merge($o, $q)", "{\"a\":1,\"b\":{\"y\":5},\"a\":2,\"t\":true,\"c\":7}")]
    [InlineData("%json_merge($l, $l[2])", "[1,\"a\",{\"k\":1,\"m\":2}]")]
    [InlineData("%json_merge(%splitstr(\"a,b\", \",\"), %splitstr(\"c\", \",\"))", "[\"a\",\"b\",\"c\"]")]
    // Colors
    [InlineData("%darken(\"red\", 20)", "#CC0000")]
    [InlineData("%darken(\"red\", -20)", "#FF3333")]
    [InlineData("%darken(\"red\", 200)", "#000000")]
    [InlineData("%darken(\"red\", \"20\")", "#FF0000")]
    [InlineData("%darken(\"#abc\", 10)", "#93A8BE")]
    [InlineData("%darken(\"#8\", 10)", "#7A7A7A")]
    [InlineData("%darken(\"#12345678\", 10)", "#102F4D")]
    [InlineData("%darken(\"transparent\", 10)", "#000000")]
    [InlineData("%lighten(\"red\", 20)", "#FF3333")]
    [InlineData("%lighten(\"black\", 50)", "#000000")]
    [InlineData("%lighten(\"white\", 2147483647)", "#FFFFFF")]
    [InlineData("%is_dark(\"black\")", "1")]
    [InlineData("%is_dark(\"#7F7F7F\")", "1")]
    [InlineData("%is_dark(\"#808080\")", "0")]
    [InlineData("%is_light(\"black\")", "0")]
    [InlineData("%is_light(\"LightBlue\")", "1")]
    [InlineData("%reverse_color(\"#123456\")", "#EDCBA9")]
    [InlineData("%reverse_color(\"transparent\")", "#FFFFFF")]
    [InlineData("%hsl_color(120, 50, 50)", "#40BF40")]
    [InlineData("%hsl_color(-20, 100, 50)", "#FF0055")]
    [InlineData("%hsl_color(-120, 100, 65)", "#4C4DFF")]
    [InlineData("%hsl_color(-359, 40, 60)", "#C27200")]
    [InlineData("%hsl_color(400, 101, 50)", "#FFAA00")]
    [InlineData("%hsl_color(2147483647, 50, 50)", "#40BF51")]
    [InlineData("%hsl_color(10, 50, 101)", "#FFFFFF")]
    [InlineData("%hsl_color(0, 100, 50, 50)", "#80ff0000")]
    [InlineData("%hsl_color(0, 100, 50, 0)", "transparent")]
    [InlineData("%hsl_color(0, 100, 50, 101)", "#FF0000")]
    // Marks of the text layout, and signs
    [InlineData("%newline()", "\uE100")]
    [InlineData("%n()", "\uE100")]
    [InlineData("%left_align()", "\uE101")]
    [InlineData("%right_align()", "\uE102")]
    [InlineData("%breakline()", "\uE103")]
    [InlineData("%backslash()", "\uE110")]
    [InlineData("%tab()", "\uE111")]
    [InlineData("%strlen(%newline())", "1")]
    // The program
    [InlineData("%feature(\"style\")", "1")]
    [InlineData("%feature(\"THEME\")", "1")]
    [InlineData("%feature(\"link\")", "0")]
    [InlineData("%version()", "1.2026.10")]
    public void BuiltInFunctions_Call_GivesTheTextOfPlantUml(string call, string expected) =>
        Assert.Equal(expected, Call(call).ToString());

    /// <summary>
    ///     Validates that an argument that a function cannot use is refused at the call, with a hint.
    /// </summary>
    /// <param name="call">The call, as an expression.</param>
    /// <param name="word">A part of the reason.</param>
    [Theory]
    [InlineData("%mod(1, 0)", "division by zero")]
    [InlineData("%mod(1, \"3\")", "division by zero")]
    [InlineData("%intval(\"1.5\")", "'1.5' is not a whole number")]
    [InlineData("%intval(\" 5\")", "' 5' is not a whole number")]
    [InlineData("%intval(\"5\0\")", "is not a whole number")]
    [InlineData("%intval(\"\")", "'' is not a whole number")]
    [InlineData("%intval(\"-\")", "'-' is not a whole number")]
    [InlineData("%intval(\"2147483648\")", "'2147483648' is not a whole number")]
    [InlineData("%boolval(\"yes\")", "'yes' is neither true nor false")]
    [InlineData("%boolval(5)", "'5' is neither true nor false")]
    // Texts
    [InlineData("%substr(\"a\", -1)", "the start is -1")]
    [InlineData("%substr(\"abc\", 1, -1)", "the length is -1")]
    [InlineData("%chr(1114112)", "1114112 is no character")]
    [InlineData("%chr(-1)", "-1 is no character")]
    [InlineData("%splitstr_regex(\"a\", \"(\")", "character 1 of the regular expression '(': '(' is not closed")]
    [InlineData("%splitstr_regex(\"a\", \"a)\")", "character 2 of the regular expression 'a)': ')' closes nothing")]
    [InlineData("%splitstr_regex(\"a\", \"[a\")", "'[' is not closed")]
    [InlineData("%splitstr_regex(\"a\", \"a(?=[A-Z])\")", "character 2 of the regular expression 'a(?=[A-Z])': '(?=' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"(?s).\")", "'(?s' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"(?<n>a)\")", "'(?<' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"(a)\\1\")", "'\\1' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"\\c[|(.*a.{10}){9}c\")", "character 1 of the regular expression '\\c[|(.*a.{10}){9}c': '\\c' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"\\0101\")", "'\\0' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"[\\b]\")", "character 2 of the regular expression '[\\b]': '\\b' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"a\\\")", "'\\' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"[a-z&&[^b]]\")", "character 5 of the regular expression '[a-z&&[^b]]': '&&' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"[a[b]]\")", "'[' inside [ ] is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"\\p{Punct}\")", "'\\p{Punct}' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"\\p{L\")", "'\\p' is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"\\ud83d\")", "'\\u' needs 4 hexadecimal digits")]
    [InlineData("%splitstr_regex(\"a\", \"[ -\\w]\")", "the range")]
    [InlineData("%splitstr_regex(\"a\", \"[+-\\d]\")", "the range")]
    [InlineData("%splitstr_regex(\"a\", \"[z-a]\")", "the range")]
    [InlineData("%splitstr_regex(\"a\", \"a{\")", "'{' is no count")]
    [InlineData("%splitstr_regex(\"a\", \"a{2,1}\")", "'{' is no count")]
    [InlineData("%splitstr_regex(\"a\", \"*a\")", "'*' has nothing to repeat")]
    [InlineData("%splitstr_regex(\"a\", \"a**\")", "'*' has nothing to repeat")]
    [InlineData("%splitstr_regex(\"a\", \"a++\")", "'+' after a repetition is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"a{1}+\")", "'+' after a repetition is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"a{2}{3}\")", "'{' after a repetition is not supported")]
    [InlineData("%splitstr_regex(\"a\", \"(a{200}){200}\")", "the regular expression '(a{200}){200}' is too large")]
    [InlineData("%splitstr_regex(\"a\", \"(((((((((((((((((((((((((((((((((a)))))))))))))))))))))))))))))))))\")", "too deep")]
    // JSON values
    [InlineData("%json_add(\"a\", \"b\")", "'%json_add' needs a JSON value")]
    [InlineData("%json_add($q, \"b\")", "'%json_add' needs a key and a value")]
    [InlineData("%json_set(5, 1, 2)", "'%json_set' needs a JSON value")]
    [InlineData("%json_set($l, 1)", "'%json_set' needs the number of an item and a value")]
    [InlineData("%json_remove(\"a\", 1)", "'%json_remove' needs a JSON value")]
    [InlineData("%json_merge($q, \"b\")", "'%json_merge' needs a JSON value")]
    [InlineData("%json_merge($q, $l[0])", "'%json_merge' needs two objects or two lists")]
    [InlineData("%get_json_keys(\"a\")", "'%get_json_keys' needs a JSON value")]
    [InlineData("%get_json_keys($l[0])", "'%get_json_keys' needs an object or a list")]
    // Colors
    [InlineData("%darken(\"nocolor\", 1)", "'nocolor' is no color")]
    [InlineData("%is_dark(\"\")", "'' is no color")]
    [InlineData("%is_light(\" red\")", "' red' is no color")]
    [InlineData("%reverse_color(\"#red/blue\")", "'#red/blue' is no color")]
    // The number of arguments
    [InlineData("%true(1)", "'%true' takes no argument, and not 1")]
    [InlineData("%not()", "'%not' takes 1 argument, and not 0")]
    [InlineData("%and(1)", "'%and' takes at least 2 arguments, and not 1")]
    [InlineData("%not(1, x=1)", "'%not' takes no argument with a name")]
    public void BuiltInFunctions_Call_BadArgument_IsRefused(string call, string word)
    {
        var error = Assert.Throws<PlantUmlException>(() => Call("1 + " + call));

        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 1, 5), (error.Code, error.Line, error.Column));
        Assert.Contains(word, error.Message, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(error.Hint));
    }

    /// <summary>
    ///     Validates the names, and that 16 of them are refused with their own reason.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_Names_AreThoseOfPlantUml()
    {
        const string Answered = "%and %backslash %boolval %breakline %call_user_func %chr %darken %dec2hex %dollar %eval %false %feature " +
            "%function_exists %get_json_keys %get_json_type %get_variable_value %hex2dec %hsl_color %intval %invoke_procedure %is_dark " +
            "%is_light %json_add %json_key_exists %json_merge %json_remove %json_set %left_align %lighten %lower %mod %n %nand %newline " +
            "%nor %not %nxor %or %ord %percent %retrieve_procedure %reverse_color %right_align %set_variable_value %size %splitstr " +
            "%splitstr_regex %str2json %string %strlen %strpos %substr %tab %true %upper %variable_exists %version %xor";
        var refused = new Dictionary<string, string>
        {
            ["%getenv(\"HOME\")"] = "the computer", ["%dirpath()"] = "no file", ["%filename()"] = "no file", ["%filename_no_extension()"] = "no file",
            ["%filedate()"] = "no file", ["%file_exists(\"a\")"] = "opens no file", ["%load_json(\"a\")"] = "opens no file", ["%date()"] = "the time",
            ["%now()"] = "the time", ["%random()"] = "chance", ["%xargs(\"a\")"] = "@startuml", ["%reverse_hsluv_color(\"red\")"] = "HSLuv",
            ["%get_all_theme()"] = "not supported yet", ["%get_current_theme()"] = "not supported yet", ["%get_all_stdlib()"] = "not supported yet",
            ["%get_stdlib()"] = "not supported yet",
        };

        var names = Answered.Split(' ').Concat(refused.Keys.Select(call => call[..call.IndexOf('(')])).ToList();
        Assert.Equal(74, names.Distinct().Count());
        Assert.All(names, name => Assert.True(BuiltInFunctions.IsKnown(name), name));
        Assert.All(["%TRUE", "true", "%", "%foo", "%fals"], name => Assert.False(BuiltInFunctions.IsKnown(name), name));
        Assert.All(refused, call =>
        {
            var error = Assert.Throws<PlantUmlException>(() => Call("1 + " + call.Key));
            Assert.Equal((PlantUmlDiagnosticCodes.PreprocessorUnsupported, 1, 5), (error.Code, error.Line, error.Column));
            Assert.Contains(call.Value, error.Message, StringComparison.Ordinal);
            Assert.False(string.IsNullOrEmpty(error.Hint));
        });
    }

    /// <summary>
    ///     Validates which numbers of arguments a function takes.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_Takes_KnowsTheNumberOfArguments() => Assert.Equal(
        (false, true, true, false, false),
        (BuiltInFunctions.Takes("%substr", 1), BuiltInFunctions.Takes("%substr", 2), BuiltInFunctions.Takes("%and", 100), BuiltInFunctions.Takes("%true", 1), BuiltInFunctions.Takes("%foo", 0)));

    /// <summary>
    ///     Validates that the rest of the smallest number by -1 is 0. In C# it is an error.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_Call_SmallestNumber_ByMinusOne() => Assert.Equal(0, Call("%mod(-2147483648, -1)").Number);

    /// <summary>
    ///     Validates that a change gives a new value and leaves the old one, which another variable may hold.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_JsonFunctions_LeaveTheirArgument()
    {
        var before = Variables["$o"].ToString();
        foreach (var call in new[] { "%json_add($o, \"z\", 1)", "%json_set($o, \"a\", 9)", "%json_set($o, $q)", "%json_remove($o, \"a\")", "%json_merge($o, $q)" })
        {
            Assert.NotEqual(before, Call(call).ToString());
            Assert.Equal(before, Variables["$o"].ToString());
        }
    }

    /// <summary>
    ///     Validates that a merge that copies a large object for each of many equal keys charges its work.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_JsonSet_ManyEqualKeys_ChargesEachCopy()
    {
        static PreprocessorValue Json(string text) => PreprocessorValue.Of(JsonText.Read(text, default)!);
        var large = Json("{\"a\": {" + string.Join(",", Enumerable.Range(0, 4_000).Select(i => $"\"k{i}\": 1")) + "}}");
        var equal = Json("{" + string.Join(",", Enumerable.Repeat("\"a\": {}", 4_000)) + "}");
        var units = 0L;

        BuiltInFunctions.Call("%json_set", new CallArguments([large, equal], new Dictionary<string, PreprocessorValue>()), new PlantUmlLocation(1, 1), u => units += u);

        Assert.InRange(units, 4_000L * 4_000, long.MaxValue);
    }

    /// <summary>
    ///     Validates that a list that is copied is charged for its items too: 5,000 short ones have few characters.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_JsonAdd_LongList_ChargesItsItems()
    {
        var list = PreprocessorValue.Of(JsonText.Read($"[{string.Join(',', Enumerable.Repeat('1', 5_000))}]", default)!);
        var units = 0L;
        BuiltInFunctions.Call("%json_add", new CallArguments([list, PreprocessorValue.Of(1)], new Dictionary<string, PreprocessorValue>()), new PlantUmlLocation(1, 1), u => units += u);
        Assert.InRange(units - (2 * (list.Length / 4)), 5_001, 6_000);
    }

    /// <summary>
    ///     Validates that a function charges for the characters that it looks at, for those of a long match, and for the
    ///     counts of a pattern, and that one that needs only a length does not: a loop over a text calls it each time.
    /// </summary>
    /// <param name="name">The function.</param>
    /// <param name="second">The second argument, or null.</param>
    /// <param name="least">The least units.</param>
    /// <param name="most">The most units.</param>
    [Theory]
    [InlineData("%strlen", null, 20, 30)]
    [InlineData("%size", null, 20, 30)]
    [InlineData("%upper", null, 10_000, 100_000)]
    [InlineData("%str2json", null, 40_000, 100_000)]
    [InlineData("%splitstr", "b", 10_000, 100_000)]
    [InlineData("%splitstr_regex", "b", 10_000, 100_000)]
    [InlineData("%splitstr_regex", "a+", 40_000, 400_000)]
    [InlineData("%splitstr_regex", "b{9000}", 69_000, 100_000)]
    [InlineData("%splitstr_regex", "(a|b)+c", 900_000, 1_000_000)]
    [InlineData("%splitstr_regex", "(a?a?a?)+b", 2_000_000, 4_000_000)]
    public void BuiltInFunctions_Call_ChargesItsWork(string name, string? second, long least, long most)
    {
        var text = PreprocessorValue.Of(new string('a', 40_000));
        var units = 0L;

        BuiltInFunctions.Call(
            name,
            new CallArguments(second is null ? [text] : [text, PreprocessorValue.Of(second)], new Dictionary<string, PreprocessorValue>()),
            new PlantUmlLocation(1, 1),
            u => units = units + u <= most ? units + u : throw new InvalidOperationException($"{name} needs more than {most} units"));

        Assert.InRange(units, least, most);
    }

    /// <summary>
    ///     Validates that a part of a JSON list, which has to be written for it, charges the length of the list.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_Substr_OfAList_ChargesItsLength()
    {
        var units = 0L;
        BuiltInFunctions.Call("%substr", new CallArguments([Variables["$l"], PreprocessorValue.Of(0), PreprocessorValue.Of(1)], new Dictionary<string, PreprocessorValue>()), new PlantUmlLocation(1, 1), u => units += u);
        Assert.InRange(units, Variables["$l"].Length / 4, 100);
    }

    /// <summary>
    ///     Validates the end of a text for a pattern: a last line end of two characters is one.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="pattern">The regular expression.</param>
    /// <param name="pieces">The pieces of Java.</param>
    [Theory]
    [InlineData("a\r\n", "\\Z", new[] { "a", "\r\n" })]
    [InlineData("\r\n", "$", new[] { "\r\n" })]
    public void BuiltInFunctions_SplitByRegex_LastLineEnd_IsOne(string text, string pattern, string[] pieces) =>
        Assert.Equal(pieces, new SplitPattern(pattern, _ => { }).Split(text));

    /// <summary>
    ///     Validates that a repetition does not try again what failed before: the work grows with the text, and neither
    ///     with its square nor by doubling with each letter.
    /// </summary>
    /// <param name="text">The text, which the pattern does not fit.</param>
    /// <param name="pattern">The regular expression.</param>
    /// <param name="times">How often the text is repeated.</param>
    [Theory]
    [InlineData("Alice sends the order to Robert and Carol", "([A-Za-z]+ ?)+\\.", 1)]
    [InlineData("a_name_that_is_long_enough_to_be_a_method", "([a-z]+_?)+\\(", 1)]
    [InlineData("123,456,789,123,456,789,123,456,789,1234", "(\\d+,?)+;", 1)]
    [InlineData("one two three four five six", "(\\s*\\w+\\s*)+:", 1)]
    [InlineData("Alice sends the order to Robert and Carol ", "([A-Za-z]+ ?)+\\.", 1_000)]
    [InlineData("Alice sends the order to Robert and Carol ", ".*:", 1_000)]
    public void BuiltInFunctions_SplitByRegex_Repetition_TriesEachWayOnce(string text, string pattern, int times)
    {
        var units = 0L;
        text = string.Concat(Enumerable.Repeat(text, times));

        Assert.Equal([text], new SplitPattern(pattern, u => units = (units += u) < 50_000_000 ? units : throw new TimeoutException()).Split(text));

        Assert.InRange(units, text.Length, 50 * text.Length);
    }

    /// <summary>
    ///     Validates that a function charges for each piece that it gives.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_SplitByRegex_ManyPieces_ChargesEach()
    {
        var units = 0L;
        BuiltInFunctions.Call("%splitstr_regex", new CallArguments([PreprocessorValue.Of(new string('a', 10_000)), PreprocessorValue.Of(string.Empty)], new Dictionary<string, PreprocessorValue>()), new PlantUmlLocation(1, 1), u => units += u);
        Assert.InRange(units, 200_000, 400_000);
    }

    /// <summary>
    ///     Validates that a pattern of a stranger ends: one that is slow for a program that tries every way, one that
    ///     looks at the rest of the text for each cut, and one that is large or nests deep.
    /// </summary>
    [Fact]
    public void BuiltInFunctions_SplitByRegex_HostilePattern_Ends()
    {
        var letters = new string('a', 40_000);
        foreach (var (text, pattern, code) in new[]
        {
            (letters, "(a+)+$", null),
            (letters + "b", "(a+)+$", null),
            (letters, "([a-z]+|[0-9]+|_)+;", null),
            (letters, "(" + string.Concat(Enumerable.Repeat("b?", 60)) + "a)+c", PlantUmlDiagnosticCodes.LimitExceeded),
            (letters, "a(.*b)?", null),
            (letters, "(.*a.{10}){5}c", PlantUmlDiagnosticCodes.LimitExceeded),
            (letters, ".*a.{10}.*a.{10}c", null),
            (letters, "(" + string.Concat(Enumerable.Repeat("b??", 900)) + "a)*", PlantUmlDiagnosticCodes.LimitExceeded),
            (new string('\u0301', 40_000), "\\B", PlantUmlDiagnosticCodes.LimitExceeded),
            ("a", string.Concat(Enumerable.Repeat("(((((a{1999}))))){0}", 2_400)), PlantUmlDiagnosticCodes.SyntaxError),
            (letters, "(a{1000}){1000}", PlantUmlDiagnosticCodes.SyntaxError),
            (letters, new string('(', 20_000) + "a" + new string(')', 20_000), PlantUmlDiagnosticCodes.SyntaxError),
        })
        {
            var units = 0L;
            var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(_ => BuiltInFunctions.Call(
                "%splitstr_regex",
                new CallArguments([PreprocessorValue.Of(text), PreprocessorValue.Of(pattern)], new Dictionary<string, PreprocessorValue>()),
                new PlantUmlLocation(1, 1),
                u => units = (units += u) < PlantUmlLimits.Default.MaxLayoutWork ? units : throw new PlantUmlException(PlantUmlDiagnosticCodes.LimitExceeded, "too much", new PlantUmlLocation(1, 1))));

            Assert.True(error is null or PlantUmlException, error?.ToString());
            Assert.Equal(code, (error as PlantUmlException)?.Code);
            Assert.InRange(bytes, 0, 40_000_000);
        }
    }

    /// <summary>
    ///     Works out an expression that calls the functions.
    /// </summary>
    /// <param name="text">The expression.</param>
    /// <returns>The value.</returns>
    private static PreprocessorValue Call(string text)
    {
        var index = 0;
        var statement = new SourceStatement(text, [.. Enumerable.Range(0, text.Length + 1)], new SourceLines(text));
        return new ExpressionReader(new ExpressionTestNames(Variables)).Read(statement, ref index);
    }
}
