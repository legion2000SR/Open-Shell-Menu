using Microsoft.Win32;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class TaskbarFolders : IDisposable
{
    internal const string Key = @"Software\OpenShell\LegionShell\TaskbarFolders";
    private const int Limit = 80;
    private readonly ContextMenuStrip menu = new();
    private readonly List<string> pins;
    private readonly int gap;
    private Action? selected;
    private readonly Dictionary<string, Bitmap> icons = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string id);

    private TaskbarFolders(List<string> paths, int size, int spacing)
    {
        pins = paths;
        int dpi = menu.DeviceDpi;
        int Scale(int n) => (n * dpi + 48) / 96;
        int pixels = Scale(Math.Clamp(size, 16, 40));
        gap = Scale(Math.Clamp(spacing, 0, 16));
        menu.ImageScalingSize = new Size(pixels, pixels);
        TemperatureMenuRenderer.Apply(menu);
        foreach (string pin in paths) AddPath(menu.Items, pin[2..], pin[0] == 'D', 0);
        if (paths.Count != 0) menu.Items.Add(new ToolStripSeparator());
        if (paths.Count < 24)
        {
            Command(menu.Items, "Add folder...", () => Add(true));
            Command(menu.Items, "Add app or shortcut...", () => Add(false));
        }
        if (paths.Count > 0)
        {
            var remove = Submenu(menu.Items, "Remove shortcut");
            foreach (string pin in paths)
                Command(remove.DropDownItems, Escape(pin[2..]), () => { pins.Remove(pin); Save(); });
        }
        Command(menu.Items, "Taskbar icon layout...", TaskbarLayout.ShowDialog);
    }

    private static string Escape(string s) => s.Replace("&", "&&");
    private static string Label(string path)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return Escape(name.Length > 0 ? name : path);
    }

    private void Save()
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        key.SetValue("Shortcuts", pins.ToArray(), RegistryValueKind.MultiString);
    }

    private void Add(bool folder)
    {
        using var browse = new FolderBrowserDialog { Description = "Choose a taskbar folder" };
        using var file = new OpenFileDialog { Filter = "Apps and shortcuts|*.exe;*.lnk;*.url|All files|*.*",
            DereferenceLinks = false };
        if ((folder ? browse.ShowDialog() : file.ShowDialog()) != DialogResult.OK) return;
        string pin = folder ? "D|" + browse.SelectedPath : "F|" + file.FileName;
        if (!pins.Contains(pin, StringComparer.OrdinalIgnoreCase)) { pins.Add(pin); Save(); }
    }

    private ToolStripMenuItem Command(ToolStripItemCollection items, string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => selected = action;
        items.Add(item);
        return item;
    }

    private ToolStripMenuItem Submenu(ToolStripItemCollection items, string text)
    {
        var item = new ToolStripMenuItem(text);
        items.Add(item);
        item.DropDown.Renderer = menu.Renderer;
        item.DropDown.BackColor = menu.BackColor;
        item.DropDown.ForeColor = menu.ForeColor;
        item.DropDown.ImageScalingSize = menu.ImageScalingSize;
        return item;
    }

    private Bitmap ImageFor(string path, bool directory, bool pinned)
    {
        string id = directory ? "folder" : pinned ? "app:" + path : "file";
        if (icons.TryGetValue(id, out var bitmap)) return bitmap;
        if (!directory && pinned && !path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            try
            {
                using var associated = Icon.ExtractAssociatedIcon(path);
                if (associated != null) return icons[id] = associated.ToBitmap();
            }
            catch (Exception) { /* Unavailable pinned file. */ }
        }
        var image = new Bitmap(40, 40);
        using var g = Graphics.FromImage(image);
        if (directory)
        {
            g.FillRectangle(Brushes.DarkGoldenrod, 2, 6, 16, 7);
            g.FillRectangle(Brushes.Goldenrod, 2, 10, 36, 24);
            g.FillRectangle(Brushes.Gold, 2, 15, 36, 19);
        }
        else
        {
            g.FillRectangle(Brushes.SlateGray, 7, 3, 26, 34);
            g.FillRectangle(Brushes.WhiteSmoke, 9, 5, 22, 30);
            for (int i = 12; i <= 26; i += 7) g.FillRectangle(Brushes.SteelBlue, 12, i, 16, 2);
        }
        return icons[id] = image;
    }

    private static void Open(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

    private void AddPath(ToolStripItemCollection items, string path, bool folder, int depth)
    {
        bool expand = folder && depth < 10;
        var item = expand ? Submenu(items, Label(path)) : Command(items, Label(path), () => Open(path));
        item.ToolTipText = path;
        item.Image = ImageFor(path, folder, depth == 0);
        item.Margin = new Padding(0, gap / 2, 0, gap - gap / 2);
        if (!expand) return;
        var list = item.DropDownItems;
        Command(list, "Open folder", () => Open(path));
        list.Add(new ToolStripSeparator());
        var placeholder = new ToolStripMenuItem("Loading...") { Enabled = false };
        list.Add(placeholder);
        bool started = false;
        item.DropDownOpening += async (_, _) =>
        {
            if (started) return;
            started = true;
            try
            {
                var entries = await Task.Run(() => Entries(path));
                if (menu.IsDisposed || item.IsDisposed) return;
                foreach (var entry in entries.Take(Limit))
                    AddPath(list, entry.FullName, entry is DirectoryInfo, depth + 1);
                if (entries.Length == 0) placeholder.Text = "Empty folder";
                else if (entries.Length > Limit) placeholder.Text = "More items in Open folder";
                else { list.Remove(placeholder); placeholder.Dispose(); }
            }
            catch (Exception)
            {
                if (!placeholder.IsDisposed) placeholder.Text = "Folder unavailable";
            }
        };
    }

    private static FileSystemInfo[] Entries(string path) =>
        new DirectoryInfo(path).EnumerateFileSystemInfos("*", new EnumerationOptions {
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System, IgnoreInaccessible = false
        }).Take(Limit + 1).OrderByDescending(f => f is DirectoryInfo)
          .ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    internal static void Show()
    {
        SetCurrentProcessExplicitAppUserModelID("LegionShell.TaskbarFolders");
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        var pins = (key?.GetValue("Shortcuts") as string[] ??
            new[] { "D|" + Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
            .Where(x => (x.StartsWith("D|") || x.StartsWith("F|")) && Path.IsPathFullyQualified(x[2..]))
            .Take(24).ToList();
        using var popup = new TaskbarFolders(pins, key?.GetValue("IconSize") as int? ?? 24,
            key?.GetValue("Spacing") as int? ?? 4);
        void Display(object? sender, EventArgs args)
        {
            Application.Idle -= Display;
            var pt = Cursor.Position;
            var work = Screen.FromPoint(pt).WorkingArea;
            popup.menu.Show(new Point(Math.Clamp(pt.X, work.Left, work.Right - 1),
                Math.Clamp(pt.Y, work.Top, work.Bottom - 1)),
                pt.Y > work.Top + work.Height / 2 ? ToolStripDropDownDirection.AboveRight : ToolStripDropDownDirection.BelowRight);
        }
        popup.menu.Closed += (_, _) => Application.ExitThread();
        Application.Idle += Display;
        Application.Run();
        popup.selected?.Invoke();
    }

    internal static bool Verify()
    {
        var dir = Directory.CreateTempSubdirectory("LegionFolders");
        try
        {
            Directory.CreateDirectory(Path.Combine(dir.FullName, "A&B"));
            File.WriteAllText(Path.Combine(dir.FullName, "test.txt"), "");
            var entries = Entries(dir.FullName);
            using var popup = new TaskbarFolders(new() { "D|" + dir.FullName }, 24, 6);
            var folder = (ToolStripMenuItem)popup.menu.Items[0];
            popup.menu.Show(new Point(12,12));
            folder.ShowDropDown();
            var wait = Stopwatch.StartNew();
            while (folder.DropDownItems.Count < 4 && wait.ElapsedMilliseconds < 5000)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
            bool expanded = folder.DropDownItems.Count == 4 &&
                folder.DropDownItems[2].Text == "A&&B" && folder.DropDownItems[3].Text == "test.txt";
            folder.HideDropDown();
            popup.menu.Close();
            return expanded && entries.Length == 2 && entries[0] is DirectoryInfo &&
                Label(entries[0].FullName) == "A&&B" && folder.HasDropDownItems &&
                folder.Image != null && folder.Margin.Vertical == popup.gap &&
                popup.menu.ImageScalingSize.Width > 0;
        }
        finally { dir.Delete(true); }
    }

    public void Dispose()
    {
        menu.Dispose();
        foreach (var image in icons.Values) image.Dispose();
    }
}
