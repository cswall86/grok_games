using System.Collections.Generic;
using System.Text;

namespace Inkbound
{
    public static class Prompts
    {
        const string HorrorGenre =
            "Psychological horror. Creeping dread, isolation, the inexplicable. Never fully explain the horror. Each run: completely different setting, characters, threat. meterDelta = sanity change (negative = more disturbed). Sanity starts at 100.";

        const string FantasyGenre =
            "Dark fantasy. Power, moral choice, corruption vs. redemption. Morally complex world. Each run: completely different realm, quest, characters. meterDelta = duality shift (positive = light, negative = corruption). healthDelta for combat/healing. newItem for key objects found.";

        public static string BuildSystem(string genre, string sessionId)
        {
            SessionInfo session;
            if (!Sessions.TryGet(sessionId, out session)) session = Sessions.Full;
            string blur = genre == "horror" ? HorrorGenre : FantasyGenre;
            return "You narrate Inkbound, an AI-powered interactive text adventure.\n"
                + "GENRE: " + blur + "\n"
                + "SESSION: " + session.Label + " | " + session.Beats + " beats total.\n"
                + "⚠️ RESPOND WITH VALID JSON ONLY. No markdown, no backticks, no preamble.\n"
                + "{\n"
                + "  \"prose\": \"3-5 evocative sentences. ALWAYS end on tension, a cliffhanger, or unresolved uncertainty.\",\n"
                + "  \"choices\": [\"choice 1\",\"choice 2\",\"choice 3\"],\n"
                + "  \"wildcardPrompt\": null,\n"
                + "  \"meterDelta\": 0,\n"
                + "  \"healthDelta\": 0,\n"
                + "  \"newItem\": null,\n"
                + "  \"loreFragment\": \"Cryptic 8-15 word fragment of this world's lore.\",\n"
                + "  \"isEnding\": false,\n"
                + "  \"reputation\": null\n"
                + "}\n"
                + "Rules:\n"
                + "- prose = 3-5 vivid sentences, always ending with a hook or unresolved tension\n"
                + "- choices = 2-4 short options under 8 words, meaningfully different from each other\n"
                + "- wildcardPrompt = a short question for free-text input, or null\n"
                + "- loreFragment = always include a unique cryptic lore sentence per beat\n"
                + "- Every run must feel completely new — different setting, characters, atmosphere\n"
                + "- When isEnding=true: write conclusive final prose, set choices=[], set reputation=\"2-4 word player title\"";
        }

        public static string BuildUser(
            string genre,
            string sessionId,
            int beat,
            int sanity,
            int duality,
            int health,
            IList<string> inventory,
            IList<HistoryEntry> history,
            string choice)
        {
            SessionInfo session;
            if (!Sessions.TryGet(sessionId, out session)) session = Sessions.Full;
            int max = session.Beats;
            int rem = max - beat;
            string ctx = Context(history);
            string meters = genre == "horror"
                ? "Sanity: " + sanity + "/100"
                : FantasyMeters(duality, health, inventory);
            string hint = "";
            if (rem == 1)
                hint = "[FINAL BEAT — write a conclusive ending, set isEnding=true, assign reputation]";
            else if (rem <= 3)
                hint = "[Approaching climax — raise stakes, build toward resolution]";

            var sb = new StringBuilder();
            if (ctx.Length > 0)
            {
                sb.Append("STORY SO FAR:\n");
                sb.Append(ctx);
                sb.Append("\n\n");
            }
            sb.Append("BEAT ");
            sb.Append(beat + 1);
            sb.Append("/");
            sb.Append(max);
            sb.Append(" | ");
            sb.Append(meters);
            sb.Append("\nPLAYER CHOICE: \"");
            sb.Append(choice);
            sb.Append("\"\n");
            sb.Append(hint);
            sb.Append("\nContinue the story.");
            return sb.ToString();
        }

        static string FantasyMeters(int duality, int health, IList<string> inventory)
        {
            var sb = new StringBuilder();
            sb.Append("Duality: ");
            sb.Append(duality);
            sb.Append(" (positive=light, negative=corrupt) | Health: ");
            sb.Append(health);
            sb.Append("/100");
            if (inventory != null && inventory.Count > 0)
            {
                sb.Append(" | Items: [");
                for (int i = 0; i < inventory.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(inventory[i]);
                }
                sb.Append("]");
            }
            return sb.ToString();
        }

        static string Context(IList<HistoryEntry> history)
        {
            if (history == null || history.Count == 0) return "";
            int start = history.Count > 5 ? history.Count - 5 : 0;
            var sb = new StringBuilder();
            for (int i = start; i < history.Count; i++)
            {
                if (sb.Length > 0) sb.Append('\n');
                HistoryEntry h = history[i];
                string prose = h.Prose ?? "";
                if (prose.Length > 110) prose = prose.Substring(0, 110);
                sb.Append("[Beat ");
                sb.Append(h.Beat);
                sb.Append("] ");
                sb.Append(prose);
                sb.Append("… → \"");
                sb.Append(h.Choice);
                sb.Append("\"");
            }
            return sb.ToString();
        }
    }
}
