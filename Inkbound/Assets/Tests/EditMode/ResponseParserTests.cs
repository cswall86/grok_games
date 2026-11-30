using System.IO;
using NUnit.Framework;

namespace Inkbound
{
    public class ResponseParserTests
    {
        [Test]
        public void ExtractsJsonWrappedInProseAndFences()
        {
            string raw = "Sure, here is the beat:\n```json\n{\"prose\":\"The door sighs. Something knocks.\",\"choices\":[\"Open it\",\"Back away\"],\"meterDelta\":-4,\"isEnding\":false}\n```\nHope that helps.";
            Beat beat;
            string error;
            Assert.IsTrue(ResponseParser.TryParseBeat(raw, out beat, out error), error);
            Assert.AreEqual("The door sighs. Something knocks.", beat.Prose);
            Assert.AreEqual(2, beat.Choices.Count);
            Assert.AreEqual(-4, beat.MeterDelta);
            Assert.IsFalse(beat.IsEnding);
        }

        [Test]
        public void KeepsBracesThatSitInsideStrings()
        {
            string raw = "{\"prose\":\"The note says {run}. Then it burns.\",\"choices\":[\"Read on\"]}";
            Beat beat;
            string error;
            Assert.IsTrue(ResponseParser.TryParseBeat(raw, out beat, out error), error);
            Assert.AreEqual("The note says {run}. Then it burns.", beat.Prose);
        }

        [Test]
        public void RejectsTruncatedJson()
        {
            Beat beat;
            string error;
            Assert.IsFalse(ResponseParser.TryParseBeat("{\"prose\":\"The door", out beat, out error));
            StringAssert.Contains("cut off", error);
        }

        [Test]
        public void IgnoresNonNumericDeltasAndFillsDefaults()
        {
            string raw = "{\"prose\":\"  \",\"choices\":[],\"meterDelta\":\"lots\",\"healthDelta\":null,\"wildcardPrompt\":\"\",\"newItem\":\"\"}";
            Beat beat;
            string error;
            Assert.IsTrue(ResponseParser.TryParseBeat(raw, out beat, out error), error);
            Assert.AreEqual("The silence stretches on.", beat.Prose);
            Assert.AreEqual(1, beat.Choices.Count);
            Assert.AreEqual("Continue…", beat.Choices[0]);
            Assert.AreEqual(0, beat.MeterDelta);
            Assert.AreEqual(0, beat.HealthDelta);
            Assert.IsNull(beat.WildcardPrompt);
            Assert.IsNull(beat.NewItem);
        }

        [Test]
        public void RoundsFractionalDeltasAndDecodesEscapes()
        {
            string raw = "{\"prose\":\"Line\\nwith a \\u2014 dash.\",\"meterDelta\":-2.5,\"healthDelta\":1.2}";
            Beat beat;
            string error;
            Assert.IsTrue(ResponseParser.TryParseBeat(raw, out beat, out error), error);
            Assert.AreEqual("Line\nwith a — dash.", beat.Prose);
            Assert.AreEqual(-3, beat.MeterDelta);
            Assert.AreEqual(1, beat.HealthDelta);
        }

        [Test]
        public void ReadsAnthropicTextAndSkipsThinking()
        {
            string body = "{\"content\":[{\"type\":\"thinking\",\"thinking\":\"secret\"},{\"type\":\"text\",\"text\":\"```json\\n{\\\"prose\\\":\\\"A\\\",\\\"choices\\\":[\\\"B\\\"]}\\n```\"},{\"type\":\"text\",\"text\":\"\"}],\"stop_reason\":\"end_turn\"}";
            Beat beat;
            string error;
            Assert.IsTrue(ResponseParser.TryParseModelResponse(body, out beat, out error), error);
            Assert.AreEqual("A", beat.Prose);
            Assert.AreEqual("B", beat.Choices[0]);
        }

        [Test]
        public void SurfacesAnthropicErrorMessage()
        {
            Beat beat;
            string error;
            Assert.IsFalse(ResponseParser.TryParseModelResponse("{\"error\":{\"message\":\"rate limited\"}}", out beat, out error));
            Assert.AreEqual("rate limited", error);
            Assert.IsNull(beat);
        }

        [Test]
        public void AcceptsABareBeatWhenTheEnvelopeIsMissing()
        {
            Beat beat;
            string error;
            Assert.IsTrue(ResponseParser.TryParseModelResponse("{\"prose\":\"Alone.\",\"isEnding\":true,\"reputation\":\"The Quiet\"}", out beat, out error), error);
            Assert.IsTrue(beat.IsEnding);
            Assert.AreEqual("The Quiet", beat.Reputation);
        }

        [Test]
        public void OnlyBooleanTrueEndsTheBeat()
        {
            Beat beat;
            string error;
            Assert.IsTrue(ResponseParser.TryParseBeat("{\"prose\":\"Still going.\",\"isEnding\":\"true\"}", out beat, out error), error);
            Assert.IsFalse(beat.IsEnding);
        }
    }

    public class CodexStoreTests
    {
        [Test]
        public void RoundTripsEntriesAndSurvivesACorruptFile()
        {
            string dir = Path.Combine(Path.GetTempPath(), "inkbound-codex-" + Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "inkbound-codex.json");
            try
            {
                var saved = new System.Collections.Generic.List<LoreEntry>
                {
                    new LoreEntry { Text = "The bell \"remembers\".", Date = "Nov 30, 2026" }
                };
                CodexStore.Save(path, saved);
                var loaded = CodexStore.Load(path);
                Assert.AreEqual(1, loaded.Count);
                Assert.AreEqual("The bell \"remembers\".", loaded[0].Text);
                Assert.AreEqual("Nov 30, 2026", loaded[0].Date);

                File.WriteAllText(path, "{not json");
                Assert.AreEqual(0, CodexStore.Load(path).Count);
                Assert.AreEqual(0, CodexStore.Load(Path.Combine(dir, "missing.json")).Count);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
