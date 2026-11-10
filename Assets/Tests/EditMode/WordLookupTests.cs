using Inkventors.Words;
using NUnit.Framework;
using UnityEngine;

namespace Inkventors.Tests
{
    public class WordLookupTests
    {
        [TestCase("Árvore", "arvore")]
        [TestCase("  a ÁRVORE  ", "arvore")]
        [TestCase("uma gota d'água", "gota dagua")]
        [TestCase("T-Rex", "trex")]
        [TestCase("pé  de   maçã", "pe de maca")]
        [TestCase("", "")]
        public void Normalize_RemovesAccentsArticlesAndPunctuation(string input, string expected)
        {
            Assert.AreEqual(expected, WordNormalizer.Normalize(input));
        }

        [TestCase("arvores", "arvore")]
        [TestCase("leoes", "leao")]
        [TestCase("paes", "pao")]
        [TestCase("maos", "mao")]
        [TestCase("animais", "animal")]
        [TestCase("papeis", "papel")]
        [TestCase("nuvens", "nuvem")]
        [TestCase("flores", "flor")]
        [TestCase("luzes", "luz")]
        public void Singulars_IncludeTheCorrectForm(string plural, string singular)
        {
            CollectionAssert.Contains(WordNormalizer.Singulars(plural), singular);
        }

        [Test]
        public void Library_FindsBySynonymPluralAndAccentVariants()
        {
            var tree = Def("arvore", "Árvore", "árvore", "macieira");
            var drop = Def("gota_dagua", "Gota d'água", "gota", "gota d'água", "água");
            var library = ScriptableObject.CreateInstance<ObjectLibrary>();
            library.objects.Add(tree);
            library.objects.Add(drop);
            library.BuildIndex();

            Assert.IsTrue(library.TryFind("ARVORES", out var found));
            Assert.AreSame(tree, found);
            Assert.IsTrue(library.TryFind("as macieiras", out found));
            Assert.AreSame(tree, found);
            Assert.IsTrue(library.TryFind("gotas d'agua", out found));
            Assert.AreSame(drop, found);
            Assert.IsTrue(library.TryFind("Água", out found));
            Assert.AreSame(drop, found);
            Assert.IsFalse(library.TryFind("nave espacial", out _));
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
