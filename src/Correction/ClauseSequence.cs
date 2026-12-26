using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Pravka
{
    internal sealed partial class ClausePunctuation
    {
        private const string Main = "Главная часть", Dependent = "Придаточная часть";

        // A part may resume after an insertion. Keep its two pieces together
        // in the dialog while recording punctuation in source order.
        private sealed class Part
        {
            internal string Role, Detail, Marker;
            internal int Head = -1;
            internal readonly StringBuilder Phrase = new StringBuilder();
        }

        private sealed class Pending
        {
            internal int Marker, Head = -1;
            internal Part Parent;
            internal bool ContinuesDependent;
        }

        private readonly List<Part> parts = new List<Part>();
        private readonly Stack<Pending> pending = new Stack<Pending>();
        private readonly SortedSet<int> commas = new SortedSet<int>();
        private Part current;
        private int start, predicate = -1;

        // Check the two subjects before opening a relative clause or reported
        // speech. A trailing time/condition clause can belong to both subjects.
        private int Coordination(int end)
        {
            if (start != 0 || current.Role != Main || text.Contains("?")) return -1;
            bool reported = At(end) == "что";
            if (end < count && !reported && !words[end].Forms.Any(f => f.Lemma == "который")) return -1;
            int and = -1;
            for (int i = 0; i < end; i++)
            {
                if (At(i) == "и")
                {
                    if (and >= 0) return -1;
                    and = i;
                }
                else if (Comma(i)) return -1;
                // «Я думаю и он считает, что…» has a shared complement.
                // «Я проверил домашку» already has its own direct object.
                if (reported && and < 0 && words[i].Forms.Any(f => Reporting.Contains(f.Lemma)) &&
                    !(Has(i, "tran") && Has(i + 1, "NOUN") && Has(i + 1, "accs"))) return -1;
            }
            if (and < 2 || and + 2 >= end || !SubjectFirst(0, and)) return -1;
            return SubjectFirst(and + 1, end, true) ||
                (InvertedClause(and + 1) && !Pair(SubjectHead(0), and + 1)) ? and : -1;
        }

        private void FinishPart(int end)
        {
            if (start >= end) return;
            int and = Coordination(end);
            if (and >= 0)
            {
                current.Role = "Первая часть";
                current.Detail = "Есть собственные подлежащее и сказуемое.";
                current.Phrase.Append(text, 0, Offset(and));
                commas.Add(and);
                start = and;
                current = new Part { Role = "Вторая часть", Detail = "Союз «и» соединяет две основы." };
                parts.Add(current);
            }
            int until = end == count ? text.TrimEnd('.', '!', '?', '…').Length : Offset(end);
            if (current.Phrase.Length != 0) current.Phrase.Append(" … ");
            current.Phrase.Append(text, words[start].Start, until - words[start].Start);
        }

        private void Begin(int position, Part part, bool comma)
        {
            if (current != null) FinishPart(position);
            if (comma) commas.Add(position);
            if (part.Phrase.Length == 0) parts.Add(part);
            current = part;
            start = position;
            predicate = -1;
        }

        private bool Coordinator(int i)
        {
            return At(i) == "и" || At(i) == "или" || At(i) == "либо";
        }

        // «Открыто» can be an adverb («он открыто говорил») or a short
        // participle («что окно открыто»). Require a separate, agreeing
        // subject inside the complement. «Что» itself can be a pronoun.
        private bool ReportedParticiple(int i)
        {
            int left = i - 1;
            while (i - left <= 2 && !Comma(left + 1) &&
                (At(left) == "не" || At(left) == "уже" || At(left) == "ещё" || At(left) == "еще")) left--;
            if (At(left) == "всё" && (At(left + 1) == "ещё" || At(left + 1) == "еще") &&
                At(left - 1) != "что" && !Comma(left + 1)) left--;
            if (Comma(left + 1)) return false;
            if (At(left) == "что")
                return !Comma(i + 1) && Has(i + 1, "NOUN") && Pair(i + 1, i);
            if (Comma(left) || (Has(i, "neut") && !Has(left, "neut")) || !Pair(left, i)) return false;
            if (At(left - 1) == "что") return true;
            return At(left - 2) == "что" && !Comma(left - 1) && words[left - 1].Forms.Any(
                f => f.Has("ADJF") && f.Has("nomn") && NounAgrees(left, f, true));
        }

        private bool IsPredicate(int i, bool infinitive)
        {
            if (Verb(i) || (infinitive && Has(i, "INFN")) || Has(i, "PRED") ||
                Predicatives.Contains(At(i)) || (At(i) == "рядом" && Has(i - 1, "NPRO")) ||
                (At(i) == "есть" && Has(i + 1, "nomn"))) return true;
            if (!Has(i, "PRTS") && !Has(i, "ADJS")) return false;
            if (!Has(i, "ADVB") && (Pair(i - 1, i) || Pair(i + 1, i))) return true;
            return Has(i, "PRTS") && ReportedParticiple(i);
        }

        private bool HasClause(int from, bool infinitive)
        {
            for (int j = from; j < count; j++)
            {
                if (IsPredicate(j, infinitive)) return true;
                if (j > from && (At(j) == "что" || Initial.Contains(At(j)))) break;
            }
            return false;
        }

        private bool IndirectAllowed(int i)
        {
            if (At(i) == "как" && (At(i + 1) == "будто" || At(i + 1) == "раз" || At(i + 1) == "есть" ||
                At(i + 1) == "ни" || At(i + 1) == "минимум" || At(i + 1) == "максимум" ||
                At(i + 1) == "если")) return false;
            if (At(i) == "что" && (At(i - 1) == "то" || At(i - 1) == "всё" || At(i - 1) == "все")) return true;
            if (At(i - 1) == "том" || Predicatives.Contains(At(i - 1))) return true;
            if (At(i) == "где" && (At(i - 1) == "там" || At(i - 1) == "туда" || Has(i - 1, "NOUN"))) return true;
            if (At(i) == "куда" && At(i - 1) == "туда") return true;
            if (At(i) == "откуда" && At(i - 1) == "оттуда") return true;
            if (At(i) == "почему" && words[i - 1].Forms.Any(f => f.Lemma == "причина")) return true;
            if (current.Marker != null && Indirect.Contains(current.Marker) &&
                (current.Marker == At(i) || (current.Marker != "что" && At(i) != "что" && At(i) != "как"))) return true;
            for (int j = i - 1; j >= start; j--)
                if (Verb(j) || Has(j, "INFN"))
                    return words[j].Forms.Any(f => Reporting.Contains(f.Lemma));
            return false;
        }

        // «Когда я понял, что поезд ушёл, я вернулся» keeps the first
        // dependency open while scanning the clause introduced by «что».
        private bool MainBegins(int i, Pending waiting)
        {
            if (At(i) == "то" && At(i + 1) == "что") return false;
            if (At(waiting.Marker) == "если" && (At(i) == "то" || At(i) == "тогда"))
                return HasClause(i + 1, false);
            if (Joined.Contains(At(i)) && At(i) != "не") return false;
            if (Comma(i) && HasClause(i, false)) return true;
            if (Has(i - 1, "PREP") || Has(i - 1, "CONJ") || Joined.Contains(At(i - 1))) return false;
            if (SubjectHead(i - 1) == i) return false;
            if (Coordinator(i - 2) && (Has(i - 1, "ADVB") || At(i - 1) == "не" || Pair(i - 1, i))) return false;
            // «Когда я получил аппрув, начался созвон». Both nouns agree
            // with «начался», but the first can be the object of «получил».
            if (predicate == i - 1 && Has(predicate, "tran") && Has(i, "accs") && Has(i, "NOUN")) return false;
            if (Has(i - 2, "tran") && Has(i - 1, "accs") && Has(i - 1, "NOUN") && InvertedClause(i)) return true;
            if (At(i) == "не" && Verb(i + 1) && Has(i + 1, "impr") && !Has(i + 1, "NOUN")) return true;
            return SubjectFirst(i, count) || (Verb(i) && !Has(i, "NOUN") &&
                (Has(i, "impr") || Has(i, "1per") || Has(i, "2per")));
        }

        private bool Resume(int i, ref bool statement)
        {
            if (pending.Count == 0 || predicate < 0 || predicate >= i) return false;
            var waiting = pending.Peek();
            if (waiting.Head >= 0)
            {
                if (!Pair(waiting.Head, i) || Has(i - 1, "PREP") || Has(i, "ADVB") ||
                    Coordinator(i - 1) || At(i - 1) == "но" || At(i - 1) == "а" ||
                    (words[i - 1].Forms.Any(f => f.Lemma == "быть") && !Verb(i))) return false;
                Begin(PredicateStart(predicate, i), waiting.Parent, true);
                predicate = i;
            }
            else
            {
                if (!MainBegins(i, waiting)) return false;
                if (waiting.Parent == null)
                {
                    statement = true;
                    Begin(i, new Part { Role = waiting.ContinuesDependent ? Dependent : Main,
                        Detail = "Начинается после придаточной части." }, true);
                }
                else
                {
                    bool paired = At(i) == "то" && At(waiting.Marker) == "если";
                    if (!paired) commas.Add(waiting.Marker);
                    waiting.Parent.Detail = paired ? "Перед «то» ставится запятая, между союзами её нет." :
                        "Вложенная придаточная часть выделяется с двух сторон.";
                    Begin(i, waiting.Parent, true);
                }
            }
            pending.Pop();
            return true;
        }

        private bool Relative(int which)
        {
            if (At(which) == "который" && (At(which + 1) == "раз" || At(which + 1) == "день" ||
                At(which + 1) == "год" || At(which + 1) == "час" || At(which + 1) == "месяц")) return false;
            int open = Has(which - 1, "PREP") ? which - 1 : which;
            bool joined = Coordinator(open - 1) && current.Head >= 0;
            int head = joined ? current.Head : open - 1;
            if (head < 0 || open <= start || Has(head, "PRCL") || (open != which && Comma(which)) ||
                !words[which].Forms.Any(w => w.Lemma == "который" && NounAgrees(head, w, false)) ||
                !HasClause(which + 1, false)) return false;
            if (!joined && predicate < 0 && Has(head, "nomn"))
                pending.Push(new Pending { Head = head, Parent = current });
            Begin(joined ? open - 1 : open, new Part { Role = Dependent, Head = head,
                Detail = "Относится к слову «" + words[head].Text + "»." }, !joined);
            return true;
        }

        private bool OpenClause(int i, int length)
        {
            string marker = At(i);
            int right = i + Math.Max(1, length);
            bool joined = Coordinator(i - 1) && current.Role == Dependent;
            bool contrast = (At(i - 1) == "а" || At(i - 1) == "но") && (marker == "если" || marker == "когда");
            bool nested = i == start + 1 && (current.Marker == "что" || current.Marker == "чтобы") &&
                (marker == "если" || marker == "когда" || marker == "пока" || marker == "хотя" ||
                    (length > 1 && (At(right - 1) == "как" || At(right - 1) == "только")));
            if (!nested && (predicate < 0 || (!joined && !contrast && Joined.Contains(At(i - 1))))) return false;
            if (marker == "пока" && (At(predicate) == "давай" || At(predicate) == "давайте")) return false;
            if (length == 0 && !joined && !IndirectAllowed(i)) return false;
            if (At(right) == "угодно" || At(right) == "попало") return false;
            bool nominal = marker == "кто" && Has(right, "NPRO") && Has(right, "nomn");
            if (!nominal && !HasClause(right, At(right - 1) == "чтобы" || marker == "прежде" ||
                (length == 0 && (marker != "что" || Has(right, "INFN"))))) return false;
            int split = joined || contrast ? i - 1 : i;
            if (marker == "так" && predicate >= 0 && words[predicate].Forms.Any(f => f.Lemma == "сделать" ||
                f.Lemma == "делать" || f.Lemma == "поступить" || f.Lemma == "поступать"))
            {
                if (!Has(right, "NPRO") || !Has(right, "nomn")) return false;
                split++;
            }
            if (nested) pending.Push(new Pending { Marker = i, Parent = current });
            if (contrast) pending.Push(new Pending { Marker = i, ContinuesDependent = current.Role == Dependent });
            // An intervening dependent clause can end directly before the
            // conjunction linking two outer clauses: «что …, когда …, и что …».
            bool closesInner = joined && marker != current.Marker &&
                (marker == "что" || marker == "как" || marker == "чтобы") &&
                parts.Any(p => p.Marker == marker) && (current.Head >= 0 ||
                    current.Marker == "когда" || current.Marker == "если" || current.Marker == "пока");
            string connector = text.Substring(words[i].Start, Offset(right) - words[i].Start);
            Begin(split, new Part { Role = Dependent, Marker = marker,
                Detail = joined ? "Однородная часть присоединена союзом «" + words[i - 1].Text + "»." :
                    "Придаточную часть вводит «" + connector + "»." }, (!joined && !nested) || closesInner);
            if (nominal) predicate = right;
            return true;
        }

        // A final complement in «Я знаю, что программа работает» is a
        // continuous clause. Reuse its original tokens and offsets. Never
        // parse an arbitrary substring following the word «что».
        private void ReportedAgreement(SentenceReport report, Settings settings)
        {
            int size = count - start - 1;
            if (parts.Count != 2 || parts[0].Role != Main || current.Role != Dependent ||
                current.Marker != "что" || At(start) != "что" || commas.Count != 1 || !commas.Contains(start) ||
                size < 2 || size > 6 || predicate < start + 2 || !Verb(predicate)) return;
            if (!Predicatives.Contains(At(start - 1)) && (!Verb(start - 1) ||
                !words[start - 1].Forms.Any(f => f.Has("indc") && Reporting.Contains(f.Lemma)))) return;
            for (int i = 1; i < count; i++)
            {
                if (i != start && Comma(i)) return;
                if (i > start && (words[i].Start != Offset(i) + 1 || words[i].Forms.Length == 0 ||
                    Has(i, "INFN") || Has(i, "CONJ") || Has(i, "PREP") || At(i) == "что")) return;
            }
            var verb = words[predicate];
            var clause = new SyntaxClause(words.Skip(start + 1).ToArray());
            if (!clause.Parse(true) || clause.Reasons.Count != 1 || verb.Replacement == null) return;
            string replacement = SentenceSyntax.ResolveForm(verb, settings, clause.Reasons);
            if (replacement == null || replacement == verb.Text) return;
            // The one possible comma is before this verb. Save the original
            // punctuation proposal for the short-edit fallback during typing.
            report.PunctuationOnly = report.Suggestion;
            string source = report.Suggestion ?? text;
            int offset = verb.Start + source.Length - text.Length;
            report.Suggestion = source.Remove(offset, verb.Text.Length).Insert(offset, replacement);
            report.Note = String.Join(" ", clause.Reasons);
        }

        private SentenceReport Parse(out bool statement)
        {
            statement = false;
            int initial = Conjunction(0);
            Begin(0, new Part { Role = initial > 0 ? Dependent : Main, Marker = initial > 0 ? At(0) : null,
                Detail = initial > 0 ? "Стоит перед главной частью." : "От неё зависит придаточная часть." }, false);
            if (initial > 0) pending.Push(new Pending { Marker = initial - 1 });
            bool infinitive = At(initial - 1) == "чтобы" || At(0) == "прежде";
            for (int i = initial; i < count; i++)
            {
                if (i > 0 && words[i].Forms.Any(f => f.Lemma == "который"))
                {
                    if (Relative(i)) infinitive = false;
                    continue;
                }
                int length = Conjunction(i);
                if (i > 0 && (length > 0 || Indirect.Contains(At(i))))
                {
                    if (OpenClause(i, length))
                    {
                        infinitive = At(i + length - 1) == "чтобы" || At(i) == "прежде" || length == 0;
                        i += Math.Max(0, length - 1);
                    }
                    continue;
                }
                if (Resume(i, ref statement)) infinitive = false;
                if (IsPredicate(i, infinitive)) predicate = i;
            }
            if (initial > 0 && !statement)
            {
                if (parts.Count == 1 || (At(0) != "когда" && At(0) != "пока")) return null;
                parts[0].Role = Main;
                parts[0].Detail = "От неё зависит придаточная часть.";
            }
            FinishPart(count);
            if (parts.Count == 1) return null;
            var result = new StringBuilder(text);
            foreach (int split in commas.Reverse())
                if (!Comma(split)) result.Insert(Offset(split), ',');
            var report = new SentenceReport { Text = text };
            if (result.Length > text.Length)
            {
                report.Suggestion = result.ToString();
                report.Note = "Запятые отделяют части сложного предложения.";
            }
            else report.Note = "Запятые на найденных границах уже стоят.";
            foreach (var part in parts)
                report.Links.Add(new SyntaxLink(part.Role, part.Phrase.ToString(), part.Detail));
            return report;
        }
    }
}
