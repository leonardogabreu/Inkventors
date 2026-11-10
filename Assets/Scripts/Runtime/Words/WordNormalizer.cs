using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Inkventors.Words
{
    /// <summary>
    /// Turns what the player typed into lookup keys: lower case, no accents,
    /// no punctuation, no leading article, plus singular forms of Portuguese plurals.
    /// "As Árvores" → "arvores", "arvore"; "uma gota d'água" → "gota dagua".
    /// </summary>
    public static class WordNormalizer
    {
        static readonly HashSet<string> Articles = new HashSet<string>
        {
            "o", "a", "os", "as", "um", "uma", "uns", "umas",
        };

        public static string Normalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            string decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            bool lastWasSpace = false;
            foreach (char c in decomposed)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(c);
                if (category == UnicodeCategory.NonSpacingMark) continue;
                if (c == '\'' || c == '’' || c == '-' || c == '.') continue; // d'água → dagua, t-rex → trex
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                    lastWasSpace = false;
                }
                else if (!lastWasSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
            }
            string result = sb.ToString().TrimEnd();

            int firstSpace = result.IndexOf(' ');
            if (firstSpace > 0 && Articles.Contains(result.Substring(0, firstSpace)))
                result = result.Substring(firstSpace + 1);
            return result;
        }

        /// <summary>
        /// Lookup keys to try, most specific first: the normalized text, then
        /// with the first word singularized, then with every word singularized.
        /// </summary>
        public static List<string> Candidates(string text)
        {
            var result = new List<string>();
            string normalized = Normalize(text);
            if (normalized.Length == 0) return result;
            result.Add(normalized);

            string[] parts = normalized.Split(' ');
            foreach (string singular in Singulars(parts[0]))
            {
                parts[0] = singular;
                AddUnique(result, string.Join(" ", parts));
            }

            parts = normalized.Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                var forms = Singulars(parts[i]);
                if (forms.Count > 0) parts[i] = forms[0];
            }
            AddUnique(result, string.Join(" ", parts));
            return result;
        }

        /// <summary>Possible singular forms of an accent-free Portuguese word, most likely first.</summary>
        public static List<string> Singulars(string word)
        {
            var forms = new List<string>();
            if (word.Length < 3 || !word.EndsWith("s")) return forms;

            if (word.EndsWith("oes") || word.EndsWith("aes")) forms.Add(word.Substring(0, word.Length - 3) + "ao"); // leões, pães
            if (word.EndsWith("aos")) forms.Add(word.Substring(0, word.Length - 1));                               // mãos
            if (word.EndsWith("ais") || word.EndsWith("ois") || word.EndsWith("uis"))
                forms.Add(word.Substring(0, word.Length - 2) + "l");                                                  // animais, lençóis
            if (word.EndsWith("eis")) forms.Add(word.Substring(0, word.Length - 3) + "el");                         // papéis
            if (word.EndsWith("is")) forms.Add(word.Substring(0, word.Length - 1) + "l");                           // fuzis → fuzil
            if (word.EndsWith("ns")) forms.Add(word.Substring(0, word.Length - 2) + "m");                           // nuvens
            if (word.EndsWith("res") || word.EndsWith("zes") || word.EndsWith("ses"))
                forms.Add(word.Substring(0, word.Length - 2));                                                        // flores, luzes, meses
            AddUnique(forms, word.Substring(0, word.Length - 1));                                                     // árvores
            return forms;
        }

        static void AddUnique(List<string> list, string value)
        {
            if (!list.Contains(value)) list.Add(value);
        }
    }
}
