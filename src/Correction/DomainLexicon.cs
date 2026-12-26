using System;
using System.Collections.Generic;

namespace Pravka
{
    // These are accepted spellings, not instructions to rewrite jargon.
    // Expand finite lists once. A shared prefix is never enough to accept a word.
    internal static class DomainLexicon
    {
        private static readonly HashSet<string> Nouns = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> Other = new HashSet<string>(StringComparer.Ordinal);
        // Only these verified forms can supply agreement for a comma.
        // They are not inflection paradigms and never trigger a word change.
        internal enum ClauseForm { Unknown, Masculine, Feminine, FeminineObject, Plural }
        private static readonly Dictionary<string, ClauseForm> ClauseForms =
            new Dictionary<string, ClauseForm>(StringComparer.Ordinal);

        static DomainLexicon()
        {
            foreach (string noun in ("аппрув апрув бэкап бекап бэкенд бекенд билд бэклог беклог " +
                "вебинар датасет коммит пайплайн парсер плагин скрин созвон стендап тикет фронтенд").Split())
            {
                ClauseForms.Add(noun, ClauseForm.Masculine);
                ClauseForms.Add(noun + (noun.EndsWith("г", StringComparison.Ordinal) ? "и" : "ы"), ClauseForm.Plural);
            }
            ClauseForms.Add("парсинг", ClauseForm.Masculine);
            ClauseForms.Add("деплой", ClauseForm.Masculine);
            foreach (string stem in "аватарк админк домашк дипломк методичк нейронк".Split())
            {
                ClauseForms.Add(stem + "а", ClauseForm.Feminine);
                ClauseForms.Add(stem + "у", ClauseForm.FeminineObject);
            }
            Add(Nouns, "аппрув апрув апдейт багфикс бекап бэкап бекенд бэкенд бэкэнд бекэнд " +
                "билд бэкендер вебинар датасет дебаггер девопс дедлайн джун " +
                "коммит коннект мидл пайплайн парсер плагин препрод прод продакт проджект " +
                "промпт пулреквест пуллреквест разраб ребейз реверт ревьюер релиз сервер " +
                "сисадмин созвон скрин скриншот спринт стендап тестер тикет тимлид тиммейт " +
                "токен трекер фидбек фидбэк фикс фронтенд фронтэнд фронтендер чатбот " +
                "шорткат эндпоинт юзер видос репост мем лайкос препод матан алерт вайб " +
                "донат рилс тильт хейт хейтер чеклист шортс ютуб ютюб читер кэшбэк бан разбан",
                " а у ом е ы ов ам ами ах");
            Add(Nouns, "баг блог бэклог беклог дебаг конфиг лог форк фреймворк лайк митапчик чатик дейлик " +
                "тестировщик курсовик зачетник зачётник дамаг лонг мемчик токсик пинг",
                " а у ом е и ов ам ами ах");
            Add(Nouns, "депло хотке", "й я ю ем е и ев ям ями ях");
            Add(Nouns, "бранч мердж мёрдж мерж патч пуш кринж краш курсач",
                " а у е и ей ам ами ах");
            Add(Nouns, "аватарк админк домашк дипломк дзшк локалк методичк нейронк оперативк " +
                "удаленк удалёнк шпаргалк шпорк личк авторк режиссёрк режиссерк",
                "а и е у ой ою ам ами ах");
            Add(Nouns, "фич стипух контрош", "а и е у ам ами ах");
            Add(Nouns, "лаб общаг", "а е у ам ами ах");
            Add(Nouns, "имб", "а ы е у ой ам ами ах");
            Add(Nouns, "психологин", "я и е ю ей ям ями ях");
            Nouns.UnionWith(("апи айпи вайфай гитхаб гитхабе гитлаб гитлабе дейли инференс кодинг кодинга " +
                "ватсап ватсапе вотсап вотсапе пайтон пайтона пайтону пайтоном пайтоне госы госов госам госами госах " +
                "кодинге макось нейминг нейминга онбординг онбординга парсинг парсинга парсингу парсингом " +
                "парсинге продакшен продакшене продакшн прокси ревью рефакторинг рефакторинга роутинг " +
                "роутинга хостинг юзабилити таска таски таске таску таской тасок фичей фичами фич " +
                "скрам канбан кринжем кринжом пушем бранчем патчем мерджем инста инсте инсту инсты " +
                "лабы лабой общаги общагой стипухой контрошей курсовичок курсачом " +
                "коменда коменду коменде инглиш инглиша инглише домашек методичек нейронок шпаргалок").Split());

            Add(Other, "аппрув апрув зааппрув заапрув коммит закоммит фикс пофикс тест протест " +
                "пуш запуш парс спарс мерж смерж мердж депло задепло рефактор релиз вайб донат " +
                "гугл загугл скам заскам костыл чилл шорт",
                "ить ил ила или ило ишь ит им ите");
            Add(Other, "аппрув апрув чек форк лайк репост релиз фикса дроп ката лага лута ор хайпа пинга",
                "нуть ну нул нула нули нуло ни ните нешь нет нем нете нут");
            Add(Other, "форк юз заюз", "ать ал ала али ай айте аю аешь ает аем аете ают");
            Add(Other, "логир валидир", "овать овал овала овали уй уйте ую уешь ует уем уете уют");
            Add(Other, "вайбов имбов багованн", "ый ая ое ые ого ой ых ую ым ыми ому ом");
            Add(Other, "читерск", "ий ая ое ие ого ой их ую им ими ому ом");
            Other.UnionWith(("закоммить закоммитьте коммить запушь запушьте пушу пушат деплойте " +
                "деплою деплоят задеплой задеплойте задеплою задеплоят фиксю фиксят пофиксю пофиксят " +
                "парсю парсят спарсю спарсят мержу мержат смержу смержат тестю тестят протестю " +
                "дебажить дебажу дебажим бэкапить бэкапим бэкапну ревьюить ревьюшить кодить " +
                "кодим кодил кодишь кодят зацени зацените имхо лол рофл рофлить изи плиз сорри окей " +
                "пасиб нормуль ахаха ахахаха кайфец спавнится спавнятся загугли загуглите фаерволл жизово хеллоу").Split());
        }

        // A leading space denotes an empty ending, e.g. «билд» itself.
        private static void Add(HashSet<string> set, string stems, string endings)
        {
            string[] suffixes = endings.Split(' ');
            foreach (string stem in stems.Split(' '))
                foreach (string suffix in suffixes) set.Add(stem + suffix);
        }

        internal static bool IsNoun(string lower) { return Nouns.Contains(lower); }
        internal static ClauseForm ForClause(string lower)
        {
            ClauseForm form;
            return ClauseForms.TryGetValue(lower, out form) ? form : ClauseForm.Unknown;
        }
        internal static bool Accepts(string lower) { return Nouns.Contains(lower) || Other.Contains(lower); }
    }
}
