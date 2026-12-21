using System;
using System.Text;

namespace ShorelandsMods.Core
{
    internal static class TextEscape
    {
        // Text for rich text (chat, tooltips): what TMP parses is replaced as the game's StringExtensions.EscapeTMPText
        // (0.69i) does: '<' '>' by look-alikes, a zero-width space after every '\'. Unlike the game, ' " & stay (TMP
        // reads them only inside a tag, and the fonts lack most look-alikes; a test compares both), and every line break,
        // including the line and paragraph separators TMP breaks at, becomes a space.
        public static string Tmp(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            var sb = new StringBuilder(input.Length + 50);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                switch (c)
                {
                    case '<':
                        sb.Append('˂');
                        break;
                    case '>':
                        sb.Append('˃');
                        break;
                    case '\\':
                        sb.Append(c);
                        if (i + 1 >= input.Length || input[i + 1] != '​')
                            sb.Append('​');
                        break;
                    default:
                        sb.Append(Breaks(c) ? ' ' : c);
                        break;
                }
            }
            return sb.ToString();
        }

        static bool Breaks(char c) => char.IsControl(c) || c == '\u2028' || c == '\u2029';

        // Chat turns ":@N:" into an emote after escaping; a zero-width space after every ':' before '@' stops it.
        public static string Chat(string input)
        {
            string s = Tmp(input);
            return string.IsNullOrEmpty(s) ? s : s.Replace(":@", ":​@");
        }

        // Text for host labels, which draw with rich text and escape sequences off: only line breaks and control
        // characters go (to spaces), so every character shows as typed (Tmp's look-alikes are not in the game's font).
        public static string Plain(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            var sb = new StringBuilder(input.Length);
            foreach (char c in input)
                sb.Append(Breaks(c) ? ' ' : c);
            return sb.ToString();
        }

        // One line of the BepInEx log: tabs kept, every other line break or control character a space, cut at max.
        // total: the length of the text input was cut from, if it was.
        public static string LogLine(string input, int max, long total = -1)
        {
            if (total < 0)
                total = input?.Length ?? 0;
            if (string.IsNullOrEmpty(input))
                return input;
            var sb = new StringBuilder(Math.Min(input.Length, max) + 40);
            for (int i = 0; i < input.Length && i < max; i++)
                sb.Append(input[i] == '\t' || !Breaks(input[i]) ? input[i] : ' ');
            if (total > max)
                sb.Append(" ... (cut: ").Append(total - max).Append(" more characters)");
            return sb.ToString();
        }

        public static string PlainLines(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;
            var lines = input.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
                lines[i] = Plain(lines[i]);
            return string.Join("\n", lines);
        }

        // Text as rich text shows it, without its tags: "<link=item:5:0>[Hoe]</link>" is "[Hoe]". A tag is a '<', at
        // most TagChars without '<' that start with a letter, '/' or '#', and a '>'; anything else stays, as TMP shows
        // it. Inside <noparse> everything stays. Cut to max first, so the work is bounded.
        public static string StripTags(string input, int max)
        {
            if (string.IsNullOrEmpty(input))
                return input ?? "";
            if (input.Length > max)
                input = input.Substring(0, max);
            if (input.IndexOf('<') < 0)
                return input;
            var sb = new StringBuilder(input.Length);
            bool noparse = false;
            int i = 0;
            while (i < input.Length)
            {
                char c = input[i];
                int close = c == '<' ? TagEnd(input, i) : -1;
                if (close < 0)
                {
                    sb.Append(c);
                    i++;
                    continue;
                }
                string tag = input.Substring(i + 1, close - i - 1);
                if (noparse && !tag.Equals("/noparse", StringComparison.OrdinalIgnoreCase))
                    sb.Append(input, i, close + 1 - i);
                else if (tag.Equals("noparse", StringComparison.OrdinalIgnoreCase))
                    noparse = true;
                else if (tag.Equals("/noparse", StringComparison.OrdinalIgnoreCase))
                    noparse = false;
                i = close + 1;
            }
            return sb.ToString();
        }

        const int TagChars = 128;

        // The index of the '>' closing a tag that starts at i, or -1.
        static int TagEnd(string s, int i)
        {
            if (i + 1 >= s.Length || !(char.IsLetter(s[i + 1]) || s[i + 1] == '/' || s[i + 1] == '#'))
                return -1;
            int last = Math.Min(s.Length - 1, i + 1 + TagChars);
            for (int j = i + 1; j <= last; j++)
            {
                if (s[j] == '>')
                    return j;
                if (s[j] == '<')
                    return -1;
            }
            return -1;
        }

        // The game's fonts have no "…".
        public static string Clip(string s, int max) => s.Length <= max ? s : s.Substring(0, max - 3) + "...";
    }
}
