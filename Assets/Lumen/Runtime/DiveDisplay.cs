using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Lumen
{
    sealed class DiveDisplay
    {
        static readonly Color TextColor = new Color(0.82f, 0.96f, 0.98f);
        static readonly Color Faint = new Color(0.52f, 0.75f, 0.80f);
        static readonly Color Back = new Color(0.027f, 0.095f, 0.13f, 0.98f);
        static readonly Color Line = new Color(0.14f, 0.33f, 0.38f);
        static readonly Color Violet = new Color(0.73f, 0.66f, 1f);
        readonly Font font;
        readonly RectTransform cockpit, menu, reticle, energyBar, scanBar, cargoBar;
        readonly Image[] cargo = new Image[3];
        readonly Text status, detail, depth, energy, scan, diagnostics, title, caption, keys;
        readonly Text[] options = new Text[6];
        readonly Image[] choices = new Image[6];
        readonly Material foreground;

        public DiveDisplay(Transform vessel)
        {
            font = Resources.Load<Font>("Lumen/DejaVuSans") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreground = new Material(Canvas.GetDefaultCanvasMaterial());
            foreground.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            var canvas = Rect(vessel, "Проекция приборов Л-17", 0, 0, 1440, 940);
            canvas.localPosition = new Vector3(0, 0.01f, 1.53f);
            canvas.localScale = Vector3.one * 0.00155f;
            var renderer = canvas.gameObject.AddComponent<Canvas>();
            renderer.renderMode = RenderMode.WorldSpace;
            renderer.sortingOrder = 20;

            reticle = Rect(canvas, "Прицел манипулятора", 0, -19, 80, 80);
            Panel(reticle, -27, 0, 15, 2, DiveArt.Aqua);
            Panel(reticle, 27, 0, 15, 2, DiveArt.Aqua);
            Panel(reticle, 0, 25, 2, 12, DiveArt.Aqua);
            Panel(reticle, 0, -25, 2, 12, DiveArt.Aqua);
            Panel(reticle, 0, 0, 4, 4, TextColor);

            cockpit = Rect(canvas, "Сонар и питание", 0, -289, 1100, 208);
            Panel(cockpit, 0, 0, 1100, 208, Back);
            Panel(cockpit, 0, 103, 1100, 2, DiveArt.Aqua);
            Panel(cockpit, -304, 9, 2, 146, Line);
            Panel(cockpit, 298, 9, 2, 146, Line);
            Label(cockpit, -430, 59, 206, 34, 24, Faint).text = "ГЛУБИНА";
            depth = Label(cockpit, -430, 11, 206, 64, 46, TextColor, bold: true);
            scan = Label(cockpit, -430, -38, 206, 37, 22, DiveArt.Aqua);
            scanBar = Fill(cockpit, -522, -70, 184, DiveArt.Aqua);

            status = Label(cockpit, -1, 55, 574, 55, 32, TextColor, bold: true);
            detail = Label(cockpit, -1, -3, 574, 74, 26, Faint);
            cargoBar = Fill(cockpit, -272, -65, 542, DiveArt.Aqua);

            Label(cockpit, 423, 59, 197, 34, 24, Faint).text = "ЗАРЯД";
            energy = Label(cockpit, 423, 11, 197, 62, 46, TextColor, bold: true);
            energyBar = Fill(cockpit, 334, -29, 177, DiveArt.Aqua);
            for (int i = 0; i < cargo.Length; i++) cargo[i] = Panel(cockpit, 378 + i * 44, -68, 34, 11, Line);
            diagnostics = Label(canvas, 0, -424, 1110, 39, 23, TextColor);

            menu = Rect(canvas, "Бортовой терминал", 0, 1, 1090, 694);
            Panel(menu, 0, 0, 1090, 694, Back);
            Panel(menu, 0, 346, 1090, 5, DiveArt.Safety);
            Panel(menu, -483, 263, 56, 4, DiveArt.Aqua);
            title = Label(menu, -1, 205, 1018, 97, 80, TextColor, bold: true);
            caption = Label(menu, -1, 109, 990, 92, 33, Faint);
            for (int i = 0; i < options.Length; i++)
            {
                float y = 33 - i * 51;
                choices[i] = Panel(menu, 0, y, 964, 44, Line);
                options[i] = Label(menu, 0, y, 918, 43, 29, TextColor, bold: true);
                options[i].resizeTextForBestFit = true;
                options[i].resizeTextMinSize = 20;
                options[i].resizeTextMaxSize = 29;
            }
            keys = Label(menu, 0, -290, 1000, 88, 25, Faint);
        }

        public void Menu(string heading, string copy, string[] items, int selection, string footer = null, bool compact = false)
        {
            menu.gameObject.SetActive(true);
            reticle.gameObject.SetActive(false);
            cockpit.gameObject.SetActive(false);
            diagnostics.gameObject.SetActive(false);
            title.text = heading;
            title.fontSize = compact ? 48 : 80;
            caption.text = copy;
            caption.fontSize = compact ? 29 : 33;
            int offset = Mathf.Clamp(selection - options.Length + 2, 0, Mathf.Max(0, items.Length - options.Length));
            keys.text = footer ?? "↑ ↓ выбор · Enter пуск · Esc назад\nКнопки и оси настраиваются в разделе «Управление»";
            if (items.Length > options.Length)
                keys.text += $"\n{offset + 1}–{Mathf.Min(offset + options.Length, items.Length)} / {items.Length}";
            for (int i = 0; i < options.Length; i++)
            {
                int row = offset + i;
                bool show = row < items.Length;
                options[i].gameObject.SetActive(show);
                choices[i].gameObject.SetActive(show);
                if (!show) continue;
                options[i].text = items[row];
                options[i].alignment = compact ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                choices[i].color = row == selection ? DiveArt.Safety : Line;
                options[i].color = row == selection ? Back : TextColor;
            }
        }

        public void Navigation(DiveMission mission, float metres, string target, string guide, bool inReach, string serviceData, string sonarKey)
        {
            menu.gameObject.SetActive(false);
            reticle.gameObject.SetActive(true);
            cockpit.gameObject.SetActive(true);
            depth.text = $"{metres:0.0} м";
            energy.text = $"{Mathf.CeilToInt(mission.Energy)}%";
            energy.color = mission.Energy < 23f ? DiveArt.Safety : TextColor;
            FillWidth(energyBar, mission.Energy / 100f, 177);
            scan.text = mission.EchoLeft > 0f ? $"ЭХО  {Mathf.CeilToInt(mission.EchoLeft)} с" : $"{sonarKey} · СОНАР";
            FillWidth(scanBar, mission.EchoLeft / DiveMission.SonarDuration, 184);
            for (int i = 0; i < cargo.Length; i++) cargo[i].color = mission.HasSample(i) ? DiveArt.Aqua : Line;
            status.text = target;
            status.color = inReach ? DiveArt.Aqua : TextColor;
            detail.text = guide;
            detail.color = mission.Collection > 0f ? Violet : Faint;
            FillWidth(cargoBar, mission.Collection, 542);
            diagnostics.gameObject.SetActive(!string.IsNullOrEmpty(serviceData));
            diagnostics.text = serviceData;
        }

        public void Release() => Object.Destroy(foreground);

        RectTransform Fill(Transform parent, float x, float y, float width, Color color)
        {
            Panel(parent, x + width * 0.5f, y, width, 5, Line);
            var rect = Panel(parent, x, y, 0, 5, color).rectTransform;
            rect.pivot = new Vector2(0, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        static void FillWidth(RectTransform rect, float fraction, float max) => rect.sizeDelta = new Vector2(fraction * max, 5);

        Text Label(Transform parent, float x, float y, float width, float height, int size, Color color, bool bold = false)
        {
            var text = Rect(parent, "Показание", x, y, width, height).gameObject.AddComponent<Text>();
            text.material = foreground;
            text.font = font;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }

        Image Panel(Transform parent, float x, float y, float width, float height, Color color)
        {
            var image = Rect(parent, "Панель", x, y, width, height).gameObject.AddComponent<Image>();
            image.material = foreground;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }
    }
}
