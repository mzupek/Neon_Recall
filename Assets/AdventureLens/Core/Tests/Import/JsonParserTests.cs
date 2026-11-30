using AdventureLens.Core.Editor.Import;
using NUnit.Framework;

namespace AdventureLens.Core.Tests.Import
{
    // TEST DATA ONLY: the JSON in this file is hand-made for parser tests. It is not Forge output.
    public class JsonParserTests
    {
        [Test]
        public void Parses_Nested_Values_With_Paths()
        {
            var root = JsonParser.Parse("{\"a\":[1,{\"b\":true}],\"c\":\"x\\ny\",\"d\":null,\"e\":-2.5e1}");
            Assert.AreEqual(JsonKind.Object, root.Kind);
            Assert.AreEqual("$.a[1].b", root.Get("a")[1].Get("b").Path);
            Assert.IsTrue(root.Get("a")[1].Get("b").BoolValue);
            Assert.AreEqual("x\ny", root.Get("c").StringValue);
            Assert.IsTrue(root.Get("d").IsNull);
            Assert.AreEqual(-25.0, root.Get("e").NumberValue);
            Assert.IsTrue(root.Get("a")[0].TryGetInt(out var one));
            Assert.AreEqual(1, one);
        }

        [Test]
        public void Fractional_Number_Is_Not_An_Int()
        {
            var root = JsonParser.Parse("{\"n\":12.5}");
            Assert.IsFalse(root.Get("n").TryGetInt(out _));
        }

        [Test]
        public void Round_Trips_Through_ToJson()
        {
            const string text = "{\"k\":[true,false,null,3,\"q\\\"\"],\"o\":{}}";
            Assert.AreEqual(text, JsonParser.Parse(text).ToJson());
        }

        [TestCase("{\"a\":1,}")]
        [TestCase("{\"a\":1 \"b\":2}")]
        [TestCase("[1,2")]
        [TestCase("{\"a\":01}")]
        [TestCase("{\"a\":1,\"a\":2}")]
        [TestCase("{\"a\":tru}")]
        [TestCase("{} extra")]
        public void Rejects_Bad_Json(string text)
        {
            var ex = Assert.Throws<JsonParseException>(() => JsonParser.Parse(text));
            Assert.Greater(ex.Line, 0);
        }

        [Test]
        public void Error_Reports_Line_And_Column()
        {
            var ex = Assert.Throws<JsonParseException>(() => JsonParser.Parse("{\n  \"a\": 1,\n  oops\n}"));
            Assert.AreEqual(3, ex.Line);
            Assert.AreEqual(3, ex.Column);
        }
    }
}
