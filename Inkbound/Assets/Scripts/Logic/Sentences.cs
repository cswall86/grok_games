using System.Collections.Generic;
using System.Text;

namespace Inkbound
{
    public static class ProseLines
    {
        public static List<string> Split(string text)
        {
            var output = new List<string>();
            if (string.IsNullOrEmpty(text)) return output;
            var buf = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                buf.Append(text[i]);
                char c = text[i];
                if (c != '.' && c != '!' && c != '?') continue;
                bool atEnd = i + 1 >= text.Length;
                char next = atEnd ? '\0' : text[i + 1];
                if (!atEnd && next != ' ' && next != '\n') continue;
                string piece = buf.ToString().Trim();
                if (piece.Length > 0) output.Add(piece);
                buf.Length = 0;
                if (!atEnd && next == ' ') i++;
            }
            string rest = buf.ToString().Trim();
            if (rest.Length > 0) output.Add(rest);
            return output;
        }
    }
}
