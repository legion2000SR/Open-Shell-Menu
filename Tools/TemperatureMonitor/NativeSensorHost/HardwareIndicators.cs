using System.Drawing;
using System.Windows.Forms;

internal sealed partial class TemperatureTray
{
    private readonly TraySubmenu indicatorMenu = new("Show indicators");
    private readonly ExtraIcon?[] additional = new ExtraIcon?[Indicator.Defaults.Length];
    private readonly bool[] warningActive = new bool[Indicator.Defaults.Length];
    private readonly long[] nextNotice = new long[Indicator.Defaults.Length];

    private ToolStripMenuItem CreateIndicatorsMenu()
    {
        indicatorMenu.DropDownItems.AddRange(new ToolStripItem[] { cpuItem, gpuItem });
        foreach (var d in Indicator.Defaults.Skip(2))
        {
            int index = indicatorMenu.DropDownItems.Count;
            indicatorMenu.DropDownItems.Add(new ToolStripMenuItem(d.Name, null,
                (_, _) => SaveSetting("TempShow" + d.Key, !settings.Indicators[index].Enabled)));
        }
        return indicatorMenu;
    }

    private static string IndicatorText(Indicator d, float? value)
    {
        if (value is not float v || !float.IsFinite(v) || v < 0) return "--";
        return d.Unit switch
        {
            "%" => $"{v:0}%",
            "W" => $"{v:0}W",
            "V" => $"{v:0.00}",
            _ => v >= 1000 ? $"{v / 1000:0.#}k" : $"{v:0}"
        };
    }

    private sealed class ExtraIcon : IDisposable
    {
        internal readonly NotifyIcon Tray;
        private Icon? owned;
        private (string, int, int) last;
        internal ExtraIcon(ContextMenuStrip menu, string name, Action history)
        {
            Tray = new NotifyIcon { ContextMenuStrip = menu, Text = name };
            Tray.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) history(); };
            Tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Middle) history(); };
        }
        internal void Paint(Indicator d, float? value, int pixels, bool tooltip)
        {
            int color = d.Warn(value) ? d.Alert : d.ColorRef;
            string digits = IndicatorText(d, value);
            var state = (digits, color, pixels);
            if (state != last)
            {
                var next = MakeIcon(digits, MonitorOptions.FromColorRef(color), pixels);
                var old = owned;
                Tray.Icon = owned = next;
                old?.Dispose();
                last = state;
            }
            if (!Tray.Visible) Tray.Visible = true;
            string text = !tooltip ? d.Name : value.HasValue ? $"{d.Name}: {value:0.##} {d.Unit}" : d.Name + ": N/A";
            if (Tray.Text != text) Tray.Text = text;
        }
        public void Dispose()
        {
            Tray.Dispose();
            owned?.Dispose();
        }
    }

    private void RefreshIndicators(SensorSnapshot sample, int pixels)
    {
        var options = settings;
        indicatorMenu.Enabled = options.Enabled;
        for (int i = 0; i < additional.Length; i++)
        {
            var d = options.Indicators[i];
            var value = sample.At(i);
            NotifyIcon tray;
            if (i < 2) tray = i == 0 ? cpuIcon : gpuIcon;
            else
            {
                ((ToolStripMenuItem)indicatorMenu.DropDownItems[i]).Checked = d.Enabled;
                if (!d.Enabled)
                {
                    additional[i]?.Dispose();
                    additional[i] = null;
                    warningActive[i] = false;
                    continue;
                }
                try
                {
                    int group = i / 2;
                    var icon = additional[i] ??= new ExtraIcon(menu, d.Name, () => ShowTemperatureHistory(group));
                    icon.Paint(d, value, pixels, options.ShowTooltip);
                    tray = icon.Tray;
                }
                catch (Exception error)
                {
                    TemperatureDiagnostics.Log(d.Name + " icon: " + error.Message);
                    continue;
                }
            }
            bool warn = options.Notify && d.Warn(value);
            long now = Environment.TickCount64;
            if (warn && !warningActive[i] && now >= nextNotice[i])
            {
                nextNotice[i] = now + 300000;
                try { tray.ShowBalloonTip(5000, "LegionShell • " + d.Name,
                    $"{value:0.##} {d.Unit} (warning level {d.Limit} {d.Unit})", ToolTipIcon.Warning); }
                catch (Exception error) { TemperatureDiagnostics.Log("Notification: " + error.Message); }
            }
            warningActive[i] = warn;
        }
    }
}
