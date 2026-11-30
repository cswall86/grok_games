using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace Inkbound
{
    public class StoryRulesTests
    {
        [Test]
        public void SplitsSentencesTheWayTheOriginalDid()
        {
            CollectionAssert.AreEqual(new[] { "Hello.", "World!" }, ProseLines.Split("Hello. World!"));
            CollectionAssert.AreEqual(new[] { "A?", "B!", "C." }, ProseLines.Split("A? B! C."));
            CollectionAssert.AreEqual(new[] { "Wait..." }, ProseLines.Split("Wait..."));
            CollectionAssert.AreEqual(new[] { "Dr.", "No" }, ProseLines.Split("Dr. No"));
            CollectionAssert.AreEqual(new[] { "End.", "Next." }, ProseLines.Split("End.\nNext."));
            CollectionAssert.AreEqual(new[] { "No punctuation" }, ProseLines.Split("No punctuation"));
            Assert.AreEqual(0, ProseLines.Split("").Count);
            Assert.AreEqual(0, ProseLines.Split(null).Count);
        }

        [Test]
        public void ReputationThresholdsMatchTheOriginal()
        {
            Assert.AreEqual("The Unshaken", Reputation.Derive("horror", 100, 0));
            Assert.AreEqual("The Unshaken", Reputation.Derive("horror", 81, 0));
            Assert.AreEqual("The Rattled", Reputation.Derive("horror", 80, 0));
            Assert.AreEqual("The Rattled", Reputation.Derive("horror", 61, 0));
            Assert.AreEqual("The Haunted", Reputation.Derive("horror", 60, 0));
            Assert.AreEqual("The Haunted", Reputation.Derive("horror", 41, 0));
            Assert.AreEqual("Hollow-Eyed Wanderer", Reputation.Derive("horror", 40, 0));
            Assert.AreEqual("Hollow-Eyed Wanderer", Reputation.Derive("horror", 21, 0));
            Assert.AreEqual("The Fractured", Reputation.Derive("horror", 20, 0));
            Assert.AreEqual("The Fractured", Reputation.Derive("horror", 0, 0));

            Assert.AreEqual("Champion of Light", Reputation.Derive("fantasy", 0, 50));
            Assert.AreEqual("Champion of Light", Reputation.Derive("fantasy", 0, 31));
            Assert.AreEqual("The Wavering", Reputation.Derive("fantasy", 0, 30));
            Assert.AreEqual("The Wavering", Reputation.Derive("fantasy", 0, 11));
            Assert.AreEqual("The Gray Wanderer", Reputation.Derive("fantasy", 0, 10));
            Assert.AreEqual("The Gray Wanderer", Reputation.Derive("fantasy", 0, -9));
            Assert.AreEqual("The Tainted", Reputation.Derive("fantasy", 0, -10));
            Assert.AreEqual("The Tainted", Reputation.Derive("fantasy", 0, -29));
            Assert.AreEqual("The Oathbreaker", Reputation.Derive("fantasy", 0, -30));
        }

        [Test]
        public void HorrorStageAndFantasyMoodFollowTheOriginalBreaks()
        {
            Assert.AreEqual(0, Reputation.HorrorStage(81));
            Assert.AreEqual(1, Reputation.HorrorStage(80));
            Assert.AreEqual(1, Reputation.HorrorStage(61));
            Assert.AreEqual(2, Reputation.HorrorStage(60));
            Assert.AreEqual(2, Reputation.HorrorStage(41));
            Assert.AreEqual(3, Reputation.HorrorStage(40));
            Assert.AreEqual(3, Reputation.HorrorStage(21));
            Assert.AreEqual(4, Reputation.HorrorStage(20));
            Assert.AreEqual(4, Reputation.HorrorStage(0));
            Assert.AreEqual(FantasyMood.Light, Reputation.Mood(21));
            Assert.AreEqual(FantasyMood.Neutral, Reputation.Mood(20));
            Assert.AreEqual(FantasyMood.Neutral, Reputation.Mood(-20));
            Assert.AreEqual(FantasyMood.Dark, Reputation.Mood(-21));
        }

        [Test]
        public void HorrorSanityClampsAndEndsAtZero()
        {
            var session = new StorySession();
            session.Prepare("horror", "full");
            session.ApplyOpening(BeatOf("The house is quiet.", -5));
            Assert.AreEqual(100, session.Sanity);
            Assert.AreEqual(1, session.Beat);
            Assert.IsFalse(session.Ended);

            session.ApplyChoice("Step inside", BeatOf("The walls breathe.", -30));
            Assert.AreEqual(70, session.Sanity);
            session.Sanity = 10;
            session.ApplyChoice("Look closer", BeatOf("It looks back.", -40, health: -20, item: "shard"));
            Assert.AreEqual(0, session.Sanity);
            Assert.AreEqual(100, session.Health);
            Assert.AreEqual(0, session.Inventory.Count);
            Assert.IsTrue(session.Ended);
            Assert.AreEqual("The Fractured", session.ReputationTitle);
        }

        [Test]
        public void FantasyMetersInventoryAndDeath()
        {
            var session = new StorySession();
            session.Prepare("fantasy", "deep");
            session.ApplyOpening(BeatOf("A black sun.", 0));
            session.ApplyChoice("Draw steel", BeatOf("The blade answers.", 20, health: -10, item: "ember blade"));
            Assert.AreEqual(20, session.Duality);
            Assert.AreEqual(90, session.Health);
            Assert.AreEqual("ember blade", session.Inventory[0]);

            session.Duality = 40;
            session.ApplyChoice("Pray", BeatOf("Light answers.", 30, health: 50));
            Assert.AreEqual(50, session.Duality);
            Assert.AreEqual(100, session.Health);

            session.Duality = -40;
            session.Health = 15;
            session.ApplyChoice("Drink", BeatOf("The cup is ash.", -30, health: -40));
            Assert.AreEqual(-50, session.Duality);
            Assert.AreEqual(0, session.Health);
            Assert.IsTrue(session.Ended);
            Assert.AreEqual("The Oathbreaker", session.ReputationTitle);
        }

        [Test]
        public void ModelTitleWinsAndOpeningCannotEndTheRun()
        {
            var session = new StorySession();
            session.Prepare("horror", "quick");
            var opening = BeatOf("Done already.", -100);
            opening.IsEnding = true;
            opening.Reputation = "Too Soon";
            session.ApplyOpening(opening);
            Assert.IsFalse(session.Ended);
            Assert.AreEqual(100, session.Sanity);

            var end = BeatOf("The last page.", -5);
            end.IsEnding = true;
            end.Reputation = "Ashen Saint";
            session.ApplyChoice("Close the book", end);
            Assert.IsTrue(session.Ended);
            Assert.AreEqual("Ashen Saint", session.ReputationTitle);
            Assert.AreEqual("A margin note.", session.PendingLore);
        }

        [Test]
        public void QuickTaleEndsOnTheTenthBeat()
        {
            var session = new StorySession();
            session.Prepare("horror", "quick");
            session.ApplyOpening(BeatOf("One.", 0));
            for (int i = 0; i < 8; i++)
            {
                session.ApplyChoice("Onward", BeatOf("More.", -1));
                Assert.IsFalse(session.Ended);
            }
            Assert.AreEqual(9, session.Beat);
            StringAssert.Contains("[FINAL BEAT", session.ChoiceUserMessage("Finish"));
            session.ApplyChoice("Finish", BeatOf("The ink dries.", 0));
            Assert.AreEqual(10, session.Beat);
            Assert.IsTrue(session.Ended);
            Assert.AreEqual("The Unshaken", session.ReputationTitle);
        }

        [Test]
        public void FailedChoiceDoesNotMoveTheStoryAndRetryRebuildsTheSameAsk()
        {
            var session = new StorySession();
            session.Prepare("fantasy", "full");
            session.ApplyOpening(BeatOf("A road.", 0));
            session.Wildcard = "What do you whisper?";
            session.WildcardText = "  nothing kind  ";
            string first = session.ChoiceUserMessage("Kneel");
            Assert.IsTrue(first.Contains("Kneel — nothing kind"));
            Assert.AreEqual(1, session.Beat);
            Assert.AreEqual(0, session.History.Count);
            string second = session.ChoiceUserMessage("Kneel");
            Assert.AreEqual(first, second);
        }

        [Test]
        public void CheckpointsKeepFourAndRestoreThePreviousCrossroads()
        {
            var session = new StorySession();
            session.Prepare("horror", "deep");
            session.ApplyOpening(BeatOf("Start.", 0));
            for (int i = 0; i < 5; i++)
                session.ApplyChoice("Go " + i, BeatOf("Beat " + i + ".", -1));
            Assert.AreEqual(4, session.Checkpoints.Count);
            Assert.AreEqual(6, session.Beat);
            int sanity = session.Sanity;
            Assert.IsTrue(session.Restore());
            Assert.AreEqual(5, session.Beat);
            Assert.AreEqual(sanity + 1, session.Sanity);
            Assert.AreEqual(3, session.Checkpoints.Count);
            Assert.IsFalse(session.Ended);
            StringAssert.Contains("Beat 3.", string.Join(" ", session.Sentences.ToArray()));
        }

        [Test]
        public void ClimaxHintAndHistoryWindowMatchTheOriginal()
        {
            var session = new StorySession();
            session.Prepare("horror", "quick");
            session.ApplyOpening(BeatOf("Opened.", 0));
            session.Beat = 7;
            string approaching = session.ChoiceUserMessage("Push");
            StringAssert.Contains("[Approaching climax — raise stakes, build toward resolution]", approaching);
            StringAssert.DoesNotContain("[FINAL BEAT", approaching);

            session.Beat = 6;
            StringAssert.DoesNotContain("Approaching climax", session.ChoiceUserMessage("Wait"));

            session.History.Clear();
            for (int i = 1; i <= 6; i++)
            {
                session.History.Add(new HistoryEntry
                {
                    Beat = i,
                    Prose = new string('x', 130) + " beat" + i,
                    Choice = "c" + i
                });
            }
            session.Beat = 6;
            string message = session.ChoiceUserMessage("Now");
            Assert.IsFalse(message.Contains("[Beat 1]"));
            Assert.IsFalse(message.Contains("[Beat 2]"));
            Assert.IsTrue(message.Contains("[Beat 3]"));
            Assert.IsTrue(message.Contains("[Beat 6]"));
            Assert.IsTrue(message.Contains("… → \"c6\""));
            Assert.IsTrue(message.StartsWith("STORY SO FAR:\n"));
        }

        [Test]
        public void SystemAndUserPromptsMatchTheOriginalWording()
        {
            string system = Prompts.BuildSystem("horror", "quick");
            Assert.AreEqual(ReadFixture("horror-quick-system.txt"), system);
            Assert.AreEqual(ReadFixture("fantasy-full-system.txt"), Prompts.BuildSystem("fantasy", "full"));

            string opening = Prompts.BuildUser(
                "horror", "quick", 0, 100, 0, 100,
                new List<string>(), new List<HistoryEntry>(), StorySession.OpeningChoice);
            Assert.AreEqual(ReadFixture("horror-opening-user.txt"), opening);

            var history = new List<HistoryEntry>();
            for (int i = 1; i <= 6; i++)
            {
                history.Add(new HistoryEntry { Beat = i, Prose = "Prose " + i + ".", Choice = "Choice " + i });
            }
            var items = new List<string> { "lantern", "key" };
            string finalUser = Prompts.BuildUser("fantasy", "quick", 9, 100, -12, 40, items, history, "Open the cellar");
            Assert.AreEqual(ReadFixture("fantasy-final-user.txt"), finalUser);
        }

        static string ReadFixture(string name)
        {
            DirectoryInfo dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                string direct = Path.Combine(dir.FullName, "Assets", "Tests", "EditMode", "Editor", "Fixtures", name);
                if (File.Exists(direct)) return File.ReadAllText(direct).Replace("\r\n", "\n");
                string older = Path.Combine(dir.FullName, "Assets", "Tests", "EditMode", "Fixtures", name);
                if (File.Exists(older)) return File.ReadAllText(older).Replace("\r\n", "\n");
                string nested = Path.Combine(dir.FullName, "Fixtures", name);
                if (File.Exists(nested)) return File.ReadAllText(nested).Replace("\r\n", "\n");
                dir = dir.Parent;
            }
            Assert.Fail("Missing fixture " + name);
            return null;
        }

        static Beat BeatOf(string prose, int meter, int health = 0, string item = null)
        {
            return new Beat
            {
                Prose = prose,
                Choices = new List<string> { "Continue" },
                MeterDelta = meter,
                HealthDelta = health,
                NewItem = item,
                LoreFragment = "A margin note."
            };
        }
    }
}
