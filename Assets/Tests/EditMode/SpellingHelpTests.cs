using Inkventors.Words;
using NUnit.Framework;
using UnityEngine;

namespace Inkventors.Tests
{
    public class SpellingHelpTests
    {
        SpellingHelp help;

        [SetUp]
        public void SetUp()
        {
            help = new SpellingHelp(new[]
            {
                Def("cachorro", "Cachorro", "cachorro", "cão", "cachorrinho"),
                Def("passaro", "Pássaro", "pássaro", "passarinho"),
                Def("gato", "Gato", "gato"),
                Def("rato", "Rato", "rato"),
                Def("balao", "Balão", "balão"),
                Def("maca", "Maçã", "maçã"),
                Def("gota_dagua", "Gota d'água", "gota d'água", "água"),
                Def("bolo", "Bolo", "bolo"),
                Def("cadeira", "Cadeira", "cadeira"),
                Def("cadela", "Cachorra", "cadela"),
            }, "# animais\npato\nbola\nuso\n");
        }

        [TestCase("caxorro", "cachorro")]
        [TestCase("cachoro", "cachorro")]
        [TestCase("cahcorro", "cachorro")]
        [TestCase("o caxorro", "cachorro")]
        [TestCase("caxorros", "cachorros")]
        [TestCase("cachorinho", "cachorrinho")]
        [TestCase("pasaro", "pássaro")]
        [TestCase("passarro", "pássaro")]
        [TestCase("rto", "rato")]
        [TestCase("ballao", "balão")]
        [TestCase("gatu", "gato")]
        [TestCase("cadera", "cadeira")]
        [TestCase("masa", "maçã")]
        public void Suggest_FindsTheGameWord(string typed, string expected)
        {
            Assert.AreEqual(expected, help.Suggest(typed));
        }

        [TestCase("cachorro")]  // already right
        [TestCase("passaro")]   // right except accents: it is created
        [TestCase("pato")]      // a real word the game does not have
        [TestCase("patos")]
        [TestCase("bola")]
        [TestCase("uso")]
        [TestCase("nave espacial")]
        [TestCase("xyz")]
        [TestCase("ca")]
        public void Suggest_LeavesOtherWordsAlone(string typed)
        {
            Assert.IsNull(help.Suggest(typed));
        }

        [TestCase("passaro", "pássaro")]
        [TestCase("Passaros", "pássaros")]
        [TestCase("um passarinho", null)]
        [TestCase("baloes", "balões")]
        [TestCase("maca", "maçã")]
        [TestCase("gota dagua", "gota d'água")]
        [TestCase("agua", "água")]
        [TestCase("Pássaro", null)]
        [TestCase("cachorro", null)]
        public void Corrected_PutsBackAccents(string typed, string expected)
        {
            Assert.AreEqual(expected, help.Corrected(typed));
        }

        [TestCase("ab", "ba", 1)]
        [TestCase("gato", "gato", 0)]
        [TestCase("rto", "rato", 1)]
        [TestCase("caxorro", "cachorro", 2)]
        public void Distance_CountsSwapsAsOneMistake(string a, string b, int expected)
        {
            Assert.AreEqual(expected, SpellingHelp.Distance(a, b));
        }

        [TestCase("caxoro", "cachorro")]
        [TestCase("casa", "caza")]
        [TestCase("quejo", "queijo", false)]
        [TestCase("jelo", "gelo")]
        [TestCase("papeu", "papel")]
        [TestCase("omem", "homem")]
        [TestCase("leiti", "leite")]
        public void SoundKey_MatchesCommonMixUps(string a, string b, bool same = true)
        {
            Assert.AreEqual(same, SpellingHelp.SoundKey(a) == SpellingHelp.SoundKey(b));
        }

        static ObjectDefinition Def(string id, string displayName, params string[] words)
        {
            var def = ScriptableObject.CreateInstance<ObjectDefinition>();
            def.id = id;
            def.displayName = displayName;
            def.words = words;
            return def;
        }
    }
}
