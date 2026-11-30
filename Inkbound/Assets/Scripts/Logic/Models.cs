using System.Collections.Generic;

namespace Inkbound
{
    public sealed class SessionInfo
    {
        public string Id;
        public string Label;
        public int Beats;
        public string Description;
    }

    public static class Sessions
    {
        public static readonly SessionInfo Quick = new SessionInfo
        {
            Id = "quick",
            Label = "Quick Tale",
            Beats = 10,
            Description = "~10 min · One tight chapter"
        };

        public static readonly SessionInfo Full = new SessionInfo
        {
            Id = "full",
            Label = "Full Story",
            Beats = 25,
            Description = "~25 min · A complete arc"
        };

        public static readonly SessionInfo Deep = new SessionInfo
        {
            Id = "deep",
            Label = "Deep Dive",
            Beats = 45,
            Description = "~45 min · Epic journey"
        };

        public static SessionInfo[] All()
        {
            return new[] { Quick, Full, Deep };
        }

        public static bool TryGet(string id, out SessionInfo info)
        {
            SessionInfo[] all = All();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Id == id)
                {
                    info = all[i];
                    return true;
                }
            }
            info = null;
            return false;
        }
    }

    public sealed class HistoryEntry
    {
        public int Beat;
        public string Prose;
        public string Choice;

        public HistoryEntry Copy()
        {
            return new HistoryEntry { Beat = Beat, Prose = Prose, Choice = Choice };
        }
    }

    public sealed class LoreEntry
    {
        public string Text;
        public string Date;
    }

    public sealed class Beat
    {
        public string Prose;
        public List<string> Choices = new List<string>();
        public string WildcardPrompt;
        public int MeterDelta;
        public int HealthDelta;
        public string NewItem;
        public string LoreFragment;
        public bool IsEnding;
        public string Reputation;

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Prose)) Prose = "The silence stretches on.";
            else Prose = Prose.Trim();
            if (Choices == null) Choices = new List<string>();
            for (int i = Choices.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrWhiteSpace(Choices[i])) Choices.RemoveAt(i);
                else Choices[i] = Choices[i].Trim();
            }
            if (Choices.Count == 0) Choices.Add("Continue…");
            WildcardPrompt = BlankToNull(WildcardPrompt);
            NewItem = BlankToNull(NewItem);
            LoreFragment = BlankToNull(LoreFragment);
            Reputation = BlankToNull(Reputation);
        }

        static string BlankToNull(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            return value.Trim();
        }
    }

    public sealed class Checkpoint
    {
        public int Beat;
        public int Sanity;
        public int Duality;
        public int Health;
        public List<string> Inventory;
        public List<HistoryEntry> History;
        public List<string> Sentences;
        public List<string> Choices;
        public string Wildcard;
        public string WildcardText;
    }
}
