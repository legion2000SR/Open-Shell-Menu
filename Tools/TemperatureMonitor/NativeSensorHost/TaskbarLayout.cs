using Microsoft.Win32;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class TaskbarLayout
{
    private const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string Preference = "IconSizePreference";
    private const string Policy = @"Software\Policies\Microsoft\Windows\Explorer";
    private const string Mod = @"SOFTWARE\Windhawk\Engine\Mods\taskbar-icon-size";
    private const string Title = "LegionShell  •  Taskbar icon layout";
    private static readonly string[] Fields = { "IconSize", "TaskbarButtonWidth", "IconSizeSmall", "TaskbarButtonWidthSmall" };

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr parameter,
        string data, uint flags, uint timeout, out IntPtr result);

    private static bool Locked()
    {
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            using var policy = root.OpenSubKey(Policy);
            if (policy?.GetValue("ConfigureTaskbarSmallButtonBehavior") != null) return true;
        }
        return false;
    }

    private static bool Available(RegistryKey? mod) =>
        mod != null && (mod.GetValue("Disabled") as int? ?? 0) == 0;

    private static bool Valid(int[] v) => v.Length == 4 &&
        v[0] is >= 16 and <= 48 && v[2] is >= 12 and <= 32 &&
        v[1] >= v[0] && v[1] <= 80 && v[3] >= v[2] && v[3] <= 64;

    // Optional compatibility with an existing installed module. Never create
    // a module, change its enabled state, or accept registry paths as input.
    internal static int ApplyWidths(string[] args)
    {
        if (args.Length != 5 || !SensorServiceSetup.Supported || Locked()) return 1;
        int[] v = new int[4];
        for (int i = 0; i < 4; i++)
            if (!int.TryParse(args[i + 1], out v[i])) return 1;
        if (!Valid(v)) return 1;
        using var mod = Registry.LocalMachine.OpenSubKey(Mod, true);
        if (!Available(mod)) return 1;
        using var settings = mod!.OpenSubKey("Settings", true);
        if (settings == null) return 1;
        for (int i = 0; i < 4; i++) settings.SetValue(Fields[i], v[i], RegistryValueKind.DWord);
        int change = mod.GetValue("SettingsChangeTime") as int? ?? 0;
        mod.SetValue("SettingsChangeTime", unchecked(change + 1), RegistryValueKind.DWord);
        return 0;
    }

    internal static void ShowDialog()
    {
        using var form = Build();
        form.ShowDialog();
    }

    private static Form Build()
    {
        using var own = Registry.CurrentUser.OpenSubKey(TaskbarFolders.Key);
        using var win = Registry.CurrentUser.OpenSubKey(Advanced);
        using var mod = Registry.LocalMachine.OpenSubKey(Mod);
        using var sizes = mod?.OpenSubKey("Settings");
        bool locked = Locked();
        bool exact = Available(mod) && sizes != null && !locked && SensorServiceSetup.Supported;
        var dark = !SystemInformation.HighContrast &&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
        var form = new Form {
            Text = Title, StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            AutoScaleMode = AutoScaleMode.Dpi, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = dark ? Color.FromArgb(30,30,33) : SystemColors.Window,
            ForeColor = dark ? Color.WhiteSmoke : SystemColors.WindowText,
            Font = SystemFonts.MessageBoxFont, Padding = new Padding(16)
        };
        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        form.Controls.Add(grid);
        void Note(string text, bool heading = false)
        {
            var label = new Label { Text = text, AutoSize = true, MaximumSize = new Size(425,0),
                Margin = new Padding(3,heading ? 12 : 4,3,6), UseMnemonic = false };
            if (heading) label.ForeColor = SystemInformation.HighContrast ? form.ForeColor :
                MonitorOptions.VisibleAccent(MonitorOptions.ReadAccent(), !dark);
            grid.Controls.Add(label,0,grid.RowCount++);
            grid.SetColumnSpan(label,2);
        }
        void Field(string label, Control input)
        {
            int row = grid.RowCount++;
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left },0,row);
            input.AccessibleName = label;
            input.Width = 180;
            input.BackColor = dark ? Color.FromArgb(48,48,52) : SystemColors.Window;
            input.ForeColor = form.ForeColor;
            grid.Controls.Add(input,1,row);
        }
        NumericUpDown Number(string label, int min, int max, int value, bool enabled = true)
        {
            var box = new NumericUpDown { Minimum = min, Maximum = max, Value = Math.Clamp(value,min,max), Enabled = enabled };
            Field(label,box);
            return box;
        }

        Note("LEGIONSHELL   /   TASKBAR FOLDERS",true);
        var icon = Number("Shortcut icon size",16,40,own?.GetValue("IconSize") as int? ?? 24);
        var gap = Number("Space between shortcuts",0,16,own?.GetValue("Spacing") as int? ?? 4);
        Note("Sizes use display-scaled pixels and apply when you next open the menu.");
        Note("WINDOWS 11   /   APP BUTTONS",true);
        var choice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
            Enabled = !locked && OperatingSystem.IsWindowsVersionAtLeast(10,0,26100) };
        choice.Items.AddRange(new object[] { "Always small", "Never small", "Small when full", "Windows default" });
        int previous = win?.GetValue(Preference) as int? ?? 3;
        choice.SelectedIndex = previous is >= 0 and <= 2 ? previous : 3;
        int initial = choice.SelectedIndex;
        Field("Button size",choice);
        Note(locked ? "Your administrator controls Windows button size." :
            "Requires a Windows build with smaller taskbar buttons. Sign out and back in if changes are delayed.");

        Note("OPTIONAL   /   EXACT WINDOWS SIZES",true);
        if (exact)
        {
            Note("Windhawk · Taskbar height and icon size. Button width includes the icon and both side margins.");
            var boxes = new[] {
                Number("Normal icon",16,48,sizes!.GetValue(Fields[0]) as int? ?? 32),
                Number("Normal button width",16,80,sizes.GetValue(Fields[1]) as int? ?? 44),
                Number("Small icon",12,32,sizes.GetValue(Fields[2]) as int? ?? 16),
                Number("Small button width",12,64,sizes.GetValue(Fields[3]) as int? ?? 32)
            };
            var apply = new Button { Text = "Apply Windhawk sizes for all users...", AutoSize = true };
            grid.Controls.Add(apply,0,grid.RowCount++);
            grid.SetColumnSpan(apply,2);
            apply.Click += async (_,_) =>
            {
                int[] values = boxes.Select(b => (int)b.Value).ToArray();
                if (!Valid(values)) { MessageBox.Show(form, "Each button must be at least as wide as its icon.",Title); return; }
                apply.Enabled = false;
                try
                {
                    using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) {
                        UseShellExecute = true, Verb = "runas", Arguments = "--apply-taskbar-widths " + string.Join(" ",values)
                    }) ?? throw new InvalidOperationException();
                    await p.WaitForExitAsync();
                    if (!form.IsDisposed) MessageBox.Show(form, p.ExitCode == 0 ? "Windhawk sizes saved." : "Unable to update Windhawk settings.",Title);
                }
                catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { }
                catch (Exception ex) { if (!form.IsDisposed) MessageBox.Show(form,ex.Message,Title); }
                finally { if (!form.IsDisposed) apply.Enabled = true; }
            };
        }
        else Note("Exact Windows icon spacing requires the enabled Windhawk “Taskbar height and icon size” module and LegionShell in its default folder. No module is installed by LegionShell.");
        var save = new Button { Text = "Save", AutoSize = true, Anchor = AnchorStyles.Right };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        grid.Controls.Add(save,0,grid.RowCount);
        grid.Controls.Add(cancel,1,grid.RowCount++);
        form.AcceptButton = save;
        form.CancelButton = cancel;
        save.Click += (_,_) =>
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(TaskbarFolders.Key);
                key.SetValue("IconSize",(int)icon.Value);
                key.SetValue("Spacing",(int)gap.Value);
                if (choice.Enabled && initial != choice.SelectedIndex && !Locked())
                {
                    using var shell = Registry.CurrentUser.OpenSubKey(Advanced,true) ?? throw new InvalidOperationException("Explorer settings unavailable.");
                    if (choice.SelectedIndex == 3) shell.DeleteValue(Preference,false);
                    else shell.SetValue(Preference,choice.SelectedIndex,RegistryValueKind.DWord);
                    SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,"TraySettings",2,100,out _);
                }
                form.Close();
            }
            catch (Exception ex) { MessageBox.Show(form,ex.Message,Title); }
        };
        return form;
    }

    internal static bool Verify()
    {
        using var form = Build();
        return form.AcceptButton != null && form.CancelButton != null &&
            Valid(new[] { 32,44,16,32 }) && !Valid(new[] { 40,16,16,32 }) && !Valid(new[] { 16,200,16,32 });
    }
}
