namespace Pravka
{
    internal static partial class Tests
    {
        private static void ConjunctionChecks()
        {
            // Existing dictionary phrases and the new syntactic rules coexist.
            Live("Тоже самое ", "То же самое ");
            Full("в тоже время мы ждали", "В то же время мы ждали.");
            Typing("это одно и тоже", "Это одно и то же", defaults);
            Live("На\u00a0тоже\u00a0число ", "На\u00a0то же\u00a0число ");
            Full("мы вернулись в тоже место", "Мы вернулись в то же место.");
            Typing("я ответил на тоже письмо", "Я ответил на то же письмо", defaults);
            Live("Я то же приду ", "Я тоже приду ");
            Live("МЫ\u00a0ТО\u00a0ЖЕ\u00a0РАБОТАЕМ!", "МЫ\u00a0ТОЖЕ\u00a0РАБОТАЕМ!");
            Full("они то же работают", "Они тоже работают.");
            Typing("мы то же пойдём", "Мы тоже пойдём", defaults);

            Live("Он сделал также как ", "Он сделал также как ");
            Live("Он сделал также как я ", "Он сделал так же, как я ");
            Live("СДЕЛАЙ\u00a0ТАКЖЕ\u00a0КАК\u00a0ПРЕЖДЕ!", "СДЕЛАЙ\u00a0ТАК ЖЕ,\u00a0КАК\u00a0ПРЕЖДЕ!");
            Full("она поступила также как раньше", "Она поступила так же, как раньше.");
            Typing("он сделал также как и я", "Он сделал так же, как и я", defaults);

            Live("Чтобы мне почитать ", "Чтобы мне почитать ");
            Live("Чтобы мне почитать?", "Что бы мне почитать?");
            Live("ЧТОБЫ\u00a0НАМ\u00a0ВЫБРАТЬ?", "ЧТО БЫ\u00a0НАМ\u00a0ВЫБРАТЬ?");
            Live("Чтобы мне почитать  ", "Что бы мне почитать? ");
            Full("чтобы мне почитать", "Что бы мне почитать?");
            Full("Чтобы мне почитать книгу, нужен свет", "Чтобы мне почитать книгу, нужен свет.");
            Typing("чтобы мне ещё посмотреть?", "Что бы мне ещё посмотреть?", defaults);
            Full("Чтобы выбрать?", "Чтобы выбрать?");

            foreach (string input in new[] {
                "Я тоже хочу", "Я то же вижу", "Я то же думаю", "Мы то же самое видели",
                "Он то же утро провёл дома", "Мы то же работает", "Она то же пришёл",
                "Он выступал также как специалист", "Он сделал также как эксперт", "Также как и вчера",
                "Она поступила так же, как раньше", "Сделай так же", "Чтобы мне позвонить",
                "Чтобы мы успели", "Чтобы мне почитать книгу", "Чтобы выбрать подарок" })
            {
                Live(input + " ", input + " ");
                Full(input, input + ".");
                Typing(input, input, defaults);
            }
            Live("Я То Же приду ", "Я То Же приду ");
            Live("В тоже место_2 ", "В тоже место_2 ");
            Full("`я то же приду`", "`я то же приду`");
            var options = new Settings { Capitals = false, Punctuation = false };
            Equal("сделай так же как я", engine.Apply("сделай также как я", options, true, true), "comparison without comma");
            Equal("чтобы мне почитать?", engine.Apply("чтобы мне почитать?", options, false, false), "cropped clause");
            const string text = "на тоже число. я то же приду. сделал также как я. чтобы мне почитать?";
            options.Exceptions = "число, же, также, мне";
            Equal(text, engine.Apply(text, options, true, true), "conjunction exclusions");
            options.Exceptions = "";
            options.Spelling = false;
            Equal(text, engine.Apply(text, options, true, true), "conjunction rules off");
        }
    }
}
