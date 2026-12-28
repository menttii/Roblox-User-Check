using System.Drawing.Drawing2D;
using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;

class RobloxNames : Form
{
    static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Saved = Path.Combine(Dir, "roblox_available.txt");
    static readonly string State = Path.Combine(Dir, ".roblox-cooldown.json");
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
    readonly Random random = new Random();
    static readonly Color accent = C("80DFBB");
    readonly TextBox input = new TextBox();
    readonly ListBox list = new ListBox();
    readonly Label length;
    int chosenLength = 7;
    readonly List<Control> actions = new List<Control>();
    readonly Label result, detail, count;
    readonly Button stop;
    CancellationTokenSource pending;
    const int MaxInFlight = 12;
    readonly CheckBox digits, underscore, continuous;
    double offlineUntil;
    int found;
    int failureCount;
    string retryReason;
    int networkFailures;
    double lastRequest;
    const double MinInterval = 1.0 / 40;
    readonly SemaphoreSlim dispatch = new SemaphoreSlim(1, 1);
    double spacing = MinInterval, next, blocked;
    int window = 1;
    double latency;
    DateTime stateStamp;
    double localDeadline;
    int tries;
    bool paused;
    readonly Stopwatch clock = new Stopwatch();
    readonly Dictionary<string, double> recent =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    readonly Button pause;
    readonly Label total, rate, elapsed, notice;
    readonly ToolTip hints = new ToolTip();
    readonly TextBox filter = new TextBox();
    readonly List<string> saved = new List<string>();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 250 };
    static Color C(string value)
    {
        return ColorTranslator.FromHtml("#" + value);
    }
    readonly Label empty;
    static readonly Color bg = C("141517"), side = C("1B1C1F"), line = C("323438"), field = C("24262A"),
                          dim = C("A5A8AF"), text = C("F2F2F3"), orange = C("FFAA61");
    readonly float scale;
    readonly Label brand, platform, savedHeading, prompt, quick, statusHint;
    readonly Label[] metricTitles = new Label[3];
    readonly Button check, minus, plus, custom, copy, verify, open;
    readonly Button[] presets = new Button[3];
    readonly ListBox history = new ListBox();

    int divider;
    bool built;

    int Px(int n)
    {
        return (int)Math.Round(n * scale);
    }
    Font Face(float size, bool bold = false, bool mono = false)
    {
        return new Font(mono   ? "Consolas"
                        : bold ? "Segoe UI Semibold"
                               : "Segoe UI",
                        size * scale, FontStyle.Regular, GraphicsUnit.Pixel);
    }
    static GraphicsPath Shape(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
    void Box(Graphics g, Rectangle r, Color fill, Color stroke, int radius = 7)
    {
        using (var path = Shape(r, Px(radius))) using (var brush = new SolidBrush(fill)) using (
            var pen = new Pen(stroke, scale))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
    }
    static void Mark(Graphics g, Color color)
    {
        using (var p = new Pen(color, 5))
        {
            p.LineJoin = LineJoin.Bevel;
            g.DrawLines(p, new[] { new Point(3, 26), new Point(3, 4), new Point(24, 25), new Point(24, 3) });
            g.DrawLine(p, 12, 4, 16, 8);
            g.DrawLine(p, 11, 21, 15, 25);
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);
    void SetIcon()
    {
        using (var bmp = new Bitmap(32, 32)) using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(2, 1);
            Mark(g, orange);
            IntPtr ptr = bmp.GetHicon();
            try
            {
                using (var ico = Icon.FromHandle(ptr)) Icon = (Icon)ico.Clone();
            }
            finally
            {
                DestroyIcon(ptr);
            }
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!built)
            return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = Px(26), right = divider - x;
        using (var b = new SolidBrush(side)) g.FillRectangle(b, divider, 0, Width, Height);
        using (var pen = new Pen(line, scale))
        {
            g.DrawLine(pen, divider, 0, divider, Height);
            g.DrawLine(pen, x, Px(67), right, Px(67));
            g.DrawLine(pen, x, Px(255), right, Px(255));
            g.DrawLine(pen, x, Px(405), right, Px(405));
            g.DrawLine(pen, divider + Px(22), copy.Top - Px(15), ClientSize.Width - Px(22),
                       copy.Top - Px(15));
            g.DrawLine(pen, Px(196), Px(25), Px(196), Px(46));
        }
        var transform = g.Save();
        g.TranslateTransform(x, Px(20));
        g.ScaleTransform(scale, scale);
        Mark(g, orange);
        g.Restore(transform);
        Box(g, new Rectangle(x, Px(120), check.Left - Px(11) - x, Px(45)), field,
            input.Focused ? orange : line);
        Box(g, new Rectangle(divider + Px(22), Px(75), ClientSize.Width - divider - Px(44), Px(37)), bg,
            filter.Focused ? orange : line);
        using (var p = new Pen(dim, 1.6f * scale))
        {
            g.DrawEllipse(p, divider + Px(35), Px(87), Px(10), Px(10));
            g.DrawLine(p, divider + Px(44), Px(96), divider + Px(49), Px(101));
        }
        using (var f = Face(18, true)) TextRenderer.DrawText(g, "@", f, new Point(x + Px(11), Px(130)), dim);
        using (var p = new Pen(orange, 2 * scale))
        {
            int a = divider + Px(24);
            g.DrawLines(p, new[] { new Point(a, Px(44)), new Point(a, Px(26)), new Point(a + Px(13), Px(26)),
                                   new Point(a + Px(13), Px(44)), new Point(a + Px(7), Px(39)),
                                   new Point(a, Px(44)) });
        }
        using (var brush = new SolidBrush(paused            ? orange
                                          : pending != null ? accent
                                                            : dim))
            g.FillEllipse(brush, x, Px(279), Px(8), Px(8));
        using (var pen = new Pen(line, scale)) for (int i = 1; i < 3; i++)
        {
            int mx = x + i * (right - x) / 3;
            g.DrawLine(pen, mx, Px(308), mx, Px(350));
        }
    }
    Label Caption(string value, int size, Color fg, bool bold = false, bool sidebar = false)
    {
        var l = new Label { Text = value,
                            Font = Face(size, bold),
                            UseMnemonic = false,
                            AutoEllipsis = true,
                            ForeColor = fg,
                            BackColor = sidebar ? side : bg,
                            TextAlign = ContentAlignment.MiddleLeft };
        Controls.Add(l);
        return l;
    }
    Button Btn(string value, Action click, bool primary = false, bool lockable = true, bool sidebar = false)
    {
        var b = new Button { Text = value,
                             Font = Face(14, true),
                             FlatStyle = FlatStyle.Flat,
                             BackColor = sidebar ? side : bg,
                             Cursor = Cursors.Hand,
                             TabStop = true };
        b.FlatAppearance.BorderSize = 0;
        b.Paint += (s, e) =>
        {
            var g = e.Graphics;
            g.Clear(b.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool hover = b.Enabled && b.ClientRectangle.Contains(b.PointToClient(Cursor.Position));
            Color fill = primary ? orange : field, fg = primary ? bg : text;
            if (b == stop)
            {
                fill = C("402427");
                fg = C("FFA9A9");
            }
            if (hover)
                fill = ControlPaint.Light(fill, 0.13f);
            if (!b.Enabled)
            {
                fill = C("202124");
                fg = C("90939B");
            }
            Box(g, new Rectangle(1, 1, b.Width - 3, b.Height - 3), fill,
                b.Focused              ? text
                : primary && b.Enabled ? fill
                                       : line);
            TextRenderer.DrawText(g, b.Text, b.Font, b.ClientRectangle, fg,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        };
        b.Click += (s, e) => click();
        Controls.Add(b);
        if (lockable)
            actions.Add(b);
        return b;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",
                                              CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr show, string value);
    void Field(TextBox box, int size, Color color, string title)
    {
        box.Font = Face(size);
        box.BorderStyle = BorderStyle.None;
        box.BackColor = color;
        box.ForeColor = text;
        box.AccessibleName = title;
        box.MaxLength = 32;
        box.GotFocus += (s, e) => Invalidate();
        box.LostFocus += (s, e) => Invalidate();
        Controls.Add(box);
        Shown += (s, e) => SendMessage(box.Handle, 0x1501, new IntPtr(1), title);
    }
    CheckBox Option(string title, bool lockable)
    {
        var item = new CheckBox { Text = title,    Checked = true,        ForeColor = text, BackColor = bg,
                                  Font = Face(13), Cursor = Cursors.Hand, AutoSize = false };
        if (lockable)
            actions.Add(item);
        Controls.Add(item);
        return item;
    }
    void Place(Control c, int x, int y, int w, int h)
    {
        c.SetBounds(x, Px(y), w, Px(h));
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (!built)
            return;
        int width = ClientSize.Width, height = ClientSize.Height;
        int rail = Math.Max(Px(286), Math.Min(Px(375), width / 3));
        divider = width - rail;
        int x = Px(26), w = divider - x * 2, r = divider - x, a = divider + Px(22), rw = rail - Px(44);
        Place(brand, Px(66), 14, Px(126), 40);
        Place(platform, Px(213), 19, r - Px(213), 31);
        Place(savedHeading, a + Px(28), 15, rw - Px(100), 39);
        Place(count, a + rw - Px(68), 15, Px(68), 39);
        Place(filter, a + Px(36), 84, rw - Px(48), 24);
        Place(prompt, x, 78, w, 36);
        Place(check, r - Px(103), 119, Px(104), 48);
        Place(input, x + Px(39), 131, w - Px(166), 28);
        int gap = Px(5), b = (w - Px(238)) / 3;
        Place(quick, x, 176, Px(65), 35);
        for (int i = 0; i < 3; i++)
            Place(presets[i], x + Px(67) + i * b, 176, b - gap, 35);
        Place(minus, r - Px(164), 176, Px(32), 35);
        Place(length, r - Px(132), 176, Px(32), 35);
        Place(plus, r - Px(100), 176, Px(32), 35);
        Place(custom, r - Px(64), 176, Px(65), 35);
        Place(digits, x, 214, Px(122), 32);
        Place(underscore, x + Px(130), 214, Px(142), 32);
        Place(continuous, x + Px(282), 214, w - Px(282), 32);
        int reserve = stop.Visible ? Px(172) : 0;
        Place(result, x + Px(17), 265, w - reserve - Px(17), 34);
        Place(detail, x, 301, w, 24);
        Place(pause, r - Px(166), 265, Px(88), 34);
        Place(stop, r - Px(72), 265, Px(72), 34);
        Label[] values = { total, rate, elapsed };
        for (int i = 0; i < 3; i++)
        {
            int left = x + w * i / 3 + (i == 0 ? 0 : Px(19));
            Place(values[i], left, 328, w / 3 - Px(21), 36);
            Place(metricTitles[i], left, 364, w / 3 - Px(21), 24);
        }
        Place(statusHint, x, 413, w, 36);
        history.SetBounds(x, Px(455), w, height - Px(473));
        empty.SetBounds(x, Px(451), w, height - Px(475));
        int y = height - Px(99);
        list.SetBounds(a, Px(126), rw, y - Px(181));
        notice.SetBounds(a, y - Px(51), rw, Px(30));
        copy.SetBounds(a, y, rw / 2 - gap, Px(36));
        verify.SetBounds(a + rw / 2 + gap, y, rw / 2 - gap, Px(36));
        open.SetBounds(a, y + Px(42), rw, Px(36));
    }
    public RobloxNames()
    {
        SuspendLayout();
        Text = "NameScout - Roblox Username Checker";
        BackColor = bg;
        ForeColor = text;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoScaleMode = AutoScaleMode.None;
        using (var g = CreateGraphics()) scale = g.DpiX / 96f;
        StartPosition = FormStartPosition.CenterScreen;
        SetIcon();
        MinimumSize = SizeFromClientSize(new Size(Px(800), Px(552)));
        ClientSize = new Size(Math.Min(Px(970), Screen.PrimaryScreen.WorkingArea.Width - Px(28)),
                              Math.Min(Px(630), Screen.PrimaryScreen.WorkingArea.Height - Px(60)));
        brand = Caption("NameScout", 21, text, true);
        platform = Caption("Roblox username checker", 14, dim);
        savedHeading = Caption("Saved names", 19, text, true, true);
        count = Caption("0", 15, orange, true, true);
        count.TextAlign = ContentAlignment.MiddleRight;
        prompt = Caption("Check a username", 20, text, true);
        Field(input, 17, field, "Enter a username or type 4l");
        actions.Add(input);
        check = Btn("Check", CheckInput, true);
        AcceptButton = check;
        digits = Option("Digits 0-9", true);
        underscore = Option("Underscore _", true);
        continuous = Option("Keep searching", false);
        hints.SetToolTip(continuous, "Save each available name and continue until you press Stop.");
        hints.SetToolTip(underscore, "Allow one underscore between letters or digits.");
        quick = Caption("Random", 13, dim);
        for (int i = 0; i < 3; i++)
        {
            int n = i + 4;
            presets[i] = Btn(n + " chars", () => Start(null, n));
            hints.SetToolTip(presets[i], "Find an available " + n + "-character name");
        }
        minus = Btn("-", () => SetLength(-1));
        minus.AccessibleName = "Shorter";
        plus = Btn("+", () => SetLength(1));
        plus.AccessibleName = "Longer";
        length = Caption("7", 15, text, true);
        length.TextAlign = ContentAlignment.MiddleCenter;
        custom = Btn("Find", () => Start(null, chosenLength));
        hints.SetToolTip(custom, "Find a name with the selected length (3-20 characters)");
        result = Caption("Ready", 17, text, true);
        detail = Caption("Choose a length to search, or enter a name above.", 14, dim);
        detail.TextChanged += (s, e) => hints.SetToolTip(detail, detail.Text);
        pause = Btn("Pause", TogglePause, false, false);
        stop = Btn("Stop", Cancel, false, false);
        stop.Visible = pause.Visible = stop.Enabled = pause.Enabled = false;
        CancelButton = stop;
        total = Caption("0", 24, text, true);
        rate = Caption("--", 24, orange, true);
        elapsed = Caption("00:00", 24, text, true);
        string[] labels = { "Checked", "Checks per sec", "Elapsed" };
        for (int i = 0; i < 3; i++)
            metricTitles[i] = Caption(labels[i], 13, dim);
        statusHint = Caption("Activity", 16, text, true);
        empty = Caption("Your recent checks will appear here.", 14, dim);
        empty.TextAlign = ContentAlignment.MiddleCenter;
        ConfigureList(history, false);
        history.Visible = false;
        history.Click += (s, e) =>
        {
            if (pending == null && history.SelectedItem != null)
            {
                input.Text = ((Entry)history.SelectedItem).Name;
                input.Focus();
                input.SelectAll();
            }
        };
        Field(filter, 14, bg, "Filter saved names");
        filter.TextChanged += (s, e) => Filter();
        filter.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Copy();
            }
        };
        ConfigureList(list, true);
        list.DoubleClick += (s, e) => Copy();
        list.KeyDown += (s, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                e.SuppressKeyPress = true;
                Copy();
            }
        };
        notice = Caption("", 13, dim, false, true);
        copy = Btn("Copy", Copy, false, false, true);
        verify = Btn("Check again",
                     () =>
                     {
                         if (list.SelectedItem == null)
                             return;
                         string selected = list.SelectedItem.ToString();
                         input.Text = selected;
                         CheckInput(true);
                     },
                     false, true, true);
        open = Btn("Open saved file", OpenSaved, false, false, true);
        timer.Tick += (s, e) => Stats();
        Shown += (s, e) =>
        {
            try
            {
                Reload();
                input.Focus();
            }
            catch (Exception ex)
            {
                Report("Cannot read saved names", ex.Message);
            }
        };
        FormClosing += (s, e) =>
        {
            timer.Stop();
            Cancel();
        };
        built = true;
        ResumeLayout(true);
    }

    sealed class Entry
    {
        public string Name, Time;
        public int Code;
        public override string ToString()
        {
            return Name;
        }
    }
    void ConfigureList(ListBox box, bool savedList)
    {
        box.IntegralHeight = false;
        box.BackColor = savedList ? side : bg;
        box.BorderStyle = BorderStyle.None;
        box.Font = Face(15, false, true);
        box.ForeColor = text;
        box.ItemHeight = Px(35);
        box.DrawMode = DrawMode.OwnerDrawFixed;
        box.Cursor = Cursors.Hand;
        box.AccessibleName = savedList ? "Saved names" : "Recent checks";
        box.DrawItem += (s, e) =>
        {
            if (e.Index < 0 || e.Index >= box.Items.Count)
                return;
            bool active = (e.State & DrawItemState.Selected) != 0;
            var rect = e.Bounds;
            using (var brush = new SolidBrush(active ? (savedList ? C("3C3028") : field) : box.BackColor))
                e.Graphics.FillRectangle(brush, rect);
            if (active && savedList)
                using (var brush = new SolidBrush(orange))
                    e.Graphics.FillRectangle(brush, 0, rect.Top, Px(3), rect.Height);
            rect.Inflate(-Px(10), 0);
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.NoPrefix;
            if (!savedList)
            {
                var entry = (Entry)box.Items[e.Index];
                var stamp = new Rectangle(rect.Right - Px(82), rect.Top, Px(82), rect.Height);
                TextRenderer.DrawText(e.Graphics, entry.Time, notice.Font, stamp, dim,
                                      flags | TextFormatFlags.Right);
                var state = new Rectangle(rect.Right - Px(185), rect.Top, Px(93), rect.Height);
                string name = entry.Code == 0 ? "Available" : entry.Code == 1 ? "Taken" : "Rejected";
                TextRenderer.DrawText(e.Graphics, name, notice.Font, state,
                                      entry.Code == 0   ? accent
                                      : entry.Code == 1 ? dim
                                                        : Color.Salmon,
                                      flags);
                rect.Width -= Px(190);
            }
            TextRenderer.DrawText(e.Graphics, "@" + box.Items[e.Index], box.Font, rect,
                                  active && savedList ? orange : text, flags);
        };
        Controls.Add(box);
    }
    void Running(bool busy, bool automatic)
    {
        Invalidate();
        SuspendLayout();
        stop.Enabled = stop.Visible = busy;
        pause.Enabled = pause.Visible = busy && automatic;
        ResumeLayout(true);
        PerformLayout();
        Invalidate();
    }
    void SetLength(int delta)
    {
        chosenLength = Math.Max(3, Math.Min(20, chosenLength + delta));
        length.Text = chosenLength.ToString();
    }
    void Cancel()
    {
        if (pending != null)
            pending.Cancel();
    }
    void TogglePause()
    {
        if (pending == null)
            return;
        paused = !paused;
        pause.Text = paused ? "Resume" : "Pause";
        if (paused)
        {
            clock.Stop();
            result.Text = "Paused";
            Invalidate();
            detail.Text = "Resume to continue this search.";
        }
        else
        {
            clock.Start();
            Invalidate();
            if (result.Text == "Paused" || result.Text == "Roblox cooldown" ||
                result.Text == "Retrying connection")
                result.Text = "Searching";
        }
    }
    void OpenSaved()
    {
        try
        {
            if (!File.Exists(Saved))
            {
                notice.Text = "No matches saved yet.";
                return;
            }
            Process.Start(
                new ProcessStartInfo("notepad.exe", "\"" + Saved + "\"") { UseShellExecute = false });
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message);
        }
    }
    void Copy()
    {
        if (list.SelectedItem == null)
        {
            notice.Text = "Select a name first.";
            return;
        }
        try
        {
            Clipboard.SetText(list.SelectedItem.ToString());
            notice.Text = "Copied " + list.SelectedItem;
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message);
        }
    }
    void Filter()
    {
        list.BeginUpdate();
        list.Items.Clear();
        foreach (string line in saved)
            if (line.IndexOf(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                list.Items.Add(line);
        if (list.Items.Count > 0)
            list.SelectedIndex = 0;
        list.EndUpdate();
        notice.Text = list.Items.Count > 0 ? "Double-click a name to copy."
                      : saved.Count == 0   ? "Nothing saved yet."
                                           : "No matching names.";
        count.Text =
            filter.Text.Length == 0 ? saved.Count.ToString() : list.Items.Count + " / " + saved.Count;
    }
    void Reload()
    {
        saved.Clear();
        if (File.Exists(Saved))
            saved.AddRange(File.ReadAllLines(Saved)
                               .Select(x => x.Trim())
                               .Where(x => x.Length > 0)
                               .Reverse()
                               .Distinct(StringComparer.OrdinalIgnoreCase));
        Filter();
    }
    void Stats()
    {
        if (pending != null && !paused && tries == 0 && lastRequest > 0 &&
            Now() >= blocked && Now() >= offlineUntil && Now() - lastRequest >= 1)
        {
            result.Text = "Waiting for Roblox";
            detail.Text = (networkFailures == 0 ? "Connecting" : retryReason + "  Retry " + networkFailures)
                          + "  /  " + (int)(Now() - lastRequest) + "s";
        }
        total.Text = tries.ToString("N0");
        rate.Text = tries < 2 ? "--" : (tries / Math.Max(clock.Elapsed.TotalSeconds, 0.001)).ToString("0.0");
        elapsed.Text = ((int)clock.Elapsed.TotalMinutes).ToString("00") + ":" +
                       clock.Elapsed.Seconds.ToString("00") + "." + (clock.Elapsed.Milliseconds / 100);
    }
    void History(string name, int code)
    {
        empty.Visible = false;
        history.Visible = true;
        history.BeginUpdate();
        history.Items.Insert(
            0, new Entry { Name = name, Code = code, Time = DateTime.Now.ToString("HH:mm:ss") });
        if (history.Items.Count > 100)
            history.Items.RemoveAt(100);
        history.TopIndex = 0;
        history.EndUpdate();
    }
    void Report(string title, string info, bool good = false)
    {
        result.Text = title;
        result.ForeColor = good ? accent : text;
        detail.Text = info;
    }
    void CheckInput()
    {
        CheckInput(false);
    }
    void CheckInput(bool exact)
    {
        string name = input.Text.Trim();
        var m = Regex.Match(name, @"^(?:search\s+([0-9]{1,2})l?|([0-9]{1,2})l)$", RegexOptions.IgnoreCase);
        if (!exact && m.Success)
        {
            int n = int.Parse(m.Groups[1].Value + m.Groups[2].Value);
            if (n >= 3 && n <= 20)
                Start(null, n);
            else
                Report("Choose 3 to 20 letters", "Example: 5l");
            return;
        }
        if (name.StartsWith("@"))
            name = name.Substring(1);
        if (name.Length < 3 || name.Length > 20 || !Regex.IsMatch(name, @"^[a-zA-Z0-9]+(_[a-zA-Z0-9]+)?$"))
        {
            Report("Check the spelling",
                   "Use 3 to 20 letters or digits with at most one underscore between them.");
            return;
        }
        Start(name, 0);
    }
    // A step coprime to the alphabet size visits every combination exactly once.
    IEnumerable<string> Words(int n, string alphabet)
    {
        int radix = alphabet.Length;
        int[] values = new int[n], step = new int[n];
        char[] word = new char[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = random.Next(radix);
            step[i] = random.Next(radix);
        }
        while (step[0] % 2 == 0 || step[0] % (radix == 36 ? 3 : 13) == 0)
            step[0] = random.Next(1, radix);
        var initial = (int[])values.Clone();
        do
        {
            for (int i = 0; i < n; i++)
                word[i] = alphabet[values[i]];
            yield return new string(word);
            int carry = 0;
            for (int i = 0; i < n; i++)
            {
                int v = values[i] + step[i] + carry;
                carry = v / radix;
                values[i] = v % radix;
            }
        } while (!values.SequenceEqual(initial));
    }
    IEnumerable<string> Names(int n)
    {
        string alphabet = "abcdefghijklmnopqrstuvwxyz" + (digits.Checked ? "0123456789" : "");
        if (!underscore.Checked)
        {
            foreach (var word in Words(n, alphabet))
                yield return word;
            yield break;
        }
        // Mix valid separator positions into the search without retrying duplicates.
        using (var plain = Words(n, alphabet).GetEnumerator()) using (
            var marked = WithSeparator(n, alphabet).GetEnumerator())
        {
            bool morePlain = true, moreMarked = true;
            while (morePlain || moreMarked)
            {
                for (int i = 0; i < 2 && morePlain; i++)
                {
                    morePlain = plain.MoveNext();
                    if (morePlain)
                        yield return plain.Current;
                }
                if (moreMarked && (moreMarked = marked.MoveNext()))
                    yield return marked.Current;
            }
        }
    }
    IEnumerable<string> WithSeparator(int n, string alphabet)
    {
        var sources = Enumerable.Range(1, n - 2).Select(i => Words(n - 1, alphabet).GetEnumerator()).ToList();
        try
        {
            bool more;
            do
            {
                more = false;
                for (int i = 0; i < sources.Count; i++)
                {
                    if (!sources[i].MoveNext())
                        continue;
                    more = true;
                    yield return sources[i].Current.Insert(i + 1, "_");
                }
            } while (more);
        }
        finally
        {
            foreach (var source in sources)
                source.Dispose();
        }
    }
    static double Now()
    {
        return (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
    }
    void Schedule(double seconds, bool limited)
    {
        string tmp = State + ".new";
        File.WriteAllText(
            tmp, json.Serialize(new { until = Now() + seconds, limited = limited, interval = spacing }));
        if (File.Exists(State))
            File.Replace(tmp, State, null);
        else
            File.Move(tmp, State);
    }
    async Task Wait(CancellationToken token)
    {
        double until = next;
        bool limited = false;
        // Read the saved cooldown only when the file changes.
        var stamp = File.GetLastWriteTimeUtc(State);
        if (stamp != stateStamp && File.Exists(State))
        {
            var data = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(State));
            stateStamp = stamp;
            localDeadline = Convert.ToDouble(data["until"]);
            until = Math.Max(until, localDeadline);
            if ((bool)data["limited"])
                blocked = Math.Max(blocked, Convert.ToDouble(data["until"]));
            limited = (bool)data["limited"] && until > Now();
            if (limited)
                spacing = Math.Max(spacing, Convert.ToDouble(data["interval"]));
        }
        until = Math.Max(until, localDeadline);
        while (paused || Math.Max(until, Math.Max(Math.Max(next, offlineUntil), blocked)) > Now())
        {
            until = Math.Max(until, Math.Max(Math.Max(next, offlineUntil), blocked));
            limited = blocked > Now();
            if (!paused && offlineUntil > Now() && !limited)
            {
                result.Text = "Retrying connection";
                detail.Text = retryReason + "  Retrying in " + Math.Ceiling(offlineUntil - Now()) + "s";
            }
            if (!paused && limited)
            {
                int left = (int)Math.Ceiling(until - Now());
                result.Text = "Roblox cooldown";
                detail.Text = "Resuming in " + left / 60 + ":" + (left % 60).ToString("00");
            }
            await Task.Delay(
                paused ? 100 : Math.Max(1, (int)Math.Min(200, Math.Ceiling((until - Now()) * 1000))), token);
        }
        if (result.Text == "Paused" || result.Text == "Roblox cooldown" ||
            result.Text == "Retrying connection")
            result.Text = "Searching";
    }
    static double Header(HttpResponseMessage response, string key, double fallback)
    {
        IEnumerable<string> values;
        double value;
        return response.Headers.TryGetValues(key, out values) &&
                       double.TryParse(values.First(), NumberStyles.Float, CultureInfo.InvariantCulture,
                                       out value) &&
                       value >= 0 && !double.IsInfinity(value)
                   ? value
                   : fallback;
    }
    static double Delay(HttpResponseMessage response)
    {
        double wait = 0;
        var retry = response.Headers.RetryAfter;
        if (retry != null)
        {
            if (retry.Delta.HasValue)
                wait = retry.Delta.Value.TotalSeconds;
            if (retry.Date.HasValue)
                wait = (retry.Date.Value - DateTimeOffset.UtcNow).TotalSeconds;
        }
        IEnumerable<string> values;
        double reset;
        if (response.Headers.TryGetValues("X-RateLimit-Reset", out values) &&
            double.TryParse(values.First(), NumberStyles.Float, CultureInfo.InvariantCulture, out reset))
            wait = Math.Max(wait, reset);
        return wait > 0 ? Math.Ceiling(wait) : 60;
    }
    void NetworkDelay(string reason)
    {
        if (offlineUntil > Now())
            return;
        window = 1;
        retryReason = reason;
        networkFailures++;
        failureCount = Math.Min(failureCount + 1, 6);
        offlineUntil = Now() + Math.Min(60, 1 << failureCount);
    }
    async Task<int> Validate(string name, CancellationToken token)
    {
        string url = "https://auth.roblox.com/v1/usernames/" +
                     "validate?request.context=Signup&request.birthday=2000-01-01&request.username=" +
                     Uri.EscapeDataString(name);
        while (true)
        {
            // Serialize start times, not the network round trips.
            await dispatch.WaitAsync(token);
            double started;
            try
            {
                await Wait(token);
                token.ThrowIfCancellationRequested();
                detail.Text = failureCount > 0 ? retryReason + "  Retrying @" + name : "Checking @" + name;
                started = Now();
                lastRequest = started;
                next = started + spacing;
            }
            finally
            {
                dispatch.Release();
            }
            HttpResponseMessage reply;
            try
            {
                reply = await client.GetAsync(url, token);
            }
            catch (OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                NetworkDelay("Request timed out.");
                continue;
            }
            catch (HttpRequestException error)
            {
                token.ThrowIfCancellationRequested();
                var socket = error.GetBaseException() as System.Net.Sockets.SocketException;
                NetworkDelay(socket == null ? "Cannot reach Roblox." :
                    "Connection error " + socket.ErrorCode + " (" + socket.SocketErrorCode + ").");
                continue;
            }
            using (var response = reply)
            {
                token.ThrowIfCancellationRequested();
                if ((int)response.StatusCode == 429)
                {
                    if (blocked <= Now())
                        spacing = Math.Min(30, Math.Max(2, spacing * 2));
                    window = 1;
                    blocked = Math.Max(blocked, Now() + Delay(response));
                    Schedule(blocked - Now(), true);
                    continue;
                }
                int status = (int)response.StatusCode;
                if (status == 408 || status == 502 || status == 503 || status == 504 || status == 500)
                {
                    NetworkDelay("Roblox HTTP " + status + ".");
                    if (response.Headers.RetryAfter != null)
                        offlineUntil = Math.Max(offlineUntil, Now() + Delay(response));
                    continue;
                }
                response.EnsureSuccessStatusCode();
                if (Now() >= offlineUntil)
                    failureCount = 0;
                // Space request starts. Network latency already counts toward the interval.
                double remaining = Header(response, "X-RateLimit-Remaining", -1);
                double reset = Header(response, "X-RateLimit-Reset", 60);
                // Reserve headroom for other traffic and requests already in flight.
                double budget = remaining - MaxInFlight;
                double target = budget > 0 ? Math.Max(MinInterval, 1.05 * reset / budget) : 2;
                // Never exceed the rate for an entire window, even near its end.
                IEnumerable<string> limits;
                if (response.Headers.TryGetValues("X-RateLimit-Limit", out limits))
                {
                    foreach (string header in limits)
                    {
                        foreach (Match limit in Regex.Matches(header, @"(\d+)\s*;\s*w=(\d+)"))
                        {
                            double quota = double.Parse(limit.Groups[1].Value, CultureInfo.InvariantCulture);
                            double seconds =
                                double.Parse(limit.Groups[2].Value, CultureInfo.InvariantCulture);
                            if (quota > 0)
                                target = Math.Max(target, seconds / quota);
                        }
                    }
                }
                if (remaining == 0)
                {
                    window = 1;
                    blocked = Math.Max(blocked, Now() + Delay(response));
                    Schedule(blocked - Now(), true);
                }
                else if (Now() >= blocked)
                {
                    spacing = Math.Max(target, spacing * 0.90);
                    next = Math.Max(next, started + spacing);
                    double sample = Math.Max(0, Now() - started);
                    latency = latency == 0 ? sample : 0.75 * latency + 0.25 * sample;
                    window = remaining > 20 && spacing <= 0.30
                                 ? Math.Min(MaxInFlight, 1 + (int)Math.Ceiling(latency / spacing))
                                 : 1;
                    if (target > 0.30)
                        Schedule(Math.Max(0, next - Now()), false);
                }
                var data =
                    json.Deserialize<Dictionary<string, object>>(await response.Content.ReadAsStringAsync());
                object code;
                if (data == null || !data.TryGetValue("code", out code) || !(code is int) || (int)code < 0 ||
                    (int)code > 6)
                    throw new IOException("Roblox returned an unrecognized result.");
                return (int)code;
            }
        }
    }
    static async void Observe(Task<int> task)
    {
        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }
    async void Start(string exact, int n)
    {
        if (pending != null)
            return;
        pending = new CancellationTokenSource();
        var token = pending.Token;
        foreach (var c in actions)
            c.Enabled = false;
        Running(true, exact == null);
        paused = false;
        tries = found = networkFailures = 0;
        lastRequest = 0;
        clock.Restart();
        timer.Start();
        Stats();
        Report(exact == null ? "Searching " + n + " characters" : "Checking " + exact, "Preparing search...");
        var checks = new Dictionary<Task<int>, string>();
        window = 1;
        try
        {
            Reload();
            var previous = new HashSet<string>(saved, StringComparer.OrdinalIgnoreCase);
            using (var source = (exact == null ? Names(n) : new[] { exact }).GetEnumerator())
            {
                bool exhausted = false;
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    // Confirm remaining quota before allowing concurrent checks.
                    int capacity = exact == null && (continuous.Checked || n <= 6) ? window : 1;
                    while (!exhausted && checks.Count < capacity)
                    {
                        if (!source.MoveNext())
                        {
                            exhausted = true;
                            break;
                        }
                        string candidate = source.Current;
                        double expires;
                        if (exact == null &&
                            (previous.Contains(candidate) ||
                             (recent.TryGetValue(candidate, out expires) && expires > Now())))
                            continue;
                        if (tries == 0)
                            Report("Checking " + candidate, "");
                        checks.Add(Validate(candidate, token), candidate);
                    }
                    if (checks.Count == 0)
                        break;
                    var completed = await Task.WhenAny(checks.Keys);
                    string name = checks[completed];
                    checks.Remove(completed);
                    int code = await completed;
                    token.ThrowIfCancellationRequested();
                    tries++;
                    History(name, code);
                    Stats();
                    if (code == 0)
                    {
                        recent.Remove(name);
                        if (exact != null || !continuous.Checked)
                            input.Text = name;
                        if (previous.Add(name))
                        {
                            string sep = File.Exists(Saved) && new FileInfo(Saved).Length > 0 &&
                                                 !File.ReadAllText(Saved).EndsWith("\n")
                                             ? Environment.NewLine
                                             : "";
                            File.AppendAllText(Saved, sep + name + Environment.NewLine);
                        }
                        found++;
                        if (exact != null || !continuous.Checked)
                        {
                            filter.Clear();
                            Reload();
                            list.SelectedIndex = list.FindStringExact(name);
                            Report(name + " is available", "Saved to roblox_available.txt", true);
                            return;
                        }
                        saved.Insert(0, name);
                        if (name.IndexOf(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            list.Items.Insert(0, name);
                            if (list.SelectedIndex < 0)
                                list.SelectedIndex = 0;
                        }
                        count.Text = filter.Text.Length == 0 ? saved.Count.ToString()
                                                             : list.Items.Count + " / " + saved.Count;
                        notice.Text = "Saved @" + name;
                        result.Text = found + " found  /  Searching " + n + " characters";
                        continue;
                    }
                    if (recent.Count > 50000)
                        recent.Clear();
                    recent[name] = Now() + 1800;
                    if (exact != null)
                    {

                        Report(name + (code == 1 ? " is taken" : " was rejected"),
                               "Try another name or search by length.");
                        return;
                    }
                    if (!paused && Now() >= blocked && Now() >= offlineUntil)
                        result.Text =
                            (found == 0 ? "" : found + " found  /  ") + "Searching " + n + " characters";
                }
            }

            Report("Search complete", "No unchecked combinations left.");
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed)
            {

                Report(token.IsCancellationRequested ? "Stopped" : "Request timed out",
                       tries == 0 && networkFailures > 0 ? retryReason + "  No names verified." :
                       tries + " checked, " + found + " saved.");
            }
        }
        catch (Exception e)
        {
            if (!IsDisposed)
            {

                Report("Check stopped", e.GetBaseException().Message);
            }
        }
        finally
        {
            clock.Stop();
            timer.Stop();
            pending.Cancel();
            foreach (var task in checks.Keys)
                Observe(task);
            pending.Dispose();
            pending = null;
            if (!IsDisposed)
            {
                Stats();
                foreach (var c in actions)
                    c.Enabled = true;
                paused = false;
                Running(false, false);
                pause.Text = "Pause";
                input.Focus();
                input.SelectAll();
            }
        }
    }
    [STAThread]
    static void Main()
    {
        // Keep healthy connections pooled, but let retries pick up changes from Windows DNS.
        ServicePointManager.DnsRefreshTimeout = 1000;
        ServicePointManager.FindServicePoint(new Uri("https://auth.roblox.com")).ConnectionLimit =
            MaxInFlight;
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new RobloxNames());
    }
}
