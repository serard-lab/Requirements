using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;
using RaC.Scaffold.Templates;
using RaC.Templates.CSharp;
using RaC.Templates.PHP;
using RaC.Templates.PowerShell;
using RaC.Templates.Python;
using RaC.Templates.Rust;
using RaC.Templates.TypeScript;

namespace RaC.Scaffold.Tests;

/// <summary>
/// Escaping. A template cannot put a string in a hole of Code.Of: the compiler refuses it, so every value passes
/// through a language.
/// </summary>
[TestClass]
public sealed class LanguageTests
{
    [TestMethod]
    public void CodeTakesLineFeedsOnly() =>
        Assert.AreEqual("a\n{\n  \"x\"\n}", Code.Of($"a\r\n{{\r\n  {TypeScriptLanguage.Instance.Literal("x")}\r\n}}").Text);

    [TestMethod]
    public void EscapedTextKeepsItsLineEnds() =>
        Assert.AreEqual("\"a\\r\\nb\"\n", Code.Of($"{TypeScriptLanguage.Instance.Literal("a\r\nb")}\r\n").Text);

    [TestMethod]
    public void CodeIsJoined() =>
        Assert.AreEqual("a, b", Code.Join(Code.Of($", "), [Code.Of($"a"), Code.Of($"b")]).Text);

    [TestMethod]
    [DataRow("plain", "\"plain\"")]
    [DataRow("it's", "\"it's\"")]
    [DataRow("say \"hi\"", "'say \"hi\"'", DisplayName = "Prettier prefers fewer escapes")]
    [DataRow("\"it's\" \"b\"", "'\"it\\'s\" \"b\"'")]
    [DataRow("\"'", "\"\\\"'\"")]
    [DataRow("C:\\new", "\"C:\\\\new\"")]
    [DataRow("`${a}` {b} $1 @@a@@", "\"`${a}` {b} $1 @@a@@\"")]
    [DataRow("one\r\ntwo\tthree\0", "\"one\\r\\ntwo\\tthree\\u0000\"")]
    [DataRow("é — 漢 😀", "\"é — 漢 😀\"")]
    [DataRow("a\u2028b\u202Ec\u200Dd", "\"a\\u2028b\\u202ec\\u200dd\"", DisplayName = "Invisible characters are escaped")]
    [DataRow("a\U000E0041b", "\"a\\u{e0041}b\"", DisplayName = "An invisible character above U+FFFF is escaped")]
    public void TypeScriptLiteralsAreEscaped(string value, string expected) => Assert.AreEqual(expected, TypeScriptLanguage.Instance.Literal(value).Text);

    [TestMethod]
    public void ACommentHasNoHiddenCharacter() =>
        Assert.AreEqual("a b c * / d", TypeScriptLanguage.Instance.Comment("a\U000E0041b\nc */ d").Text);

    [TestMethod]
    public void BrokenSurrogatesAreEscaped() =>
        Assert.AreEqual("\"\\ud83d\\ude00\"", TypeScriptLanguage.Instance.Literal("\uD83D").Text[..^1] + TypeScriptLanguage.Instance.Literal("\uDE00").Text[1..]);

    [TestMethod]
    [DataRow("AC-MAP-001", "AC_MAP_001")]
    [DataRow("delete", "delete_", DisplayName = "Reserved word")]
    [DataRow("$x", "$x")]
    public void TypeScriptIdentifiers(string text, string expected) => Assert.AreEqual(expected, TypeScriptLanguage.Instance.Identifier(text).Text);

    [TestMethod]
    [DataRow("")]
    [DataRow("1a")]
    [DataRow("a b")]
    [DataRow("a; b")]
    [DataRow("a\n")]
    public void TextIsNotAnIdentifier(string name) => Assert.ThrowsExactly<ArgumentException>(() => TypeScriptLanguage.Instance.Identifier(name));

    [TestMethod]
    [DataRow("RESULT", "result")]
    [DataRow("AC-MAP-001", "ac-map-001")]
    [DataRow("My_Spec", "my-spec")]
    public void KebabCase(string text, string expected) => Assert.AreEqual(expected, Naming.Kebab(text));

    [TestMethod]
    [DataRow("RESULT", "Result")]
    [DataRow("ORDER-SAGA", "OrderSaga")]
    [DataRow("order_saga", "OrderSaga")]
    [DataRow("spec-2x", "Spec2x")]
    public void PascalCase(string text, string expected) => Assert.AreEqual(expected, Naming.Pascal(text));

    [TestMethod]
    public void AFileNameKeepsTheId()
    {
        Assert.AreEqual("AC-MAP-001", Naming.FileName("AC-MAP-001"));
        Assert.AreEqual(Naming.Pascal("AC-1-2"), Naming.Pascal("AC-12"), "Pascal case would give both the same file.");
        Assert.AreNotEqual(Naming.FileName("AC-1-2"), Naming.FileName("AC-12"));
        Assert.ThrowsExactly<ArgumentException>(() => Naming.FileName("../AC-1"));
    }

    [TestMethod]
    [DataRow("plain", "\"plain\"")]
    [DataRow("say \"hi\", it's", "\"say \\\"hi\\\", it's\"")]
    [DataRow("C:\\new", "\"C:\\\\new\"")]
    [DataRow("{a} $\"{b}\" @x", "\"{a} $\\\"{b}\\\" @x\"", DisplayName = "Braces stay text in a regular literal")]
    [DataRow("one\r\ntwo\tthree\0", "\"one\\r\\ntwo\\tthree\\0\"")]
    [DataRow("é — 漢 😀", "\"é — 漢 😀\"")]
    [DataRow("a\u2028b\u0085c\u202Ed", "\"a\\u2028b\\u0085c\\u202ed\"", DisplayName = "New lines and invisible characters are escaped")]
    [DataRow("a\U000E0041b", "\"a\\U000e0041b\"", DisplayName = "An invisible character above U+FFFF is escaped")]
    public void CSharpLiteralsAreEscaped(string value, string expected) => Assert.AreEqual(expected, CSharpLanguage.Instance.Literal(value).Text);

    [TestMethod]
    [DataRow("AC-MAP-001", "AC_MAP_001")]
    [DataRow("class", "@class", DisplayName = "Keyword")]
    [DataRow("record", "@record", DisplayName = "Contextual keyword")]
    [DataRow("_x", "_x")]
    public void CSharpIdentifiers(string text, string expected) => Assert.AreEqual(expected, CSharpLanguage.Instance.Identifier(text).Text);

    [TestMethod]
    [DataRow("")]
    [DataRow("1a")]
    [DataRow("a b")]
    [DataRow("$x")]
    [DataRow("é")]
    public void TextIsNotACSharpIdentifier(string name) => Assert.ThrowsExactly<ArgumentException>(() => CSharpLanguage.Instance.Identifier(name));

    [TestMethod]
    [DataRow("plain", "'plain'")]
    [DataRow("it's C:\\new", "'it\\'s C:\\\\new'")]
    [DataRow("say \"hi\" $x {$y}", "'say \"hi\" $x {$y}'", DisplayName = "Single quotes leave $ and braces as text")]
    [DataRow("é — 漢 😀", "'é — 漢 😀'")]
    [DataRow("one\r\ntwo\t$x \"q\"", "\"one\\r\\ntwo\\t\\$x \\\"q\\\"\"", DisplayName = "Control characters need double quotes")]
    [DataRow("a\u2028b\u202Ec", "\"a\\u{2028}b\\u{202e}c\"", DisplayName = "Invisible characters are escaped")]
    [DataRow("a\U000E0041b", "\"a\\u{e0041}b\"", DisplayName = "An invisible character above U+FFFF is escaped")]
    public void PhpLiteralsAreEscaped(string value, string expected) => Assert.AreEqual(expected, PhpLanguage.Instance.Literal(value).Text);

    [TestMethod]
    [DataRow("AC-MAP-001", "AC_MAP_001")]
    [DataRow("class", "class_", DisplayName = "Keyword")]
    [DataRow("Match", "Match_", DisplayName = "Keywords ignore case")]
    public void PhpIdentifiers(string text, string expected) => Assert.AreEqual(expected, PhpLanguage.Instance.Identifier(text).Text);

    [TestMethod]
    [DataRow("")]
    [DataRow("1a")]
    [DataRow("$x")]
    [DataRow("a\\b")]
    public void TextIsNotAPhpIdentifier(string name) => Assert.ThrowsExactly<ArgumentException>(() => PhpLanguage.Instance.Identifier(name));

    [TestMethod]
    [DataRow("plain", "\"plain\"")]
    [DataRow("say \"hi\"", "'say \"hi\"'", DisplayName = "Ruff prefers fewer escapes")]
    [DataRow("C:\\new {x} %s", "\"C:\\\\new {x} %s\"")]
    [DataRow("one\r\ntwo\t\0", "\"one\\r\\ntwo\\t\\u0000\"")]
    [DataRow("é — 漢 😀", "\"é — 漢 😀\"")]
    [DataRow("a\u2028b", "\"a\\u2028b\"", DisplayName = "Invisible characters are escaped")]
    [DataRow("a\U000E0041b", "\"a\\U000e0041b\"", DisplayName = "An invisible character above U+FFFF is escaped")]
    public void PythonLiteralsAreEscaped(string value, string expected) => Assert.AreEqual(expected, PythonLanguage.Instance.Literal(value).Text);

    [TestMethod]
    [DataRow("AC-MAP-001", "AC_MAP_001")]
    [DataRow("class", "class_", DisplayName = "Keyword")]
    [DataRow("match", "match_", DisplayName = "Soft keyword")]
    public void PythonIdentifiers(string text, string expected) => Assert.AreEqual(expected, PythonLanguage.Instance.Identifier(text).Text);

    [TestMethod]
    [DataRow("")]
    [DataRow("1a")]
    [DataRow("a.b")]
    [DataRow("é")]
    public void TextIsNotAPythonIdentifier(string name) => Assert.ThrowsExactly<ArgumentException>(() => PythonLanguage.Instance.Identifier(name));

    [TestMethod]
    [DataRow("plain", "\"plain\"")]
    [DataRow("say \"hi\" {x} C:\\new", "\"say \\\"hi\\\" {x} C:\\\\new\"", DisplayName = "Braces stay: the message is data, not a format string")]
    [DataRow("one\r\ntwo\t\0\u0001", "\"one\\r\\ntwo\\t\\0\\u{1}\"")]
    [DataRow("é — 漢 😀", "\"é — 漢 😀\"")]
    [DataRow("a\u2028b\u200Fc", "\"a\\u{2028}b\\u{200f}c\"", DisplayName = "Invisible characters are escaped")]
    [DataRow("a\U000E0041b", "\"a\\u{e0041}b\"", DisplayName = "An invisible character above U+FFFF is escaped")]
    public void RustLiteralsAreEscaped(string value, string expected) => Assert.AreEqual(expected, RustLanguage.Instance.Literal(value).Text);

    // An attribute stores its strings as UTF-8, which cannot hold a lone surrogate, so this case is not a DataRow.
    [TestMethod]
    public void ALoneSurrogateIsReplacedInRust() =>
        Assert.AreEqual("\"a\\u{fffd}b\"", RustLanguage.Instance.Literal("a" + (char)0xD800 + "b").Text);

    [TestMethod]
    [DataRow("AC-MAP-001", "AC_MAP_001")]
    [DataRow("type", "r#type", DisplayName = "Keyword")]
    [DataRow("gen", "r#gen", DisplayName = "Keyword of edition 2024")]
    [DataRow("self", "self_", DisplayName = "Not a raw identifier")]
    [DataRow("_", "__")]
    public void RustIdentifiers(string text, string expected) => Assert.AreEqual(expected, RustLanguage.Instance.Identifier(text).Text);

    [TestMethod]
    [DataRow("")]
    [DataRow("1a")]
    [DataRow("a.b")]
    [DataRow("é")]
    public void TextIsNotARustIdentifier(string name) => Assert.ThrowsExactly<ArgumentException>(() => RustLanguage.Instance.Identifier(name));

    [TestMethod]
    [DataRow("plain", "'plain'")]
    [DataRow("it's", "'it''s'")]
    [DataRow("‘a’ ‚b‛", "'‘‘a’’ ‚‚b‛‛'", DisplayName = "PowerShell reads these as single quotes too")]
    [DataRow("$x `y` \"z\" “w” „v {a}", "'$x `y` \"z\" “w” „v {a}'", DisplayName = "Single quotes leave $, backticks and double quotes as text")]
    [DataRow("é — 漢 😀", "'é — 漢 😀'")]
    [DataRow("one\r\ntwo\t\0 $x `y \"q\" “a” „b 'c'", "\"one`r`ntwo`t`0 `$x ``y `\"q`\" `“a`” `„b 'c'\"", DisplayName = "Control characters need double quotes and backticks")]
    [DataRow("a\u2028b\u202Ec", "\"a`u{2028}b`u{202e}c\"", DisplayName = "Invisible characters are escaped")]
    [DataRow("a\U000E0041b", "\"a`u{e0041}b\"", DisplayName = "An invisible character above U+FFFF is escaped")]
    public void PowerShellLiteralsAreEscaped(string value, string expected) => Assert.AreEqual(expected, PowerShellLanguage.Instance.Literal(value).Text);

    // An attribute stores its strings as UTF-8, which cannot hold a lone surrogate, so this case is not a DataRow.
    [TestMethod]
    public void ALoneSurrogateIsEscapedInPowerShell() =>
        Assert.AreEqual("\"a`u{d800}b\"", PowerShellLanguage.Instance.Literal("a" + (char)0xD800 + "b").Text);

    [TestMethod]
    [DataRow("AC-MAP-001", "AC_MAP_001")]
    [DataRow("function", "function", DisplayName = "A keyword needs no escape after $ or .")]
    [DataRow("_x", "_x")]
    public void PowerShellIdentifiers(string text, string expected) => Assert.AreEqual(expected, PowerShellLanguage.Instance.Identifier(text).Text);

    [TestMethod]
    [DataRow("")]
    [DataRow("1a")]
    [DataRow("a b")]
    [DataRow("$x")]
    [DataRow("é")]
    public void TextIsNotAPowerShellIdentifier(string name) => Assert.ThrowsExactly<ArgumentException>(() => PowerShellLanguage.Instance.Identifier(name));

    [TestMethod]
    [DataRow("plain", "\"plain\"")]
    [DataRow("a \"b\" \\ c", "\"a \\\"b\\\" \\\\ c\"")]
    [DataRow("one\ntwo\u0001\u2028", "\"one\\ntwo\\u0001\\u2028\"")]
    [DataRow("é", "\"é\"")]
    [DataRow("a\U000E0041b", "\"a\\U000E0041b\"", DisplayName = "An invisible character above U+FFFF is escaped")]
    public void TomlStringsAreEscaped(string value, string expected) => Assert.AreEqual(expected, Toml.String(value).Text);

    [TestMethod]
    [DataRow("result-requirements", "result-requirements")]
    [DataRow("a.b", "\"a.b\"", DisplayName = "A dot would make a dotted key")]
    [DataRow("", "\"\"")]
    public void TomlKeys(string key, string expected) => Assert.AreEqual(expected, Toml.Key(key).Text);

    [TestMethod]
    public void XmlValuesAreEscaped() =>
        Assert.AreEqual("<A b=\"&lt;&quot;&amp;\">\n  <!-- c -->\n  <D>x\ny &lt;/D&gt;</D>\n  <E />\n</A>\n",
            Manifest.Xml(new XElement("A", new XAttribute("b", "<\"&"), new XComment(" c "), new XElement("D", "x\r\ny </D>"), new XElement("E"))));

    [TestMethod]
    [DataRow("../a")]
    [DataRow("a/b")]
    [DataRow("é")]
    [DataRow("1a")]
    public void TextIsNotKebab(string text) => Assert.ThrowsExactly<ArgumentException>(() => Naming.Kebab(text));

    [TestMethod]
    [DataRow("!keep")]
    [DataRow("a b")]
    [DataRow("# comment")]
    [DataRow("")]
    public void AnIgnoredPatternIsPlain(string pattern) =>
        Assert.ThrowsExactly<ArgumentException>(() => new GitIgnore<object>(pattern).Plan(new object()).ToList());
}
