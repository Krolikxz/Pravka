using System;
using System.Linq;

namespace Pravka
{
    internal static partial class Tests
    {
        private static MorphReading FormOf(string word, params string[] features)
        {
            return Morphology.Analyze(word).Single(r => features.All(r.Has));
        }

        private static void InflectionChecks()
        {
            var adjective = FormOf("новая", "ADJF");
            Equal("новый", Morphology.Inflect(adjective, "nomn", "sing", "masc"), "change adjective gender");
            Equal("новое", Morphology.Inflect(adjective, "neut"), "keep adjective number and case");
            Equal("новые", Morphology.Inflect(adjective, "nomn", "plur"), "plural drops gender");
            Equal("новой", Morphology.Inflect(adjective, "datv"), "dative adjective");
            Equal("новая", Morphology.Inflect(FormOf("новые", "ADJF", "nomn"), "sing", "femn"), "back to singular");
            Equal("новому", Morphology.Inflect(FormOf("нового", "ADJF", "masc", "accs"), "datv"),
                "accusative animacy disappears in dative");
            Equal("нового", Morphology.Inflect(adjective, "accs", "masc", "anim"), "animate accusative");
            Equal("новый", Morphology.Inflect(adjective, "accs", "masc", "inan"), "inanimate accusative");
            Equal(null, Morphology.Inflect(adjective, "accs", "masc"), "no guess about animacy");
            Equal(null, Morphology.Inflect(adjective, "sing", "plur"), "conflicting numbers");
            Equal(null, Morphology.Inflect(adjective, "plur", "neut"), "no gender in plural");
            Equal(null, Morphology.Inflect(adjective, "ADJS"), "keep part of speech");
            Equal(null, Morphology.Inflect(adjective, "Supr"), "keep degree");
            Equal(null, Morphology.Inflect(FormOf("лучшая", "Supr"), "masc"), "ambiguous superlative spellings");
            Equal("прочитанные", Morphology.Inflect(FormOf("прочитанная", "PRTF"), "plur"), "passive participle");

            var noun = FormOf("договора", "NOUN", "gent");
            Equal("договору", Morphology.Inflect(noun, "datv"), "dative retains singular");
            Equal("договорам", Morphology.Inflect(FormOf("договоров", "gent"), "datv"), "dative retains plural");
            Equal("договоры", Morphology.Inflect(noun, "plur", "nomn"), "avoid informal variant");
            Equal(null, Morphology.Inflect(noun, "femn"), "fixed noun gender");
            Equal("детям", Morphology.Inflect(FormOf("ребёнок", "NOUN"), "plur", "datv"), "irregular noun");
            Equal("книгой", Morphology.Inflect(FormOf("книга", "NOUN"), "ablt"), "unmarked instrumental ending");

            var verb = FormOf("работает", "VERB");
            Equal("работают", Morphology.Inflect(verb, "3per", "plur"), "present number");
            Equal("работаю", Morphology.Inflect(verb, "1per"), "present person");
            Equal("идём", Morphology.Inflect(FormOf("идёт", "VERB"), "1per", "plur"), "alternation and yo");
            Equal("пойдут", Morphology.Inflect(FormOf("пойдёт", "VERB"), "plur"), "retain future");
            Equal("учатся", Morphology.Inflect(FormOf("учится", "VERB"), "3per", "plur"), "finite reflexive");
            Equal("шла", Morphology.Inflect(FormOf("шли", "past"), "sing", "femn"), "past number and gender");
            Equal("пришли", Morphology.Inflect(FormOf("пришла", "past"), "plur"), "past plural drops gender");
            Equal("сказало", Morphology.Inflect(FormOf("сказал", "past"), "neut"), "retain past");
            Equal("скажите", Morphology.Inflect(FormOf("скажи", "impr"), "plur"), "retain imperative");
            Equal(null, Morphology.Inflect(verb, "past"), "do not change tense");
            Equal(null, Morphology.Inflect(verb, "impr"), "do not change mood");
            Equal(null, Morphology.Inflect(verb, "perf"), "do not change aspect");
            Equal(null, Morphology.Inflect(FormOf("шли", "past"), "sing"), "no inferred singular gender");
            Equal(null, Morphology.Inflect(FormOf("есть", "VERB", "sing"), "1per"), "avoid archaic есмь");
            Equal(null, Morphology.Inflect(FormOf("суть", "Arch"), "plur"), "ignore archaic source");
            Equal(null, Morphology.Inflect(FormOf("победит", "VERB"), "1per"), "avoid hypothetical form");
            Equal(null, Morphology.Inflect(null, "nomn"), "unknown source");
            Equal(null, Morphology.Inflect(verb, "invalid"), "unknown grammeme");
            Equal("вернётся", Morphology.ThirdPerson(FormOf("вернуться", "INFN"), false), "infinitive to singular");
            Equal("вернутся", Morphology.ThirdPerson(FormOf("вернуться", "INFN"), true), "infinitive to plural");
        }
    }
}
