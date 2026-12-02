using System;
using System.Collections.Generic;
using System.Text;

namespace Inkventors.Words
{
    /// <summary>
    /// Spelling help for the notebook. A word that is almost right ("caxorro") gets the right
    /// spelling as a hint, but nothing is created until the player types it correctly. A word found
    /// without its accents ("passaro") still works, and its written form ("pássaro") is shown.
    /// Real words the game cannot create yet (from the common words list) are never "corrected".
    /// </summary>
    public class SpellingHelp
    {
        struct Spelling
        {
            public string written;
            public string sound;
        }

        // Normalized word → how it is written, for every word that creates something.
        readonly Dictionary<string, Spelling> words = new Dictionary<string, Spelling>();
        // Normalized single word → written form, for words with accents, ç, apostrophes or hyphens.
        readonly Dictionary<string, string> marked = new Dictionary<string, string>();
        readonly HashSet<string> known = new HashSet<string>();

        public SpellingHelp(IEnumerable<ObjectDefinition> objects, string commonWords)
        {
            foreach (var def in objects)
            {
                if (def == null || !def.spawnable) continue;
                Add(def.displayName);
                if (def.words != null) foreach (var word in def.words) Add(word);
            }
            if (commonWords == null) return;
            foreach (var line in commonWords.Split('\n'))
            {
                string key = WordNormalizer.Normalize(line);
                if (key.Length > 0 && !line.TrimStart().StartsWith("#")) known.Add(key);
            }
        }

        void Add(string word)
        {
            if (string.IsNullOrWhiteSpace(word)) return;
            string written = word.Trim().ToLowerInvariant();
            string key = WordNormalizer.Normalize(written);
            if (key.Length == 0) return;
            if (!words.ContainsKey(key))
                words[key] = new Spelling { written = written, sound = SoundKey(WordNormalizer.Normalize(written.Replace('ç', 's'))) };
            foreach (var token in written.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string plain = WordNormalizer.Normalize(token);
                if (plain.Length > 0 && plain != token && !marked.ContainsKey(plain)) marked[plain] = token;
            }
        }

        /// <summary>
        /// The game word <paramref name="typed"/> was probably meant to be ("caxorros" → "cachorros"),
        /// or null when it is already a game word, a real word the game does not have, or too far off.
        /// </summary>
        public string Suggest(string typed)
        {
            var forms = WordNormalizer.Candidates(typed);
            if (forms.Count == 0 || forms[0].Length < 3) return null;
            foreach (var form in forms)
                if (words.ContainsKey(form) || known.Contains(form)) return null;

            string best = null;
            float bestScore = float.MaxValue;
            bool plural = false;
            for (int i = 0; i < forms.Count; i++)
            {
                string form = forms[i];
                string sound = SoundKey(form);
                int limit = form.Length <= 4 ? 1 : form.Length <= 8 ? 2 : 3;
                foreach (var pair in words)
                {
                    // Sounding the same ("caxoro", "cachorro") counts as half a mistake.
                    float score = Math.Min(Distance(form, pair.Key), Distance(sound, pair.Value.sound) + 0.5f);
                    if (score > limit) continue;
                    // Letters left out are the likeliest mistake: "cadera" is cadeira, not cadela.
                    if (IsSubsequence(form, pair.Key)) score -= 0.25f;
                    if (score >= bestScore) continue;
                    bestScore = score;
                    best = pair.Value.written;
                    plural = i > 0;
                }
            }
            if (best == null) return null;
            return plural ? Plural(best) : best;
        }

        /// <summary>
        /// <paramref name="typed"/> with its accents put back ("passaros" → "pássaros"), or null when
        /// it is already written right or has no word with accents.
        /// </summary>
        public string Corrected(string typed)
        {
            if (string.IsNullOrWhiteSpace(typed)) return null;
            var tokens = typed.Trim().ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            string original = string.Join(" ", tokens);
            for (int i = 0; i < tokens.Length; i++) tokens[i] = Marked(tokens[i]);
            string corrected = string.Join(" ", tokens);
            return corrected == original ? null : corrected;
        }

        string Marked(string token)
        {
            string plain = WordNormalizer.Normalize(token);
            if (marked.TryGetValue(plain, out var written)) return written;
            if (plain.EndsWith("s") && marked.TryGetValue(plain.Substring(0, plain.Length - 1), out written))
                return written + "s";                                                         // pássaros
            if (plain.EndsWith("oes") && marked.TryGetValue(plain.Substring(0, plain.Length - 3) + "ao", out written)
                && written.EndsWith("ão"))
                return written.Substring(0, written.Length - 2) + "ões";                     // balões
            return token;
        }

        static bool IsSubsequence(string part, string whole)
        {
            int i = 0;
            foreach (char c in whole)
                if (i < part.Length && part[i] == c) i++;
            return i == part.Length;
        }

        static string Plural(string written)
        {
            if (written.Contains(" ")) return written;
            if (written.EndsWith("ão")) return written.Substring(0, written.Length - 2) + "ões";
            char last = written[written.Length - 1];
            return "aeiouáéíóú".IndexOf(last) >= 0 ? written + "s" : written;
        }

        /// <summary>
        /// Edit distance where swapping two neighbor letters counts as one mistake
        /// (optimal string alignment).
        /// </summary>
        public static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
            return d[a.Length, b.Length];
        }

        /// <summary>
        /// How a normalized Portuguese word sounds, so the usual mix-ups write the same:
        /// ch/x, s/ss/z/c/ç, c/qu/k, g/j, r/rr, silent h, l/u at the end of a syllable,
        /// lh/li, nh/ni, final e/i and o/u, doubled letters.
        /// </summary>
        public static string SoundKey(string word)
        {
            var sb = new StringBuilder(word.Length);
            for (int i = 0; i < word.Length; i++)
            {
                char c = word[i];
                char next = i + 1 < word.Length ? word[i + 1] : '\0';
                bool soft = next == 'e' || next == 'i';
                switch (c)
                {
                    case 'c' when next == 'h': sb.Append('x'); i++; break;
                    case 's' when next == 'h': sb.Append('x'); i++; break;
                    case 'l' when next == 'h': sb.Append("li"); i++; break;
                    case 'n' when next == 'h': sb.Append("ni"); i++; break;
                    case 'q' when next == 'u': sb.Append('k'); i++; break;
                    case 'g' when next == 'u' && i + 2 < word.Length && (word[i + 2] == 'e' || word[i + 2] == 'i'):
                        sb.Append('g'); i++; break;
                    case 's' when next == 'c' && i + 2 < word.Length && (word[i + 2] == 'e' || word[i + 2] == 'i'):
                        break;                                                                // nascer: the s is silent
                    case 'c': sb.Append(soft ? 's' : 'k'); break;
                    case 'g': sb.Append(soft ? 'j' : 'g'); break;
                    case 'z': sb.Append('s'); break;
                    case 'h': break;
                    case 'y': sb.Append('i'); break;
                    case 'w': sb.Append('u'); break;
                    case 'l' when next == '\0' || next == ' ' || "aeiou".IndexOf(next) < 0: sb.Append('u'); break;
                    case 'm' when next != '\0' && next != ' ' && "aeiou".IndexOf(next) < 0: sb.Append('n'); break;
                    case 'e' when next == '\0' || next == ' ': sb.Append('i'); break;
                    case 'o' when next == '\0' || next == ' ': sb.Append('u'); break;
                    default: sb.Append(c); break;
                }
            }
            // Doubled sounds (rr, ss, uu from "papeu"/"papel") count once.
            var result = new StringBuilder(sb.Length);
            foreach (char c in sb.ToString())
                if (result.Length == 0 || result[result.Length - 1] != c || c == ' ') result.Append(c);
            return result.ToString();
        }
    }
}
