using System;
using System.Collections.Generic;
using System.Text;

namespace Inkbound
{
    public static class ResponseParser
    {
        public static bool TryParseModelResponse(string body, out Beat beat, out string error)
        {
            beat = null;
            error = null;
            if (string.IsNullOrWhiteSpace(body))
            {
                error = "The reply was empty.";
                return false;
            }

            object root;
            try
            {
                root = JsonLite.Parse(body);
            }
            catch (FormatException)
            {
                return TryParseBeat(body, out beat, out error);
            }

            Dictionary<string, object> obj = root as Dictionary<string, object>;
            if (obj == null)
            {
                error = "The reply was not a JSON object.";
                return false;
            }

            object err;
            if (obj.TryGetValue("error", out err) && err != null)
            {
                Dictionary<string, object> errObj = err as Dictionary<string, object>;
                object message;
                if (errObj != null && errObj.TryGetValue("message", out message) && message is string text && text.Length > 0)
                    error = text;
                else
                    error = "The model returned an error.";
                return false;
            }

            object content;
            if (obj.TryGetValue("content", out content) && content is List<object> blocks)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < blocks.Count; i++)
                {
                    Dictionary<string, object> block = blocks[i] as Dictionary<string, object>;
                    if (block == null) continue;
                    object type;
                    object text;
                    if (!block.TryGetValue("type", out type) || !(type is string kind) || kind != "text") continue;
                    if (block.TryGetValue("text", out text) && text is string piece) sb.Append(piece);
                }
                if (sb.Length == 0)
                {
                    error = "The reply had no story text.";
                    return false;
                }
                return TryParseBeat(sb.ToString(), out beat, out error);
            }

            if (obj.ContainsKey("prose") || obj.ContainsKey("choices") || obj.ContainsKey("isEnding"))
                return BeatFrom(obj, out beat, out error);

            error = "The reply had no story text.";
            return false;
        }

        public static bool TryParseBeat(string text, out Beat beat, out string error)
        {
            beat = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                error = "The reply was empty.";
                return false;
            }

            string source = text.Replace("```json", "").Replace("```JSON", "").Replace("```", "");
            int search = 0;
            bool sawOpen = false;
            while (search < source.Length)
            {
                int start = source.IndexOf('{', search);
                if (start < 0) break;
                sawOpen = true;
                string json;
                if (!TrySliceObject(source, start, out json))
                {
                    search = start + 1;
                    continue;
                }
                try
                {
                    Dictionary<string, object> obj = JsonLite.Parse(json) as Dictionary<string, object>;
                    if (obj != null && (obj.ContainsKey("prose") || obj.ContainsKey("choices") || obj.ContainsKey("isEnding")))
                        return BeatFrom(obj, out beat, out error);
                }
                catch (FormatException)
                {
                }
                search = start + 1;
            }

            error = sawOpen
                ? "The story JSON was cut off."
                : "The reply did not contain a story beat.";
            return false;
        }

        static bool BeatFrom(Dictionary<string, object> obj, out Beat beat, out string error)
        {
            beat = new Beat();
            error = null;
            object prose;
            if (obj.TryGetValue("prose", out prose) && prose is string proseText) beat.Prose = proseText;

            object choices;
            if (obj.TryGetValue("choices", out choices) && choices is List<object> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is string choice) beat.Choices.Add(choice);
                }
            }

            object wildcard;
            if (obj.TryGetValue("wildcardPrompt", out wildcard) && wildcard is string wildcardText)
                beat.WildcardPrompt = wildcardText;

            int meter;
            object meterValue;
            if (obj.TryGetValue("meterDelta", out meterValue) && AsInt(meterValue, out meter))
                beat.MeterDelta = meter;

            int health;
            object healthValue;
            if (obj.TryGetValue("healthDelta", out healthValue) && AsInt(healthValue, out health))
                beat.HealthDelta = health;

            object item;
            if (obj.TryGetValue("newItem", out item) && item is string itemText) beat.NewItem = itemText;

            object lore;
            if (obj.TryGetValue("loreFragment", out lore) && lore is string loreText) beat.LoreFragment = loreText;

            object ending;
            if (obj.TryGetValue("isEnding", out ending) && ending is bool flag) beat.IsEnding = flag;

            object reputation;
            if (obj.TryGetValue("reputation", out reputation) && reputation is string title) beat.Reputation = title;

            beat.Normalize();
            return true;
        }

        static bool AsInt(object value, out int number)
        {
            number = 0;
            if (!(value is double)) return false;
            double raw = (double)value;
            if (double.IsNaN(raw) || double.IsInfinity(raw)) return false;
            number = (int)Math.Round(raw, MidpointRounding.AwayFromZero);
            return true;
        }

        static bool TrySliceObject(string text, int start, out string json)
        {
            json = null;
            int depth = 0;
            bool inString = false;
            bool escape = false;
            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (inString)
                {
                    if (escape) escape = false;
                    else if (c == '\\') escape = true;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        json = text.Substring(start, i - start + 1);
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
