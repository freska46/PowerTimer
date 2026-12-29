using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Net.NetworkInformation;
using Microsoft.Win32;

class Btn {
    public RectangleF R; public string Text; public Action Click; public Func<bool> On; public float Hover, S, V, Press, Rip = 1; public PointF At; public int Tab;
}

class App : Form {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, int w, int l);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    // фон, свечение, акцент 1, акцент 2
    static readonly string[][] Themes = {
        new[]{"#14122B","#2C2361","#8B7CFF","#4FD8EB"},
        new[]{"#23111F","#5A2140","#FF6B8B","#FFC15E"},
        new[]{"#08201F","#0F4A45","#3DF5A7","#4AA8FF"},
        new[]{"#1A1C20","#343A46","#E8ECF4","#8C9BB5"},
        new[]{"#0B0221","#3A0CA3","#F72585","#4CC9F0"}, new[]{"#1A0500","#6A1B00","#FF5722","#FFD000"},
        new[]{"#021526","#034E7B","#00E5FF","#5C8DFF"}, new[]{"#000A00","#003B12","#00FF66","#C6FF00"},
        new[]{"#2A1020","#7A3060","#FF8AD8","#FFD1E8"}, new[]{"#141005","#4A3800","#FFD54F","#FF8F00"},
        new[]{"#12002B","#2D0A5E","#FCEE0A","#00F0FF"}, new[]{"#050514","#241B5A","#B388FF","#FF80AB"},
        new[]{"#0C0C1E","#221C4A","#FF0000","#00FF00"} };
    static readonly string[] ThemeNames = { "Аврора", "Закат", "Мята", "Графит", "Неон", "Лава", "Океан", "Матрица", "Сакура", "Золото", "Киберпанк", "Космос", "Радуга" };

    readonly List<Btn> buttons = new List<Btn>();
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    readonly Stopwatch clock = Stopwatch.StartNew(); double last, baked; float dt = 1; volatile bool active = true, netBusy; bool auto; Bitmap back; string backKey;
    readonly Dictionary<int, Font> fonts = new Dictionary<int, Font>();
    // кадр на каждое обновление монитора (60, 120, 144 Гц)
    void Loop() {
        var w = Stopwatch.StartNew();
        while (!IsDisposed) {
            w.Reset(); w.Start();
            if (active) { try { DwmFlush(); } catch {} if (w.ElapsedMilliseconds < 4) System.Threading.Thread.Sleep(4); }
            else System.Threading.Thread.Sleep(100);
            try { Invoke((Action)(() => { Tick(); if (active) Update(); })); } catch { if (IsDisposed || Disposing) break; }
        }
    }
    // фон рисуется в картинку и обновляется только при смене цветов
    void Back(Graphics g) {
        string key = C(0).ToArgb() + "|" + C(1).ToArgb() + "|" + C(2).ToArgb() + "|" + C(3).ToArgb() + "|" + ClientSize;
        if (back == null || back.Size != ClientSize || (key != backKey && clock.Elapsed.TotalMilliseconds - baked > 100)) {
            if (back != null) back.Dispose();
            back = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            backKey = key; baked = clock.Elapsed.TotalMilliseconds;
            using (var h = Graphics.FromImage(back)) {
                h.ScaleTransform(k, k);
                using (var bg = new LinearGradientBrush(new Rectangle(0, 0, 420, 780), C(1), C(0), 90f)) h.FillRectangle(bg, 0, 0, 421, 781);
                for (int i = 0; i < 3; i++)
                    using (var p = new GraphicsPath()) { p.AddEllipse(-100 + i * 110, -60 + i * 250, 380, 380);
                        using (var br = new PathGradientBrush(p)) { br.CenterColor = A(65, C(i == 1 ? 3 : 2)); br.SurroundColors = new[]{ A(0, C(2)) }; h.FillPath(br, p); } }
            }
        }
        var st = g.Save(); g.ResetTransform(); g.DrawImageUnscaled(back, 0, 0); g.Restore(st);
    }
    readonly float[][] stars = new float[70][];
    readonly string save = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PowerTimer.txt");
    Btn main, over; float k = 1, t, shown; int theme, sel = 60, total; int mode, page = -1, tab, idle, cpu, ram, second = -1; bool warned, waiting, wait, awake, rest, exiting, hidden;
    long lastNet, speed, lastIdle, lastAll; DateTime? pomo, screenOff; readonly Stopwatch sw = new Stopwatch(); readonly NotifyIcon tray = new NotifyIcon();
    static readonly string[] Names = { "выключение", "перезагрузка", "сон", "гибернация", "блокировка" };
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long i, out long k, out long u);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] uint[] m);
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    DateTime? target; string note = ""; DateTime noteUntil;

    Color C(int i) { return fade >= 1 ? Aim(i) : Mix(from[i], Aim(i), fade); }
    float fade = 1, enter, dy; int lastTab; readonly Color[] from = new Color[4]; readonly List<float[]> sparks = new List<float[]>(); readonly Random rng = new Random();
    Color Aim(int i) { return theme == Themes.Length - 1 && i >= 2 ? Hue(t * 40 + i * 90) : ColorTranslator.FromHtml(Themes[theme][i]); }
    static Color Mix(Color x, Color y, float f) { return Color.FromArgb((int)(x.R + (y.R - x.R) * f), (int)(x.G + (y.G - x.G) * f), (int)(x.B + (y.B - x.B) * f)); }
    static Color Hue(float h) {
        var c = new int[3];
        for (int i = 0; i < 3; i++) { float q = ((h / 60f) + new[]{5, 3, 1}[i]) % 6; c[i] = (int)(255 * (1 - 0.65f * Math.Max(0, Math.Min(1, Math.Min(q, 4 - q))))); }
        return Color.FromArgb(c[0], c[1], c[2]);
    }
    void Pick(int n) { for (int i = 0; i < 4; i++) from[i] = C(i); theme = n; fade = 0; Say("Тема: " + ThemeNames[n]); Save(); }
    static Color A(int a, Color c) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c); }

    int ph = 23, pm, plan, planMode; DateTime fired; DateTime? remind; int remindMin; bool lowBat;
    readonly string planFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PowerTimerPlan.txt");
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);
    void Open(string file, string args) { try { Process.Start(new ProcessStartInfo(file, args) { WindowStyle = ProcessWindowStyle.Hidden }); } catch { Say("Не удалось открыть " + file); } }
    void Copy(string text, string msg) { try { Clipboard.SetText(text); Say(msg); } catch { Say("Буфер обмена занят"); } }
    void SavePlan() { try { File.WriteAllText(planFile, plan + "|" + ph + "|" + pm + "|" + planMode); } catch {} }
    void Time(int d) { int m = (ph * 60 + pm + d + 1440) % 1440; ph = m / 60; pm = m % 60; SavePlan(); }
    void Password() {
        const string abc = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@";
        var bytes = new byte[16]; using (var r = new System.Security.Cryptography.RNGCryptoServiceProvider()) r.GetBytes(bytes);
        var c = new char[16]; for (int i = 0; i < 16; i++) c[i] = abc[bytes[i] % 64];
        Copy(new string(c), "Пароль из 16 знаков скопирован");
    }
    void MyIp() {
        try { foreach (var a in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
            if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) { Copy(a.ToString(), "Локальный IP " + a + " скопирован"); return; } } catch {}
        Say("IP-адрес не найден");
    }
    void Plans() {
        var now = DateTime.Now; bool weekend = now.DayOfWeek == DayOfWeek.Saturday || now.DayOfWeek == DayOfWeek.Sunday;
        bool today = plan == 1 || (plan == 2 && !weekend) || (plan == 3 && weekend);
        if (today && target == null && !waiting && now.Hour == ph && now.Minute == pm && fired != now.Date) {
            fired = now.Date; mode = planMode; Restore(); Start(60); Notify("По расписанию через минуту: " + Names[mode]);
        }
        var bat = SystemInformation.PowerStatus;
        if (lowBat && target == null && bat.PowerLineStatus == PowerLineStatus.Offline && bat.BatteryLifePercent <= 0.10f) {
            lowBat = false; mode = 3; Restore(); Start(60); Notify("Низкий заряд: гибернация через минуту");
        }
        if (remind != null && now >= remind) { remind = null; Restore(); Notify("Напоминание: прошло " + remindMin + " мин"); }
    }

    Btn Add(float x, float y, float w, float h, string text, Action click, Func<bool> on) {
        var b = new Btn { R = new RectangleF(x, y, w, h), Text = text, Click = click, On = on, Tab = page };
        buttons.Add(b); return b;
    }

    App() {
        Text = "Таймер выключения"; FormBorderStyle = FormBorderStyle.None; DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen; KeyPreview = true; Opacity = 0;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch {}
        using (var g = CreateGraphics()) k = Math.Min(g.DpiX / 96f, (Screen.PrimaryScreen.WorkingArea.Height - 10) / 780f);
        ClientSize = new Size((int)(420 * k), (int)(780 * k));
        var rnd = new Random();
        for (int i = 0; i < stars.Length; i++)
            stars[i] = new[]{ rnd.Next(420), rnd.Next(780), 1 + (float)rnd.NextDouble() * 2, (float)rnd.NextDouble() * 6 };

        Add(340, 14, 30, 28, "–", () => WindowState = FormWindowState.Minimized, null);
        Add(376, 14, 30, 28, "×", () => Close(), null);
        page = 0;
        int[] presets = { 30, 60, 90, 120, 150, 180, 210, 240, 270, 300 };
        for (int i = 0; i < presets.Length; i++) {
            int m = presets[i];
            Add(20 + i % 5 * 78, 328 + i / 5 * 44, 68, 36, m < 60 ? "30 мин" : (m / 60.0) + " ч", () => sel = m, () => sel == m);
        }
        Add(20, 426, 36, 36, "−", () => Step(-60), null);
        Add(156, 426, 36, 36, "+", () => Step(60), null);
        Add(228, 426, 36, 36, "−", () => Step(-5), null);
        Add(364, 426, 36, 36, "+", () => Step(5), null);
        string[] labels = { "Выкл", "Рестарт", "Сон", "Гибернация", "Блок." };
        for (int i = 0; i < 5; i++) { int n = i; Add(12 + i * 80, 518, 76, 38, labels[i], () => { if (target == null && !waiting) mode = n; }, () => mode == n).S = 12; }
        Add(100, 476, 220, 28, "Ждать конца загрузки", () => { if (target == null && !waiting) wait = !wait; }, () => wait).S = 12;
        main = Add(20, 570, 380, 54, "", Toggle, () => true);
        page = -1;
        for (int i = 0; i < Themes.Length; i++) { int n = i; Add(22 + i * 29, 700, 20, 20, null, () => Pick(n), () => theme == n); }
        page = 0; Add(110, 662, 200, 24, "Сбросить таймер Windows", Cancel, null).S = 12;
        page = 1;
        Add(40, 232, 165, 40, "Старт / пауза", () => { if (sw.IsRunning) sw.Stop(); else sw.Start(); }, () => sw.IsRunning);
        Add(215, 232, 165, 40, "Сброс", () => sw.Reset(), null);
        Add(40, 492, 165, 40, "Помодоро", () => { rest = false; pomo = pomo == null ? DateTime.Now.AddMinutes(25) : (DateTime?)null; }, () => pomo != null);
        Add(215, 492, 165, 40, "Следующий этап", () => { if (pomo != null) pomo = DateTime.Now; }, null);
        page = 2;
        Add(20, 392, 186, 44, "Не засыпать", () => { awake = !awake; SetThreadExecutionState(awake ? 0x80000003u : 0x80000000u); }, () => awake);
        Add(214, 392, 186, 44, "Погасить экран", () => screenOff = DateTime.Now.AddSeconds(1), null);
        Add(20, 452, 186, 44, "Очистить Temp", Clean, null);
        Add(214, 452, 186, 44, "Автозапуск", AutoRun, () => auto);
        page = 3;
        string[] step = { "− час", "+ час", "− 5 мин", "+ 5 мин" }; int[] delta = { -60, 60, -5, 5 };
        string[] days = { "Нет", "Ежедневно", "Будни", "Выходные" }; int[] mins = { 5, 15, 30, 60 };
        for (int i = 0; i < 4; i++) {
            int n = i;
            Add(40 + i * 87, 164, 80, 36, step[i], () => Time(delta[n]), null).S = 12;
            Add(40 + i * 87, 320, 80, 36, days[i], () => { plan = n; planMode = mode; fired = DateTime.MinValue; SavePlan(); }, () => plan == n).S = 12;
            Add(40 + i * 87, 446, 80, 36, mins[i] + " мин", () => { if (remind != null && remindMin == mins[n]) remind = null; else { remindMin = mins[n]; remind = DateTime.Now.AddMinutes(remindMin); } }, () => remind != null && remindMin == mins[n]).S = 12;
        }
        Add(40, 212, 340, 40, "Запланировать на это время", () => {
            if (target != null || waiting) { Say("Сначала отмените текущий таймер"); return; }
            var at = DateTime.Today.AddHours(ph).AddMinutes(pm); if (at <= DateTime.Now) at = at.AddDays(1);
            Start((int)(at - DateTime.Now).TotalSeconds); }, null);
        Add(20, 520, 380, 40, "Гибернация при заряде 10%", () => lowBat = !lowBat, () => lowBat);
        page = 4;
        string[] tools = { "Диспетчер задач", "Электропитание", "Очистка диска", "Снимок экрана", "Калькулятор", "Сбросить кэш DNS", "Очистить корзину", "Новый пароль", "Мой IP-адрес", "Поверх всех окон" };
        Action[] run = { () => Open("taskmgr.exe", ""), () => Open("control.exe", "powercfg.cpl"), () => Open("cleanmgr.exe", ""), () => Open("ms-screenclip:", ""),
            () => Open("calc.exe", ""), () => { Open("ipconfig.exe", "/flushdns"); Say("Команда сброса DNS запущена"); }, () => SHEmptyRecycleBin(Handle, null, 0), Password, MyIp, () => TopMost = !TopMost };
        for (int i = 0; i < 10; i++) Add(20 + i % 2 * 194, 70 + i / 2 * 54, 186, 44, tools[i], run[i], i == 9 ? () => TopMost : (Func<bool>)null);
        page = -1;
        string[] tabs = { "Питание", "Время", "Система", "Планы", "Утилиты" };
        for (int i = 0; i < 5; i++) { int n = i; Add(20 + i * 77, 734, 72, 36, tabs[i], () => tab = n, () => tab == n).S = 12; }
        try { var q = File.ReadAllText(planFile).Split(new[]{'|'}); plan = int.Parse(q[0]); ph = int.Parse(q[1]); pm = int.Parse(q[2]); planMode = int.Parse(q[3]); } catch {}
        tray.Icon = Icon; tray.Text = "PowerTimer"; tray.DoubleClick += (s, e) => Restore();
        tray.ContextMenu = new ContextMenu(new[] {
            new MenuItem("Открыть", (s, e) => Restore()),
            new MenuItem("Отложить на 15 минут", (s, e) => { if (target != null) Start((int)(target.Value - DateTime.Now).TotalSeconds + 900); }),
            new MenuItem("Отменить таймер", (s, e) => { waiting = false; if (target != null) Cancel(); }),
            new MenuItem("Выход", (s, e) => { exiting = true; Close(); }) });
        Load_();
        SetStyle(ControlStyles.Opaque, true);
        using (var r = Registry.CurrentUser.OpenSubKey(RunKey)) auto = r != null && r.GetValue("PowerTimer") != null;
    }

    void Step(int d) { sel = Math.Max(1, Math.Min(99 * 60, sel + d)); }
    void Say(string s) { note = s; noteUntil = DateTime.Now.AddSeconds(5); }

    static int Shutdown(string args) {
        try {
            var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), args) { UseShellExecute = false, CreateNoWindow = true });
            p.WaitForExit(); return p.ExitCode;
        } catch { return -1; }
    }

    void Toggle() {
        if (waiting) { waiting = false; Say("Ожидание отменено"); }
        else if (target != null) Cancel();
        else if (wait) { waiting = true; idle = 0; lastNet = Net(); Say("Действие начнётся, когда сеть затихнет"); }
        else Start(sel * 60);
    }
    void Start(int sec) {
        if (mode < 2) {
            Shutdown("/a");
            int code = Shutdown((mode == 1 ? "/r" : "/s") + " /t " + sec + " /c \"Сработает таймер: сохраните свою работу.\"");
            if (code != 0) { target = null; Say("Windows не приняла таймер, код " + code); return; }
        }
        total = sec; target = DateTime.Now.AddSeconds(sec); warned = sec <= 60; Say("Таймер запущен"); Save();
    }
    void Cancel() {
        if (target != null && mode >= 2) { target = null; Say("Таймер отменён"); return; }
        int code = Shutdown("/a");
        if (code == 0) Say("Таймер отменён");
        else if (code == 1116) Say("Запланированного выключения нет");
        else { Say("Не удалось отменить, код " + code); return; }
        target = null; Save();
    }
    void Execute() {
        if (mode == 4) LockWorkStation();
        else if (mode >= 2 && !Application.SetSuspendState(mode == 2 ? PowerState.Suspend : PowerState.Hibernate, false, false)) Notify("Windows не смогла выполнить: " + Names[mode]);
    }
    void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    void Notify(string m) { Say(m); System.Media.SystemSounds.Exclamation.Play(); tray.ShowBalloonTip(5000, "PowerTimer", m, ToolTipIcon.Info); }
    static long Net() {
        long sum = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback) sum += n.GetIPv4Statistics().BytesReceived;
        return sum;
    }
    void Second() {
        try {
            long i, kr, u; GetSystemTimes(out i, out kr, out u);
            if (kr + u > lastAll) cpu = (int)(100 - 100 * (i - lastIdle) / (kr + u - lastAll));
            lastIdle = i; lastAll = kr + u;
            var m = new uint[16]; m[0] = 64; GlobalMemoryStatusEx(m); ram = (int)m[1];
        } catch {}
        if (!netBusy) { netBusy = true; System.Threading.ThreadPool.QueueUserWorkItem(o => {
            try { long now = Net(); speed = Math.Max(0, now - lastNet); lastNet = now; } catch {} netBusy = false; }); }
        Plans();
        if (waiting) {
            idle = speed < 100 * 1024 ? idle + 1 : 0;
            if (idle >= 120) { waiting = false; Restore(); Start(60); Notify("Загрузка затихла. До действия 1 минута"); }
        }
    }
    // временные файлы старше суток; ссылки на другие папки не обходим
    static void Scan(DirectoryInfo d, List<FileInfo> list) {
        try {
            foreach (var f in d.GetFiles()) if (f.LastWriteTime < DateTime.Now.AddDays(-1) && f.CreationTime < DateTime.Now.AddDays(-1)) list.Add(f);
            foreach (var x in d.GetDirectories()) if ((x.Attributes & FileAttributes.ReparsePoint) == 0) Scan(x, list);
        } catch {}
    }
    void Clean() {
        var list = new List<FileInfo>(); Scan(new DirectoryInfo(Path.GetTempPath()), list);
        long size = 0; foreach (var f in list) try { size += f.Length; } catch {}
        if (MessageBox.Show("Удалить без корзины " + list.Count + " временных файлов (" + size / 1048576 + " МБ) старше суток из\n" + Path.GetTempPath() + "?", "Очистка", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        int done = 0; foreach (var f in list) try { f.Delete(); done++; } catch {}
        Say("Удалено файлов: " + done);
    }
    void AutoRun() {
        using (var r = Registry.CurrentUser.CreateSubKey(RunKey))
            if (r.GetValue("PowerTimer") == null) r.SetValue("PowerTimer", "\"" + Application.ExecutablePath + "\" /tray");
            else r.DeleteValue("PowerTimer");
        auto = !auto;
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (e.CloseReason == CloseReason.UserClosing && !exiting && (waiting || awake || pomo != null || sw.IsRunning || plan > 0 || remind != null || lowBat || (target != null && mode >= 2))) {
            e.Cancel = true; Hide(); tray.ShowBalloonTip(3000, "PowerTimer", "Работаю в трее", ToolTipIcon.Info);
        } else tray.Visible = false;
        base.OnFormClosing(e);
    }

    void Save() {
        try { File.WriteAllText(save, theme + "|" + (target == null || mode >= 2 ? 0 : target.Value.Ticks) + "|" + total + "|" + mode); } catch {}
    }
    void Load_() {
        try {
            var p = File.ReadAllText(save).Split(new[]{'|'});
            theme = int.Parse(p[0]) % Themes.Length;
            long ticks = long.Parse(p[1]);
            // таймер из прошлой загрузки Windows уже не действует
            var boot = DateTime.Now.AddMilliseconds(-(uint)Environment.TickCount);
            var end = new DateTime(ticks); total = int.Parse(p[2]);
            if (end > DateTime.Now && end.AddSeconds(-total) > boot) { target = end; mode = p[3] == "True" ? 1 : p[3] == "False" ? 0 : int.Parse(p[3]); }
        } catch {}
    }

    float Ease(float a) { return 1 - (float)Math.Pow(1 - a, dt); }
    void Tick() {
        double ms = clock.Elapsed.TotalMilliseconds; dt = (float)Math.Min(1.5, (ms - last) / 30); last = ms;
        active = Visible && WindowState != FormWindowState.Minimized;
        t += 0.03f * dt;
        if (Opacity < 1) Opacity += 0.07 * dt;
        double left = target == null ? 0 : (target.Value - DateTime.Now).TotalSeconds;
        if (target != null && left <= 0) { target = null; Save(); if (left > -30) Execute(); else Say("Время таймера прошло, пропускаю"); }
        if (DateTime.Now.Second != second) { second = DateTime.Now.Second; Second(); }
        if (screenOff != null && DateTime.Now >= screenOff) { screenOff = null; SendMessage(Handle, 0x112, 0xF170, 2); }
        if (pomo != null && DateTime.Now >= pomo) { rest = !rest; pomo = DateTime.Now.AddMinutes(rest ? 5 : 25); Notify(rest ? "Перерыв 5 минут" : "За работу: 25 минут"); }
        tray.Text = target == null ? "PowerTimer" : Names[mode] + " в " + target.Value.ToString("HH:mm");
        if (target != null && left <= 60 && !warned) {
            warned = true; Restore();
            System.Media.SystemSounds.Exclamation.Play(); Say("Осталась минута. Сохраните работу!");
        }
        float goal = target != null ? (float)(left / Math.Max(1, total)) : Math.Min(1, sel / 360f);
        shown += (goal - shown) * Ease(0.1f);
        foreach (var b in buttons) { // пружинная анимация
            b.V = (b.V + ((b == over ? 1 : 0) - b.Hover) * 0.25f * dt) * (float)Math.Pow(0.68, dt); b.Hover += b.V * dt;
            b.Press *= (float)Math.Pow(0.75, dt); b.Rip = Math.Min(1, b.Rip + 0.07f * dt);
        }
        fade = Math.Min(1, fade + 0.06f * dt);
        if (tab != lastTab) { lastTab = tab; enter = 0; }
        enter += (1 - enter) * Ease(0.18f);
        foreach (var q in sparks) { q[0] += q[2] * dt; q[1] += q[3] * dt; q[3] += 0.18f * dt; q[4] -= 0.04f * dt; }
        sparks.RemoveAll(q => q[4] <= 0);
        main.Text = waiting ? "Отменить ожидание" : target == null ? "Запустить" : "Отменить";
        foreach (var s in stars) { s[1] -= s[2] * (target != null ? 0.35f : 0.12f) * dt; if (s[1] < 0) s[1] += 780; }
        Invalidate();
    }

    static GraphicsPath Round(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    // Текст рисуется без масштабирования, сразу в пикселях экрана: так он остаётся чётким
    void Str(Graphics g, string s, float size, Color c, RectangleF r, bool bold) {
        var state = g.Save(); g.ResetTransform(); g.PixelOffsetMode = PixelOffsetMode.Default;
        var px = new RectangleF(r.X * k, (r.Y + dy) * k, r.Width * k, r.Height * k);
        {
            int em = (int)Math.Round(size * k), id = em * 2 + (bold ? 1 : 0); Font f;
            if (!fonts.TryGetValue(id, out f)) fonts[id] = f = new Font("Segoe UI", em, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            if (size >= 30) { // крупные цифры таймера: сглаживание с выравниванием по пикселям
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (var br = new SolidBrush(c))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
                    g.DrawString(s, f, br, px, sf);
            } else { // мелкий текст: системный ClearType
                Color bg = C(0); int al = c.A;
                var solid = Color.FromArgb((c.R * al + bg.R * (255 - al)) / 255, (c.G * al + bg.G * (255 - al)) / 255, (c.B * al + bg.B * (255 - al)) / 255);
                TextRenderer.DrawText(g, s, f, Rectangle.Round(px), solid, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
            }
        }
        g.Restore(state);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.ScaleTransform(k, k);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        Back(g);
        foreach (var s in stars)
            using (var b = new SolidBrush(A((int)(70 + 60 * Math.Sin(t * 2 + s[3])), Color.White))) g.FillEllipse(b, s[0], s[1], s[2], s[2]);
        Str(g, "PowerTimer", 17, Color.White, new RectangleF(60, 14, 270, 28), true);

        dy = (1 - enter) * 30; g.TranslateTransform(0, dy);
        double left = target == null ? sel * 60 : Math.Max(0, Math.Ceiling((target.Value - DateTime.Now).TotalSeconds));
        bool hot = target != null && left <= 60;
        Color a = hot ? Color.FromArgb(255, 80, 80) : C(2), a2 = hot ? Color.Orange : C(3);
        if (tab == 0) {
        var ring = new RectangleF(95, 70, 230, 230);
        using (var p = new Pen(A(30, Color.White), 12)) g.DrawEllipse(p, ring);
        float sweep = Math.Max(0.5f, 360 * shown);
        float pulse = target == null ? 0 : (float)(Math.Sin(t * (hot ? 9 : 2.5)) + 1) * 4;
        for (int i = 3; i > 0; i--)
            using (var p = new Pen(A(22, a), 12 + i * 7 + pulse)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, ring, -90, sweep); }
        using (var br = new LinearGradientBrush(new RectangleF(80, 55, 260, 260), a, a2, 45f))
        using (var p = new Pen(br, 12)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, ring, -90, sweep); }
        // спутник по внешней орбите
        double an = t * (target != null ? 1.8 : 0.5);
        for (int i = 0; i < 14; i++)
            using (var b = new SolidBrush(A(230 - i * 16, a2)))
                g.FillEllipse(b, 210 + 134 * (float)Math.Cos(an - i * 0.05) - 4 + i * 0.2f, 185 + 134 * (float)Math.Sin(an - i * 0.05) - 4 + i * 0.2f, 8 - i * 0.4f, 8 - i * 0.4f);

        var ts = TimeSpan.FromSeconds(left);
        Str(g, DateTime.Now.ToString("HH:mm:ss"), 14, A(150, Color.White), new RectangleF(95, 120, 230, 22), false);
        Str(g, string.Format("{0:00}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds), 42, Color.White, new RectangleF(80, 155, 260, 60), true);
        var when = target ?? DateTime.Now.AddMinutes(sel);
        Str(g, waiting ? "ждём конца загрузки" : Names[mode] + " в " + when.ToString("HH:mm"), 14, a2, new RectangleF(95, 226, 230, 24), false);

        Str(g, sel / 60 + " ч", 20, Color.White, new RectangleF(56, 426, 100, 36), true);
        Str(g, sel % 60 + " мин", 20, Color.White, new RectangleF(264, 426, 100, 36), true);
        } else if (tab == 1) {
            Card(g, 70, 220); Card(g, 330, 220);
            Str(g, "Секундомер", 15, a2, new RectangleF(20, 88, 380, 24), true);
            Str(g, sw.Elapsed.ToString(@"hh\:mm\:ss\.f"), 42, Color.White, new RectangleF(20, 135, 380, 60), true);
            Str(g, pomo == null ? "Помодоро: 25 минут работы, 5 отдыха" : rest ? "Перерыв" : "Работа", 15, a2, new RectangleF(20, 348, 380, 24), true);
            var p = pomo == null ? TimeSpan.FromMinutes(25) : pomo.Value - DateTime.Now;
            Str(g, p.ToString(@"mm\:ss"), 42, Color.White, new RectangleF(20, 395, 380, 60), true);
        } else if (tab == 2) {
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            Bar(g, 70, "Процессор", cpu, a, a2); Bar(g, 140, "Память", ram, a, a2);
            Bar(g, 210, "Диск " + d.Name + " · свободно " + d.AvailableFreeSpace / 1073741824 + " ГБ", (int)(100 - 100 * d.AvailableFreeSpace / d.TotalSize), a, a2);
            long up = 0; try { up = (long)GetTickCount64() / 60000; } catch {}
            Str(g, "ПК работает: " + up / 60 + " ч " + up % 60 + " мин", 14, Color.White, new RectangleF(20, 286, 380, 22), false);
            Str(g, "Сеть, приём: " + speed / 1024 + " КБ/с", 14, Color.White, new RectangleF(20, 318, 380, 22), false);
        }
        if (tab == 2) {
            var bat = SystemInformation.PowerStatus;
            if (bat.BatteryLifePercent <= 1 && (bat.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0)
                Str(g, "Батарея: " + (int)(bat.BatteryLifePercent * 100) + "%", 14, Color.White, new RectangleF(20, 350, 380, 22), false);
        } else if (tab == 3) {
            Card(g, 70, 196); Card(g, 280, 110); Card(g, 404, 96);
            Str(g, "Точное время", 15, a2, new RectangleF(20, 78, 380, 24), true);
            Str(g, ph.ToString("00") + ":" + pm.ToString("00"), 42, Color.White, new RectangleF(20, 104, 380, 54), true);
            Str(g, "Расписание на это время" + (plan > 0 ? ": " + Names[planMode] : ""), 15, a2, new RectangleF(20, 290, 380, 24), true);
            Str(g, "Нужна запущенная программа", 12, A(150, Color.White), new RectangleF(20, 362, 380, 20), false);
            Str(g, remind == null ? "Напомнить через" : "Напомню в " + remind.Value.ToString("HH:mm"), 15, a2, new RectangleF(20, 414, 380, 24), true);
        } else if (tab == 4) {
            Str(g, "Горячие клавиши: Ctrl+Alt+Shift и", 14, a2, new RectangleF(20, 360, 380, 22), true);
            string[] keys = { "T — показать или скрыть окно", "Q — запустить или отменить таймер", "K — режим «не засыпать»" };
            for (int i = 0; i < 3; i++) Str(g, keys[i], 13, Color.White, new RectangleF(20, 390 + i * 26, 380, 22), false);
        }
        foreach (var b in buttons) {
            if (b.Tab >= 0 && b.Tab != tab) continue;
            dy = b.Tab < 0 ? 0 : (1 - enter) * (30 + b.R.Y / 8);
            g.ResetTransform(); g.ScaleTransform(k, k); g.TranslateTransform(0, dy);
            bool on = b.On != null && b.On();
            var rr = b.R; rr.Inflate(b.Hover * 3 - b.Press * 5, b.Hover * 2 - b.Press * 3);
            if (b.Text == null) { // кружки тем
                int n = (int)(b.R.X - 22) / 29;
                rr.Y -= b.Hover * 4;
                Color c1 = n == Themes.Length - 1 ? Hue(t * 90) : ColorTranslator.FromHtml(Themes[n][2]);
                Color c2 = n == Themes.Length - 1 ? Hue(t * 90 + 180) : ColorTranslator.FromHtml(Themes[n][3]);
                using (var br = new LinearGradientBrush(rr, c1, c2, 45f)) g.FillEllipse(br, rr);
                if (on) { rr.Inflate(3, 3); using (var p = new Pen(Color.White, 1.5f)) g.DrawEllipse(p, rr); }
                continue;
            }
            using (var path = Round(rr, Math.Min(12, rr.Height / 2))) {
                if (b.Hover > 0.05f) for (int i = 3; i > 0; i--) // свечение
                    using (var p = new Pen(A((int)(30 * b.Hover), a), i * 4)) g.DrawPath(p, path);
                if (on) { // перетекающий градиент
                    float shift = (t * 90) % (rr.Width * 2);
                    using (var br = new LinearGradientBrush(new RectangleF(rr.X + shift, rr.Y, rr.Width, rr.Height), a, a2, 0f) { WrapMode = WrapMode.TileFlipX }) g.FillPath(br, path);
                } else using (var br = new SolidBrush(A((int)(22 + 40 * b.Hover), Color.White))) g.FillPath(br, path);
                var state = g.Save(); g.SetClip(path, CombineMode.Intersect);
                if (b.Hover > 0.05f) { // бегущий блик
                    float x = rr.X - 50 + (t * 0.9f % 1) * (rr.Width + 100);
                    using (var br = new SolidBrush(A((int)(45 * b.Hover), Color.White)))
                        g.FillPolygon(br, new[]{ new PointF(x, rr.Y), new PointF(x + 18, rr.Y), new PointF(x - 4, rr.Bottom), new PointF(x - 22, rr.Bottom) });
                }
                if (b.Rip < 1) { // волна от клика
                    float rad = 8 + b.Rip * Math.Max(rr.Width, 60);
                    using (var br = new SolidBrush(A((int)(150 * (1 - b.Rip)), Color.White))) g.FillEllipse(br, b.At.X - rad, b.At.Y - rad, rad * 2, rad * 2);
                }
                g.Restore(state);
                if (b.Hover > 0.05f) using (var p = new Pen(A((int)(160 * b.Hover), a2), 1.5f)) g.DrawPath(p, path);
            }
            float size = b.S > 0 ? b.S : b == main ? 20 : b.R.Width < 40 ? 20 : b.R.Height < 30 ? 12 : 14;
            Str(g, b.Text, size, on ? C(0) : Color.White, rr, on);
        }
        dy = 0; g.ResetTransform(); g.ScaleTransform(k, k);
        foreach (var q in sparks)
            using (var br = new SolidBrush(A((int)(255 * q[4]), q[5] > 0 ? a : a2))) g.FillEllipse(br, q[0], q[1], 6 * q[4], 6 * q[4]);
        if (DateTime.Now < noteUntil) Str(g, note, 13, Color.White, new RectangleF(10, 632, 400, 20), false);
        if (tab == 0 && target != null && mode < 2 && main.Hover > 0.5f) Str(g, "Таймер Windows будет отменён", 12, a2, new RectangleF(20, 307, 380, 18), false);
    }

    void Card(Graphics g, float y, float h) { using (var p = Round(new RectangleF(20, y, 380, h), 16)) using (var b = new SolidBrush(A(18, Color.White))) g.FillPath(b, p); }
    void Bar(Graphics g, float y, string name, int v, Color a, Color a2) {
        Card(g, y, 60); Str(g, name + " · " + v + "%", 14, Color.White, new RectangleF(20, y + 8, 380, 22), false);
        using (var p = new Pen(A(30, Color.White), 8)) g.DrawLine(p, 40, y + 44, 380, y + 44);
        using (var p = new Pen(a2, 8)) g.DrawLine(p, 40, y + 44, 40 + 3.4f * Math.Max(1, Math.Min(100, v)), y + 44);
    }

    Btn Hit(Point p) { return buttons.Find(b => (b.Tab < 0 || b.Tab == tab) && b.R.Contains(p.X / k, p.Y / k)); }
    protected override void OnMouseMove(MouseEventArgs e) { over = Hit(e.Location); Cursor = over != null ? Cursors.Hand : Cursors.Default; }
    protected override void OnMouseLeave(EventArgs e) { over = null; }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return;
        var b = Hit(e.Location);
        if (b != null) {
            b.Press = 1; b.Rip = 0; b.At = new PointF(e.X / k, e.Y / k);
            for (int i = 0; i < 18; i++) { double an = rng.NextDouble() * 6.283, v = 1.5 + rng.NextDouble() * 3.5;
                sparks.Add(new[]{ b.At.X, b.At.Y, (float)(Math.Cos(an) * v), (float)(Math.Sin(an) * v - 1), 1f, i % 2 }); }
            b.Click();
        }
        else { ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0); } // перетаскивание окна
    }
    protected override void OnMouseWheel(MouseEventArgs e) { Step(e.Delta > 0 ? 5 : -5); }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter && tab == 0) Toggle();
        else if (e.KeyCode == Keys.Up) Step(5);
        else if (e.KeyCode == Keys.Down) Step(-5);
        else if (e.KeyCode == Keys.Escape) WindowState = FormWindowState.Minimized;
    }
    // Гладкие скруглённые углы средствами Windows 11 (на Windows 10 углы прямые)
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        RegisterHotKey(Handle, 1, 7, (uint)Keys.T); RegisterHotKey(Handle, 2, 7, (uint)Keys.Q); RegisterHotKey(Handle, 3, 7, (uint)Keys.K);
        try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch {}
    }
    // Подстройка под масштаб монитора, чтобы Windows не растягивала окно картинкой
    void Fit(int dpi) {
        k = Math.Min(dpi / 96f, (Screen.FromHandle(Handle).WorkingArea.Height - 10) / 780f);
        ClientSize = new Size((int)(420 * k), (int)(780 * k));
    }
    protected override void OnShown(EventArgs e) {
        base.OnShown(e); tray.Visible = true; if (hidden) Hide();
        new System.Threading.Thread(Loop) { IsBackground = true }.Start();
        try { Fit((int)GetDpiForWindow(Handle)); CenterToScreen(); } catch {}
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x02E0) { // WM_DPICHANGED
            int left = Marshal.ReadInt32(m.LParam, 0), top = Marshal.ReadInt32(m.LParam, 4);
            Fit((int)((long)m.WParam & 0xFFFF)); Location = new Point(left, top); return;
        }
        if (m.Msg == 0x0312) { // горячие клавиши
            int id = (int)m.WParam;
            if (id == 1) { if (Visible && WindowState == FormWindowState.Normal) Hide(); else Restore(); }
            else if (id == 2) { Toggle(); Notify(note); }
            else { awake = !awake; SetThreadExecutionState(awake ? 0x80000003u : 0x80000000u); Notify(awake ? "Не засыпать: включено" : "Не засыпать: выключено"); }
            return;
        }
        base.WndProc(ref m);
    }
    protected override CreateParams CreateParams {
        get { var c = base.CreateParams; c.Style |= 0x20000; return c; } // сворачивание с панели задач
    }

    [STAThread] static void Main(string[] args) {
        SetProcessDPIAware(); Application.EnableVisualStyles();
        // вызывается при удалении программы: отменяет только свой запущенный таймер
        if (args.Length > 0 && args[0] == "/cancel") {
            using (var app = new App()) if (app.target != null) Shutdown("/a");
            return;
        } bool first;
        using (var mx = new System.Threading.Mutex(true, "PowerTimerMultitool", out first))
        if (!first) MessageBox.Show("PowerTimer уже запущен: значок возле часов.");
        else try { var app = new App(); app.hidden = args.Length > 0 && args[0] == "/tray"; Application.Run(app); }
        catch (Exception ex) { MessageBox.Show(ex.ToString(), "Таймер выключения: ошибка"); }
    }
}
