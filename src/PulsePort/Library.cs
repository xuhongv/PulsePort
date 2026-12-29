using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static PulsePort.UI;

namespace PulsePort
{
    partial class Shell
    {
        void Attempt(Action f) { try { f(); } catch (Exception e) { Info(e.Message); } }
        void Fill(Macro m)
        {
            if (cycling) { Info("请先停止循环发送"); return; }
            sendMode.Set(m.Hex); endMode.SelectedIndex = m.End; checksum.SelectedIndex = m.Check; editor.Text = m.Body;
            ShowPage(0); editor.Focus(); editor.CaretIndex = editor.Text.Length; PreviewSend();
        }
        void RefreshChips()
        {
            chips.Children.Clear();
            foreach (var m in pref.Commands.Take(6))
            {
                var b = Btn("", () => Fill(m), "line").H(27).Space(0, 0, 7).Tip(m.Body);
                b.Content = Label(m.Name, 12, m.Hex ? Accent : "#BFCDE0", false, true); b.MaxWidth = 117;
                chips.Children.Add(b);
            }
            if (chips.Children.Count == 0) chips.Children.Add(Label("在指令库中创建常用命令", 12, Muted));
        }
        FrameworkElement LibraryView()
        {
            var list = Col(); var name = Edit(); var data = Edit("", true).H(136);
            var mode = new Switcher("文本", "HEX"); var ending = Combo(Wire.EndNames, 1, 106); var sum = Combo(Wire.Checks, 0, 155);
            var heading = Title("新建指令"); var delete = Btn("删除", null, "line"); Macro current = null;
            mode.Changed = () => ending.SelectedIndex = mode.On ? 0 : 1;
            void Load(Macro m)
            {
                current = m; name.Text = m?.Name ?? ""; data.Text = m?.Body ?? ""; mode.Set(m?.Hex ?? false); ending.SelectedIndex = m?.End ?? 1; sum.SelectedIndex = m?.Check ?? 0;
                heading.Text = m == null ? "新建指令" : "编辑指令"; delete.IsEnabled = m != null;
            }
            void Refresh()
            {
                list.Children.Clear();
                foreach (var m in pref.Commands)
                {
                    var label = Col(Label(m.Name, 14, Ink, true), Label(m.Body.Replace("\r", " ").Replace("\n", " "), 12, Muted, false, true).Space(0, 3));
                    var row = X("* a", label, Row(Label(m.Hex ? "HEX" : "TXT", 11, m.Hex ? Accent : Blue, true).Space(7, 0, 8), Tool("\uE70F", "编辑", () => Load(m)), Btn("填入", () => Fill(m), "soft").Space(5)));
                    list.Children.Add(Box(row, PanelBg, 7, 12, true).Space(0, 0, 0, 8));
                }
                RefreshChips();
            }
            Macro Read()
            {
                if (string.IsNullOrWhiteSpace(name.Text) || name.Text.Length > 32) throw new FormatException("名称需要 1–32 个字符");
                if (data.Text.Length == 0) throw new FormatException("指令内容不能为空");
                Wire.Packet(data.Text, mode.On, codec.Text, ending.SelectedIndex, sum.SelectedIndex);
                return new Macro(name.Text.Trim(), data.Text, mode.On, ending.SelectedIndex, sum.SelectedIndex);
            }
            void Commit()
            {
                var m = Read();
                if (pref.Commands.Any(q => q != current && q.Name == m.Name)) throw new FormatException("指令名称重复");
                if (current != null) pref.Commands[pref.Commands.IndexOf(current)] = m;
                else if (pref.Commands.Count >= 128) throw new FormatException("最多保存 128 条指令");
                else pref.Commands.Add(m);
                Refresh(); Load(m); Info("指令已更新"); Save();
            }
            delete.Click += (s, e) =>
            {
                if (current == null || MessageBox.Show(this, "确认删除指令「" + current.Name + "」？", "PulsePort", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                pref.Commands.Remove(current); Refresh(); Load(null); Save();
            };
            var form = Col(X("* a", heading, Btn("新建", () => Load(null), "line", "\uE710")),
                Field("名称", name).Space(0, 18, 0, 16), Row(mode, ending.Space(12), sum.Space(12)),
                Field("指令内容", data).Space(0, 16, 0, 16),
                X("a * a a", delete, null, Btn("从发送区读取", () => { Load(null); mode.Set(sendMode.On); ending.SelectedIndex = endMode.SelectedIndex; sum.SelectedIndex = checksum.SelectedIndex; data.Text = editor.Text; }, "line"), Btn("保存指令", () => Attempt(Commit), "main").Space(10)),
                Label("前 6 条显示在终端。点击填入后，可核对数据再发送。", 12, Muted).Space(0, 23),
                Label("指令以明文保存在本机，请勿保存密码或密钥。", 12, Muted).Space(0, 6));
            Refresh(); Load(null);
            var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            return X("* 20 455", Y("52 *", Title("常用指令"), scroll), null, Box(form, PanelBg, 10, 21, true).Space(0, 12)).Space(22, 10, 22, 22);
        }
        void Help()
        {
            MessageBox.Show(this, "PulsePort   1.5    /    串口调试助手\n\nF5     打开或关闭串口\nCtrl + O     打开本地采集文件\nCtrl + Enter     在发送区发送\nCtrl + F     搜索输出，F3 / Shift + F3 跳转\nCtrl + Space     暂停或恢复显示\nCtrl + L     清空终端缓存（左下角）\nEsc     停止循环发送或退出搜索\n\n拖选终端文字后按 Ctrl + C 复制。向上滚动暂停跟随。\n在「全部颜色」中勾选文字颜色，可选择整行或仅匹配字符。\nHEX 每两位为一个字节。点击「按字节分组」整理输入。\n发送预览中的校验字节先于换行追加。\n开启新会话将清空缓存，长时间采集请开启录制。\n右上角切换日间或夜间模式，自动记住选择。\n刷新串口时，仅在没有可用串口时弹窗。\n异常断开会弹窗显示本机检测时间和原因。\n\n配置位置  " + Preferences.PathName, "使用帮助", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
