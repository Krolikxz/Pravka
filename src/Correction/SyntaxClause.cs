using System;
using System.Collections.Generic;
using System.Linq;

namespace Pravka
{
    // A small grammar of noun groups and simple subject–predicate clauses.
    // Partial parses are discarded, including any edits proposed so far.
    internal sealed class SyntaxClause
    {
        private static readonly HashSet<string> Pronouns = Words("я ты он она оно мы вы они");
        private static readonly HashSet<string> Collective = Words(
            "большинство меньшинство часть ряд пара половина множество группа масса количество десяток сотня");
        private static readonly HashSet<string> Measures = Words(
            "миг момент секунда минута час сутки день ночь утро вечер неделя месяц год век квартал полугодие " +
            "весна лето осень зима период срок время метр километр шаг путь круг раз " +
            "полгода полмесяца полдня полчаса полминуты полпути выходной праздник каникулы семестр " +
            "понедельник вторник среда четверг пятница суббота воскресенье " +
            "январь февраль март апрель май июнь июль август сентябрь октябрь ноябрь декабрь");
        private static readonly HashSet<string> QuantityVerbs = Words(
            "прибавиться прибавляться убавиться убавляться остаться оставаться хватить хватать " +
            "доставать стать становиться требоваться потребоваться накопиться накопляться");
        private static readonly HashSet<string> Adverbs = Words(
            "сегодня завтра вчера сейчас потом уже скоро часто иногда всегда снова быстро медленно хорошо плохо " +
            "вместе здесь там исправно стабильно успешно автоматически вовремя недавно правильно обычно ежедневно домой " +
            "внимательно регулярно подробно самостоятельно постоянно утром вечером заранее тщательно");
        private static readonly HashSet<string> Auxiliary = Words(
            "быть мочь хотеть любить начать начинать закончить продолжать продолжить перестать должен должный " +
            "решить планировать стараться пытаться собираться уметь научиться");
        private static readonly HashSet<string> Motion = Words(
            "идти ходить ехать ездить бежать пойти поехать прийти приехать вернуться возвращаться лететь");
        private static readonly HashSet<string> Documents = Words(
            "договор закон приказ постановление решение распоряжение устав правило требование документ план " +
            "соглашение график расписание регламент положение инструкция пункт протокол список стандарт условие указ");
        private static readonly string[] Cases = { "nomn", "accs", "gent", "datv", "ablt", "loct" };

        private static HashSet<string> Words(string text) { return new HashSet<string>(text.Split(' ')); }

        private readonly SyntaxWord[] words;
        private int pos;
        internal readonly List<string> Reasons = new List<string>();
        internal string Reason;

        internal SyntaxClause(SyntaxWord[] words) { this.words = words; }
        private bool End { get { return pos >= words.Length; } }
        private SyntaxWord Current { get { return words[pos]; } }
        private bool At(string value) { return !End && Current.Lower == value; }

        private static string Gender(MorphReading f)
        {
            return f.Has("masc") ? "masc" : f.Has("femn") ? "femn" : f.Has("neut") ? "neut" : null;
        }

        private static bool Agrees(MorphReading modifier, MorphReading noun)
        {
            return noun.Has("plur") ? modifier.Has("plur") :
                modifier.Has("sing") && Gender(noun) != null && modifier.Has(Gender(noun));
        }

        private static MorphReading Noun(SyntaxWord word, string grammaticalCase)
        {
            var forms = word.Forms.Where(f => f.Has("NOUN") && f.Has(grammaticalCase) && !f.Proper &&
                !f.Has("Fixd") && ((!f.Has("ms-f") && !f.Has("Ms-f")) ||
                    (grammaticalCase == "nomn" && f.Has("plur")))).ToArray();
            if (forms.Length == 0) return null;
            var first = forms[0];
            if (forms.Any(f => f.Lemma != first.Lemma || Gender(f) != Gender(first) ||
                f.Has("plur") != first.Has("plur") || f.Has("anim") != first.Has("anim"))) return null;
            return first;
        }

        private bool Attribute(SyntaxWord modifier, SyntaxWord head, MorphReading noun)
        {
            var forms = modifier.Forms.Where(f => f.Has("ADJF") && f.Has("nomn") && !f.Proper &&
                (!f.Has("Apro") || f.Has("Poss") || f.Lemma == "наш" || f.Lemma == "ваш" ||
                    f.Lemma == "мой" || f.Lemma == "твой") &&
                !f.Has("Anum") && !f.Has("Subx")).ToArray();
            if (forms.Length == 0 || modifier.Forms.Any(f => f.Has("VERB") || f.Has("NPRO"))) return false;
            modifier.Describe("Определение", "Относится к слову «" + head.Text + "».");
            if (forms.Any(f => Agrees(f, noun))) return true;
            // A valid oblique case or personal gender («опытная врач»)
            // must not be rewritten as a nominative phrase.
            if (noun.Has("anim") || modifier.Forms.Any(a => a.Has("ADJF") && head.Forms.Any(n =>
                n.Has("NOUN") && Agrees(a, n) && Cases.Any(c => a.Has(c) && n.Has(c))))) return false;
            if (noun.Has("sing") && Gender(noun) == null) return false;
            string[] target = noun.Has("plur") ? new[] { "nomn", "plur" } : new[] { "nomn", "sing", Gender(noun) };
            if (!modifier.Change(forms, target)) return false;
            Reasons.Add("Определение «" + modifier.Replacement + "» согласуется со словом «" + head.Text + "».");
            return true;
        }

        private void AdverbsInSequence()
        {
            while (!End && Adverbs.Contains(Current.Lower) && Current.Forms.Any(f => f.Has("ADVB")))
            {
                Current.Describe("Обстоятельство", "Уточняет время, место или способ действия.");
                pos++;
            }
        }

        private bool Predicate(SyntaxWord head, MorphReading subject, SyntaxWord predicate, MorphReading[] forms)
        {
            bool plural = subject.Has("plur");
            string person = subject.Has("1per") ? "1per" : subject.Has("2per") ? "2per" : "3per";
            bool gender = forms[0].Has("past") || forms[0].Has("ADJS") || forms[0].Has("PRTS");
            predicate.Describe("Сказуемое", "Связано с подлежащим «" + head.Text + "».");
            if (forms.Any(f => f.Has("plur") == plural && (gender ?
                plural || Gender(subject) == null || f.Has(Gender(subject)) : f.Has(person)))) return true;
            if (predicate.Forms.Length != forms.Length || forms.Any(f => f.Lemma != forms[0].Lemma ||
                f.PartOfSpeech != forms[0].PartOfSpeech || f.Has("past") != forms[0].Has("past"))) return false;
            if (subject.Has("NOUN") && (forms.Any(f => f.Has("1per") || f.Has("2per")) ||
                (gender && !plural && subject.Has("anim")))) return false;
            if (gender && !plural && Gender(subject) == null) return false;
            string[] target = gender ? (plural ? new[] { "plur" } : new[] { "sing", Gender(subject) }) :
                new[] { plural ? "plur" : "sing", person };
            if (!predicate.Change(forms, target)) return false;
            string rule = forms[0].Has("plur") != plural ? (plural ? "множественное число" : "единственное число") :
                gender ? (subject.Has("femn") ? "женский род" : subject.Has("masc") ? "мужской род" : "средний род") :
                person.Substring(0, 1) + "-е лицо";
            Reasons.Add("Подлежащее «" + head.Text + "» задаёт форму сказуемого (" + rule + ").");
            return true;
        }

        private bool Place(SyntaxWord predicate, MorphReading[] verbs, bool afterObject = false)
        {
            if (words.Length - pos < 2 || words.Length - pos > 3) return false;
            var prep = words[pos++];
            SyntaxWord modifier = pos + 2 == words.Length ? words[pos++] : null;
            var head = words[pos++];
            bool movement = verbs.All(f => Motion.Contains(f.Lemma));
            if (!movement && !afterObject && !verbs.All(f => f.Lemma == "жить" || f.Lemma == "работать" ||
                f.Lemma == "учиться" || f.Lemma == "находиться" || f.Lemma == "играть")) return false;
            string expected = movement ? "accs" : "loct";
            var noun = Noun(head, expected);
            if (noun == null && !movement) noun = Noun(head, "loc2");
            if (noun == null || !noun.Has("inan")) return false;
            if (modifier != null)
            {
                if (!modifier.Forms.Any(f => f.Has("ADJF") && f.Has(expected) && Agrees(f, noun))) return false;
                modifier.Describe("Определение", "Относится к слову «" + head.Text + "».");
            }
            prep.Describe("Предлог", "Связывает «" + head.Text + "» и «" + predicate.Text + "».");
            head.Describe("Обстоятельство", movement ? "Указывает направление движения." : "Указывает место действия.");
            return true;
        }

        private bool Complement(SyntaxWord predicate, MorphReading[] forms)
        {
            AdverbsInSequence();
            if (End) return true;
            if (forms.All(f => f.Lemma == "стать") && Current.Forms.Any(f => f.Has("COMP")))
            {
                Current.Describe("Сказуемое", "Именная часть сказуемого со связкой «" + predicate.Text + "».");
                return pos + 1 == words.Length;
            }
            if (forms.All(f => Auxiliary.Contains(f.Lemma)) && Current.Forms.Any(f => f.Has("INFN")))
            {
                var action = Current.Forms.Where(f => f.Has("INFN")).ToArray();
                if (forms[0].Lemma == "быть" && !action.All(f => f.Has("impf"))) return false;
                Current.Describe("Сказуемое", "Инфинитив при слове «" + predicate.Text + "».");
                predicate = words[pos++];
                forms = action;
            }
            AdverbsInSequence();
            if (End) return true;
            if (At("согласно")) return DativeGroup() && End;
            if (At("в") || At("на")) return Place(predicate, forms);
            if (!forms.Any(f => f.Has("tran") && (f.Has("VERB") || f.Has("INFN"))) ||
                !DirectObject(predicate)) return false;
            AdverbsInSequence();
            return End || ((At("в") || At("на")) && Place(predicate, forms, true));
        }

        private bool DirectObject(SyntaxWord predicate)
        {
            int first = pos;
            while (pos + 1 < words.Length && Current.Forms.Any(f => f.Has("ADJF") && f.Has("accs")) &&
                !Current.Forms.Any(f => f.Has("NOUN") || f.Has("NPRO") || f.Has("VERB"))) pos++;
            var noun = Noun(Current, "accs");
            if (noun == null) return false;
            for (int i = first; i < pos; i++)
            {
                var modifier = words[i];
                if (!modifier.Forms.Any(f => f.Has("ADJF") && f.Has("accs") && Agrees(f, noun))) return false;
                modifier.Describe("Определение", "Относится к слову «" + Current.Text + "».");
            }
            Current.Describe("Дополнение", "Зависит от слова «" + predicate.Text + "». Винительный падеж.");
            pos++;
            return true;
        }

        // «Согласно» can also be an adverb. Restrict changes to nouns
        // denoting a rule or document and retain any valid dative reading.
        private bool DativeGroup()
        {
            Current.Describe("Предлог", "Требует дательного падежа.");
            pos++;
            if (End) return false;
            SyntaxWord attribute = null;
            if (pos + 1 < words.Length && Current.Forms.Any(f => f.Has("ADJF") &&
                (f.Has("gent") || f.Has("datv"))) && words[pos + 1].Forms.Any(f => f.Has("NOUN") &&
                Documents.Contains(f.Lemma))) attribute = words[pos++];
            var head = words[pos++];
            var forms = head.Forms.Where(f => f.Has("NOUN") && f.Has("inan") && !f.Proper &&
                Documents.Contains(f.Lemma)).ToArray();
            bool dative = forms.Any(f => f.Has("datv"));
            string sourceCase = dative ? "datv" : "gent";
            var sources = forms.Where(f => f.Has(sourceCase)).ToArray();
            if (sources.Length == 0 || sources.Any(f => f.Lemma != sources[0].Lemma ||
                f.Has("plur") != sources[0].Has("plur"))) return false;
            if (attribute != null)
            {
                var modifiers = attribute.Forms.Where(f => f.Has("ADJF") && f.Has(sourceCase) &&
                    Agrees(f, sources[0])).ToArray();
                if (modifiers.Length == 0 || (!dative && !attribute.Change(modifiers, "datv"))) return false;
                attribute.Describe("Определение", "Относится к слову «" + head.Text + "».");
            }
            if (!dative)
            {
                if (head.Forms.Any(f => f.Has("datv")) || !head.Change(sources, "datv")) return false;
                Reasons.Add("После предлога «согласно» нужен дательный падеж.");
            }
            head.Describe("Существительное", "Зависит от предлога «согласно». " +
                (dative ? "Дательный падеж." : "Здесь употреблён родительный падеж."));
            if (!End && pos + 1 == words.Length && Noun(Current, "gent") != null && !Current.Forms.Any(f => f.Has("VERB")))
            {
                Current.Describe("Определение", "Уточняет слово «" + head.Text + "». Родительный падеж.");
                pos++;
            }
            return true;
        }

        internal bool Parse(bool reported = false)
        {
            if (At("согласно"))
            {
                if (!DativeGroup()) return false;
                if (End) return true;
            }
            AdverbsInSequence();
            if (End) return false;
            SyntaxWord modifier = null;
            if (pos + 1 < words.Length && Current.Forms.Any(f => f.Has("ADJF") && f.Has("nomn")) &&
                Noun(words[pos + 1], "nomn") != null) modifier = words[pos++];
            var head = words[pos++];
            bool pronoun = Pronouns.Contains(head.Lower);
            var subject = pronoun ? head.Forms.FirstOrDefault(f => f.Has("NPRO") && f.Has("nomn")) : Noun(head, "nomn");
            if (subject == null || Collective.Contains(subject.Lemma) ||
                (!pronoun && head.Forms.Any(f => f.Has("ADVB") || f.Has("VERB") || f.Has("PREP") || f.Has("PRED") ||
                    f.Has("PRCL") || f.Has("CONJ") || (reported && (!f.Has("NOUN") || !f.Has("nomn") || f.Proper)))))
                return false;
            if (modifier != null && !Attribute(modifier, head, subject)) return false;
            if (End)
            {
                if (modifier == null) return false;
                head.Describe("Существительное", "Главное слово словосочетания.");
                return true;
            }
            head.Describe("Подлежащее", "Именительный падеж, " +
                (subject.Has("plur") ? "множественное число." : "единственное число."));
            AdverbsInSequence();
            if (!pronoun && ((Measures.Contains(subject.Lemma) && head.Forms.Any(f => f.Has("accs"))) ||
                (At("не") && head.Forms.Any(f => f.Has("gent")))))
            {
                // «Год работали» expresses duration. «Оплаты не требуется»
                // can have a genitive object and no grammatical subject.
                Reason = "Нельзя уверенно определить, является ли «" + head.Text + "» подлежащим.";
                return false;
            }
            if (At("не"))
            {
                Current.Describe("Частица", "Отрицает действие или признак.");
                pos++;
            }
            if (End) return false;
            var predicate = words[pos++];
            var finite = predicate.Forms.Where(f => (f.Has("VERB") && f.Has("indc") && !f.Has("Impe")) ||
                f.Has("ADJS") || f.Has("PRTS")).ToArray();
            if (finite.Length == 0) return false;
            // «Работы прибавилось» has a genitive, not a plural subject.
            if (!pronoun && head.Forms.Any(f => f.Has("gent")) &&
                finite.Any(f => f.Has("sing") && QuantityVerbs.Contains(f.Lemma))) return false;
            if (!End && Current.Forms.Any(f => f.Has("INFN")) && finite.Any(f => f.Has("VERB") && Auxiliary.Contains(f.Lemma)))
                finite = finite.Where(f => f.Has("VERB") && Auxiliary.Contains(f.Lemma)).ToArray();
            // «Сервер перезагрузили» and «Книги читают» may start with
            // an object. Do not silently force subject-first word order.
            // In «Проект будут проверять» the infinitive, not the auxiliary,
            // takes the accusative object. Allow intervening adverbs.
            if (!pronoun && head.Forms.Any(f => f.Has("accs")) &&
                (finite.Any(f => f.Has("tran") && f.Has("VERB")) ||
                (finite.Any(f => Auxiliary.Contains(f.Lemma)) &&
                    words.Skip(pos).Any(w => w.Forms.Any(f => f.Has("INFN") && f.Has("tran"))))))
            {
                Reason = "«" + head.Text + "» может быть подлежащим или дополнением. Для выбора не хватает контекста.";
                return false;
            }
            if (!Predicate(head, subject, predicate, finite)) return false;
            return Complement(predicate, finite);
        }
    }
}
