using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;

namespace PulsePort
{
    // Color keys describe output text before user selection, theme mapping or search highlighting.
    sealed partial class LogLine
    {
        public const string PlainRx = "#D4DFED", PlainTx = "#BCB3FF";
        public const string ErrorInk = "#FF8090", WarningInk = "#F5C46C", OkInk = "#55DFAB";
        public string DefaultInk(bool ansi)
        {
            if (ansi && Styles.Count == 0 && Buffer.Length > 0)
            {
                string s = ToString();
                if (s.StartsWith("E ", StringComparison.Ordinal) || s.Contains("[ERROR]") || s == "ERROR") return ErrorInk;
                if (s.StartsWith("W ", StringComparison.Ordinal) || s.Contains("[WARN]")) return WarningInk;
                if (s == "OK") return OkInk;
            }
            return Tx ? PlainTx : PlainRx;
        }

        struct Span
        {
            public int Start, Length;
            public string Ink;
            public AnsiRun Style;
        }
        IEnumerable<Span> Foregrounds()
        {
            string normal = DefaultInk(true);
            for (int i = -1; i < Styles.Count; i++)
            {
                var run = i < 0 ? null : Styles[i];
                int start = run?.Start ?? 0;
                int stop = i + 1 < Styles.Count ? Styles[i + 1].Start : Buffer.Length;
                if (stop > start)
                    yield return new Span { Start = start, Length = stop - start, Ink = run?.Fg ?? normal, Style = run };
            }
        }
        public void CollectColors(HashSet<string> keys)
        {
            keys.Clear();
            foreach (var span in Foregrounds()) keys.Add(span.Ink);
        }
        public LogLine Match(HashSet<string> colors, bool charactersOnly)
        {
            LogLine result = null;
            foreach (var span in Foregrounds())
            {
                if (!colors.Contains(span.Ink)) continue;
                if (!charactersOnly) return this;
                if (result == null) result = new LogLine { Tx = Tx, When = When };
                result.Styles.Add(new AnsiRun
                {
                    Start = result.Buffer.Length,
                    Fg = span.Ink,
                    Bg = span.Style?.Bg,
                    Bold = span.Style?.Bold ?? false
                });
                result.Buffer.Append(Buffer.ToString(span.Start, span.Length));
            }
            return result;
        }
    }

    sealed partial class Transcript
    {
        HashSet<string> selected;
        bool charactersOnly;
        long lastTrim;
        readonly List<int> sources = new List<int>();
        public Dictionary<string, int> ColorCounts()
        {
            var counts = new Dictionary<string, int>();
            var seen = new HashSet<string>();
            foreach (var row in Raw)
            {
                row.CollectColors(seen);
                foreach (var key in seen)
                {
                    counts.TryGetValue(key, out int count);
                    counts[key] = count + 1;
                }
            }
            return counts;
        }
        public void SelectColors(HashSet<string> keys, bool onlyText)
        {
            sources.Clear();
            if (hex || keys == null || keys.Count == 0)
            {
                Lines = Raw; selected = null; return;
            }
            selected = new HashSet<string>(keys);
            charactersOnly = onlyText;
            Lines = new List<LogLine>();
            UpdateVisible(0);
        }
        // Re-evaluate only appended or unfinished lines. A split ANSI sequence can
        // turn a previously invisible line into a match, including its earlier text.
        public int UpdateVisible(int from)
        {
            if (selected == null) return from;
            if (lastTrim != Omitted) { from = 0; lastTrim = Omitted; }
            int first = sources.Count;
            while (first > 0 && sources[first - 1] >= from) first--;
            sources.RemoveRange(first, sources.Count - first);
            Lines.RemoveRange(first, Lines.Count - first);
            for (int i = from; i < Raw.Count; i++)
            {
                LogLine match = Raw[i].Match(selected, charactersOnly);
                if (match != null) { sources.Add(i); Lines.Add(match); }
            }
            return first;
        }
    }
}
