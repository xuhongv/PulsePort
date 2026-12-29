using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static PulsePort.UI;

namespace PulsePort
{
    static partial class UI
    {
        // Shared brushes let the UI switch in place, including unsaved edits and open connections.
        static readonly Dictionary<string, SolidColorBrush> tones = new Dictionary<string, SolidColorBrush>();
        static readonly Dictionary<string, SolidColorBrush> sources = new Dictionary<string, SolidColorBrush>();
        static readonly Dictionary<string, string> day = new Dictionary<string, string>
        {
            [Bg] = "#FFFFFF",
            [PanelBg] = "#F5F8FC",
            [Line] = "#D6DFE9",
            [Ink] = "#182C42",
            [Muted] = "#485F77",
            [Dim] = "#5B7086",
            [Accent] = "#007A6A",
            [Blue] = "#6146B4",
            ["#082622"] = "#FFFFFF",
            ["#0B2424"] = "#FFFFFF",
            ["#101927"] = "#EDF3F9",
            ["#304158"] = "#C7D4E2",
            ["#182536"] = "#FFFFFF",
            ["#09121E"] = "#E5EBF2",
            ["#163A3D"] = "#D9F5EC",
            ["#1B3C42"] = "#CEF0E7",
            ["#1D2D40"] = "#E0EAF2",
            ["#0D1724"] = "#FFFFFF",
            ["#BFCDE0"] = "#344E68",
            ["#B33F50"] = "#FFBBC0",
            ["#F4C871"] = "#965000",
            ["#FF8290"] = "#B42A40",
            ["#FF8391"] = "#B72940",
            ["#FF8C99"] = "#B72A40",
            // Templates and system colors
            ["#152130"] = "#FFFFFF",
            ["#E5EDF5"] = "#1D3148",
            ["#285263"] = "#00695F",
            ["#C1D0E1"] = "#354D65",
            ["#19C6E1FF"] = "#1503698A",
            ["#33000000"] = "#1C1B4662",
            ["#42DCC2"] = "#007867",
            ["#E1EBF6"] = "#18324A",
            ["#0C1420"] = "#FFFFFF",
            ["#2D3D50"] = "#C0CDDC",
            ["#42E4C4"] = "#006E64",
            ["#449EBE"] = "#3C99CC",
            ["#39C7B1"] = "#007F70",
            ["#C1CDDC"] = "#344C65",
            ["#0E1724"] = "#FFFFFF",
            ["#4D617A"] = "#8194AA",
            ["#092521"] = "#FFFFFF",
            ["#39D6B7"] = "#007C69",
            ["#E1EAF5"] = "#253F56",
            ["#1A4146"] = "#D7F5EB",
            ["#54E1C7"] = "#006858",
            ["#2B4056"] = "#E4EEF8",
            ["#9DADC2"] = "#48617E",
            ["#192636"] = "#FFFFFF",
            ["#34475C"] = "#B9CADD",
            ["#53718D"] = "#6884A1",
            ["#37C6AD"] = "#007969",
            ["#0E1621"] = "#F1F5F9",
            ["#35465B"] = "#99AEC1",
            ["#223247"] = "#F6FAFF",
            ["#E6EDF6"] = "#193145",
            ["#425570"] = "#B6CBDE",
            // Terminal and ANSI colors
            ["#7588A2"] = "#62778D",
            ["#A89BFF"] = "#6144AC",
            ["#3CDBBC"] = "#04776A",
            ["#6E86A2"] = "#4C6580",
            ["#263447"] = "#D5DFE9",
            ["#92C2CC"] = "#316372",
            ["#BCB3FF"] = "#5938AA",
            ["#D4DFED"] = "#20374D",
            ["#FF8090"] = "#B62641",
            ["#F5C46C"] = "#955002",
            ["#55DFAB"] = "#04734C",
            ["#526274"] = "#152636",
            ["#FF707E"] = "#BF2341",
            ["#54DE99"] = "#007444",
            ["#F6CB6B"] = "#935100",
            ["#679FFF"] = "#195AA6",
            ["#C699FF"] = "#7936B7",
            ["#43D3DD"] = "#096B81",
            ["#D2DCEA"] = "#395067",
            ["#8C9CB2"] = "#5E6E7C",
            ["#FF969C"] = "#CA2243",
            ["#81F8AE"] = "#008350",
            ["#FFE992"] = "#9C5B00",
            ["#90BBFF"] = "#205DB8",
            ["#E6AAFF"] = "#993397",
            ["#7FF7FA"] = "#006887"
        };
        public static bool Light { get; private set; }
        public static void UseTheme(bool light)
        {
            Light = light;
            var resources = Application.Current.Resources;
            foreach (var pair in day)
            {
                string key = pair.Key;
                var color = (Color)ColorConverter.ConvertFromString(light ? pair.Value : key);
                if (!tones.TryGetValue(key, out var brush))
                {
                    // A binding keeps WPF from freezing shared brushes when a template is sealed.
                    var source = new SolidColorBrush(color);
                    sources[key] = source;
                    brush = new SolidColorBrush(color);
                    System.Windows.Data.BindingOperations.SetBinding(brush, SolidColorBrush.ColorProperty,
                        new System.Windows.Data.Binding("Color") { Source = source, Mode = System.Windows.Data.BindingMode.OneWay });
                    tones[key] = brush;
                    resources["Tone" + key.Substring(1)] = brush;
                }
                else if (sources[key].Color != color) sources[key].Color = color;
            }
            resources[SystemColors.WindowBrushKey] = B("#152130");
            resources[SystemColors.WindowTextBrushKey] = B("#E5EDF5");
            resources[SystemColors.HighlightBrushKey] = B("#285263");
            resources[SystemColors.HighlightTextBrushKey] = Brushes.White;
        }
        public static Brush ReadableInk(string front, string back)
        {
            var fg = B(front); var bg = B(back ?? Bg);
            int Brightness(Color c) => (299 * c.R + 587 * c.G + 114 * c.B) / 1000;
            int value = Brightness(bg.Color);
            if (Math.Abs(value - Brightness(fg.Color)) < 70)
            {
                // Preserve the hue of dark ANSI colors on dark backgrounds and vice versa.
                int target = value > 140 ? 0 : 255;
                int Mix(int v) => (v * 3 + target * 2) / 5;
                var c = fg.Color;
                return B($"#{Mix(c.R):X2}{Mix(c.G):X2}{Mix(c.B):X2}");
            }
            return fg;
        }
    }
    partial class Shell
    {
        void SetThemeCaption()
        {
            themeButton.Content = Row(Icon(pref.Light ? "\uE708" : "\uE706", 14, Accent).Space(0, 0, 6), Label(pref.Light ? "夜间模式" : "日间模式", 12));
            themeButton.ToolTip = pref.Light ? "切换至夜间模式" : "切换至日间模式";
        }
        void ChangeTheme()
        {
            pref.Light = !pref.Light;
            UseTheme(pref.Light);
            SetThemeCaption();
            term.InvalidateVisual();
            RefreshPickerCaption();
            Save();
        }
    }
}
