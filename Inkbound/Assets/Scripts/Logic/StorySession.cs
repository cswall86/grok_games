using System.Collections.Generic;

namespace Inkbound
{
    public sealed class StorySession
    {
        public const string OpeningChoice =
            "Open the story. Begin immediately with a vivid, immersive scene that plunges the player in.";

        public string Genre;
        public string SessionId;
        public int Sanity = 100;
        public int Duality;
        public int Health = 100;
        public readonly List<string> Inventory = new List<string>();
        public int Beat;
        public readonly List<HistoryEntry> History = new List<HistoryEntry>();
        public List<string> Sentences = new List<string>();
        public List<string> Choices = new List<string>();
        public string Wildcard;
        public string WildcardText = "";
        public bool Ended;
        public string ReputationTitle;
        public readonly List<Checkpoint> Checkpoints = new List<Checkpoint>();
        public string PendingLore;

        public void Prepare(string genre, string sessionId)
        {
            Genre = genre;
            SessionId = sessionId;
            Sanity = 100;
            Duality = 0;
            Health = 100;
            Inventory.Clear();
            History.Clear();
            Checkpoints.Clear();
            Beat = 0;
            Sentences = new List<string>();
            Choices = new List<string>();
            Wildcard = null;
            WildcardText = "";
            Ended = false;
            ReputationTitle = null;
            PendingLore = null;
        }

        public string SystemPrompt()
        {
            return Prompts.BuildSystem(Genre, SessionId);
        }

        public string OpeningUserMessage()
        {
            return Prompts.BuildUser(Genre, SessionId, 0, 100, 0, 100, Inventory, History, OpeningChoice);
        }

        public string ChoiceUserMessage(string choice)
        {
            string full = Compose(choice);
            var history = new List<HistoryEntry>(History.Count + 1);
            for (int i = 0; i < History.Count; i++) history.Add(History[i]);
            history.Add(new HistoryEntry
            {
                Beat = Beat,
                Prose = string.Join(" ", Sentences.ToArray()),
                Choice = full
            });
            return Prompts.BuildUser(Genre, SessionId, Beat, Sanity, Duality, Health, Inventory, history, full);
        }

        public string Compose(string choice)
        {
            if (!string.IsNullOrEmpty(Wildcard) && !string.IsNullOrWhiteSpace(WildcardText))
                return choice + " — " + WildcardText.Trim();
            return choice;
        }

        public void ApplyOpening(Beat beat)
        {
            if (beat == null) beat = new Beat();
            beat.Normalize();
            Present(beat, 0);
            Ended = false;
            ReputationTitle = null;
        }

        public void ApplyChoice(string choice, Beat beat)
        {
            if (beat == null) beat = new Beat();
            beat.Normalize();
            string full = Compose(choice);
            PushCheckpoint();
            History.Add(new HistoryEntry
            {
                Beat = Beat,
                Prose = string.Join(" ", Sentences.ToArray()),
                Choice = full
            });
            if (Genre == "horror")
            {
                Sanity = Clamp(Sanity + beat.MeterDelta, 0, 100);
            }
            else
            {
                Duality = Clamp(Duality + beat.MeterDelta, -50, 50);
                Health = Clamp(Health + beat.HealthDelta, 0, 100);
                if (!string.IsNullOrEmpty(beat.NewItem)) Inventory.Add(beat.NewItem);
            }
            int before = Beat;
            Present(beat, before);
            bool dead = (Genre == "horror" && Sanity == 0) || (Genre == "fantasy" && Health <= 0);
            SessionInfo session;
            int max = Sessions.TryGet(SessionId, out session) ? session.Beats : 25;
            if (beat.IsEnding || before + 1 >= max || dead)
            {
                Ended = true;
                ReputationTitle = string.IsNullOrEmpty(beat.Reputation)
                    ? Reputation.Derive(Genre, Sanity, Duality)
                    : beat.Reputation;
            }
        }

        public bool Restore()
        {
            if (Checkpoints.Count == 0) return false;
            Checkpoint cp = Checkpoints[Checkpoints.Count - 1];
            Checkpoints.RemoveAt(Checkpoints.Count - 1);
            Beat = cp.Beat;
            Sanity = cp.Sanity;
            Duality = cp.Duality;
            Health = cp.Health;
            Inventory.Clear();
            if (cp.Inventory != null) Inventory.AddRange(cp.Inventory);
            History.Clear();
            if (cp.History != null)
            {
                for (int i = 0; i < cp.History.Count; i++) History.Add(cp.History[i].Copy());
            }
            Sentences = cp.Sentences != null ? new List<string>(cp.Sentences) : new List<string>();
            Choices = cp.Choices != null ? new List<string>(cp.Choices) : new List<string>();
            Wildcard = cp.Wildcard;
            WildcardText = cp.WildcardText ?? "";
            Ended = false;
            ReputationTitle = null;
            PendingLore = null;
            return true;
        }

        void Present(Beat beat, int beatBefore)
        {
            Sentences = ProseLines.Split(beat.Prose);
            Choices = new List<string>(beat.Choices);
            Wildcard = beat.WildcardPrompt;
            WildcardText = "";
            Beat = beatBefore + 1;
            PendingLore = beat.LoreFragment;
        }

        void PushCheckpoint()
        {
            var history = new List<HistoryEntry>(History.Count);
            for (int i = 0; i < History.Count; i++) history.Add(History[i].Copy());
            Checkpoints.Add(new Checkpoint
            {
                Beat = Beat,
                Sanity = Sanity,
                Duality = Duality,
                Health = Health,
                Inventory = new List<string>(Inventory),
                History = history,
                Sentences = new List<string>(Sentences),
                Choices = new List<string>(Choices),
                Wildcard = Wildcard,
                WildcardText = WildcardText
            });
            if (Checkpoints.Count > 4) Checkpoints.RemoveAt(0);
        }

        static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
