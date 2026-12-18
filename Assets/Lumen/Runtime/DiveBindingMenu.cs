using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumen
{
    sealed class DiveBindingMenu
    {
        sealed class Item
        {
            public Func<string> Text;
            public Action Open, Adjust;
        }

        sealed class Page
        {
            public string Title, Caption;
            public Action Back;
            public int Selected;
            public readonly List<Item> Items = new List<Item>();
        }

        static readonly (DiveAction action, string prompt)[] Steps =
        {
            (DiveAction.Helm, "Поверни руль полностью вправо"),
            (DiveAction.Ahead, "Выжми педаль газа до упора"),
            (DiveAction.Astern, "Выжми педаль тормоза до упора"),
            (DiveAction.Rise, "Нажми правый лепесток для всплытия"),
            (DiveAction.Sink, "Нажми левый лепесток для погружения"),
            (DiveAction.Sonar, "Нажми кнопку сонара"),
            (DiveAction.Collect, "Нажми кнопку манипулятора"),
            (DiveAction.Up, "Нажми крестовину вверх"),
            (DiveAction.Down, "Нажми крестовину вниз"),
            (DiveAction.Left, "Нажми крестовину влево"),
            (DiveAction.Right, "Нажми крестовину вправо"),
            (DiveAction.Confirm, "Нажми кнопку подтверждения"),
            (DiveAction.Back, "Нажми кнопку назад / паузы"),
            (DiveAction.Recenter, "Нажми кнопку центровки VR"),
        };
        readonly DiveControls controls;
        readonly HashSet<string> used = new HashSet<string>();
        readonly string[] results = new string[Steps.Length];
        Page page;
        BindingCapture capture;
        Action<BindingCapture.Result> finished;
        string instruction;
        float settle;
        int step;

        public DiveBindingMenu(DiveControls controls) => this.controls = controls;
        public bool Visible => page != null;

        public void Open()
        {
            capture = null;
            page = new Page { Title = "УПРАВЛЕНИЕ", Caption = "Кнопки и оси батискафа", Back = () => page = null };
            Add("Привязка элементов", () => Actions());
            Add("Быстрая настройка руля и педалей", QuickSetup);
            Add("Сбросить все привязки", () => { controls.Reset(); Open(); page.Caption = "Заводские привязки восстановлены"; });
            Add("Назад", page.Back);
        }

        static string Name(DiveAction action) => DiveControls.Names[(int)action];
        void Add(string text, Action open = null) => Add(() => text, open);
        void Add(Func<string> label, Action open = null, Action adjust = null) => page.Items.Add(new Item { Text = label, Open = open, Adjust = adjust });

        void Actions(int selected = 0)
        {
            page = new Page { Title = "ПРИВЯЗКА ЭЛЕМЕНТОВ", Caption = "Выбери действие · ● устройство на связи", Back = Open, Selected = selected };
            for (int i = 0; i < (int)DiveAction.Count; i++)
            {
                var action = (DiveAction)i;
                Add(() => $"{Name(action)}  ·  {Summary(action)}", () => Entries(action));
            }
            Add("Назад", Open);
        }

        string Summary(DiveAction action)
        {
            var entries = controls.Entries(action);
            if (entries.Count == 0) return "без привязки";
            var text = controls.Describe(entries[0]);
            return entries.Count > 1 ? $"{text}  +{entries.Count - 1}" : text;
        }

        void Entries(DiveAction action, int selected = 0)
        {
            var entries = controls.Entries(action);
            Action back = () => Actions((int)action);
            bool axis = action == DiveAction.Helm;
            page = new Page { Title = Name(action).ToUpperInvariant(), Caption = axis ? "Enter изменить · ← → инверсия выбранной оси" : "Выбери привязку или добавь новый элемент", Back = back };
            if (entries.Count == 0) Add("Без привязки");
            foreach (var entry in entries)
            {
                Action adjust = axis ? () => controls.Invert(entry) : null;
                Add(() => controls.Describe(entry) + (axis && entry.invert ? "  ·  инверсия" : ""),
                    () => Entry(action, entry, page.Selected), adjust);
            }
            Add("Добавить элемент", () => Begin(action, BindingCapture.Mode.Append, 9f, Prompt(action), _ => Entries(action)));
            Add("Привязать заново · заменить все", () => Begin(action, BindingCapture.Mode.Replace, 9f, Prompt(action), _ => Entries(action)));
            Add("Сбросить действие по умолчанию", () => { controls.Reset(action); Entries(action); });
            Add("Назад", back);
            page.Selected = Mathf.Clamp(selected, 0, page.Items.Count - 1);
        }

        void Entry(DiveAction action, DiveBinding entry, int row)
        {
            Action back = () => Entries(action, row);
            page = new Page { Title = Name(action).ToUpperInvariant(), Caption = controls.Describe(entry), Back = back };
            if (action == DiveAction.Helm) Add(() => "Инверсия оси  ·  " + (entry.invert ? "вкл" : "выкл"), () => controls.Invert(entry), () => controls.Invert(entry));
            if (action == DiveAction.Helm || action == DiveAction.Ahead || action == DiveAction.Astern)
                Add(() => $"Покой {entry.rest:0.00}  ·  Полный ход {entry.active:0.00}");
            Add("Удалить привязку", () => { controls.Remove(entry); back(); });
            Add("Назад", back);
        }

        void QuickSetup()
        {
            page = new Page { Title = "БЫСТРАЯ НАСТРОЙКА", Caption = "Мастер предложит откалибровать оси и назначить кнопки. Привязки других устройств сохранятся.", Back = Open };
            Add("Начать", () => { step = 0; used.Clear(); Array.Clear(results, 0, results.Length); Next(); });
            Add("Назад", Open);
        }

        void Next()
        {
            if (step >= Steps.Length) { Finish(false); return; }
            var current = Steps[step];
            Begin(current.action, BindingCapture.Mode.ReplaceDevice, 12f, $"{step + 1} / {Steps.Length} · {current.prompt}", result =>
            {
                if (result == BindingCapture.Result.Canceled) { Finish(true); return; }
                if (result == BindingCapture.Result.Bound)
                {
                    used.Add(capture.Captured.path);
                    results[step] = controls.Describe(capture.Captured);
                }
                else results[step] = "пропущено";
                step++;
                Next();
            }, used);
        }

        void Finish(bool aborted)
        {
            page = new Page { Title = aborted ? "НАСТРОЙКА ПРЕРВАНА" : "НАСТРОЙКА ЗАВЕРШЕНА", Caption = "Назначенные элементы готовы к использованию", Back = Open };
            Add("Готово", Open);
            Add("Открыть привязки действий", () => Actions());
            for (int i = 0; i < step; i++) Add($"{Name(Steps[i].action)} · {results[i]}");
        }

        static string Prompt(DiveAction action) => action == DiveAction.Helm ? "Поверни руль до упора вправо" : "Нажми кнопку или доведи ось до упора";

        void Begin(DiveAction action, BindingCapture.Mode mode, float timeout, string prompt, Action<BindingCapture.Result> done, HashSet<string> excluded = null)
        {
            instruction = prompt;
            capture = new BindingCapture(action, mode, timeout, excluded);
            finished = done;
        }

        public void Tick(float dt)
        {
            if (capture != null)
            {
                var result = capture.Tick(dt, controls);
                if (result == BindingCapture.Result.Waiting) return;
                var previous = capture;
                finished(result);
                if (capture == previous) capture = null;
                settle = 0.22f;
                return;
            }
            settle -= dt;
            if (settle > 0f) return;
            if (controls.MenuBack) { page.Back(); return; }
            if (controls.Up) page.Selected = (page.Selected + page.Items.Count - 1) % page.Items.Count;
            if (controls.Down) page.Selected = (page.Selected + 1) % page.Items.Count;
            var item = page.Items[page.Selected];
            if (controls.Adjust) item.Adjust?.Invoke();
            if (controls.Confirm) item.Open?.Invoke();
        }

        public void Draw(DiveDisplay display)
        {
            if (capture != null)
            {
                display.Menu("ЗАХВАТ ЭЛЕМЕНТА", instruction, new[] { $"{capture.Phase}  ·  {capture.Seconds} с" }, 0,
                    "Esc пропустить · Backspace прервать", compact: true);
                return;
            }
            var labels = new string[page.Items.Count];
            for (int i = 0; i < labels.Length; i++) labels[i] = page.Items[i].Text();
            string footer = "↑ ↓ выбор · Enter открыть · Esc назад";
            if (!controls.SettingsSaved) footer += "\nОшибка сохранения · настройки действуют до выхода";
            display.Menu(page.Title, page.Caption, labels, page.Selected, footer, compact: true);
        }
    }
}
