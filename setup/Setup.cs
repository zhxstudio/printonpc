using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Fun Setup")]
[assembly: AssemblyProduct("Fun")]
[assembly: AssemblyVersion("1.0.0.0")]

// Установщик и удалятор в одном файле. Права администратора не нужны, всё ставится только для текущего пользователя.
class Setup : Form
{
    const string Settings = @"Software\FunScreenDraw";
    const string RegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FunScreenDraw";
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Fun");
    static readonly string Exe = Path.Combine(Dir, "Fun.exe"), Un = Path.Combine(Dir, "Uninstall.exe");
    static readonly string Desk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Fun.lnk");
    static readonly string StartMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Fun.lnk");
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    readonly bool removing; bool done; readonly float S;
    readonly Label text = new Label(); readonly Button go = new Button(), no = new Button();
    readonly CheckBox desk = new CheckBox(), run = new CheckBox();

    static bool En;
    static string T(string ru, string en) { return En ? en : ru; }
    readonly Button lang = new Button();

    // Язык по умолчанию берётся из Windows, выбор передаётся в программу
    static bool GuessEnglish()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Settings)) { object v = k == null ? null : k.GetValue("English"); if (v is int) return (int)v == 1; }
        string w = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Array.IndexOf(new string[] { "ru", "uk", "be", "kk" }, w) < 0;
    }

    void Relabel()
    {
        Text = removing ? T("Удаление Fun", "Uninstall Fun") : T("Установка Fun", "Install Fun");
        text.Text = removing ? T("Удалить программу Fun и её ярлыки?", "Remove Fun and its shortcuts?")
            : T("Рисование на экране поверх всех окон.\nСтавится в папку:\n", "Draw on your screen, on top of any window.\nInstalls to:\n") + Dir;
        desk.Text = T("Ярлык на рабочем столе", "Desktop shortcut"); run.Text = T("Запустить после установки", "Start Fun when finished");
        go.Text = removing ? T("Удалить", "Remove") : T("Установить", "Install"); no.Text = T("Отмена", "Cancel");
        lang.Text = En ? "Русский" : "English";
    }

    int P(int v) { return (int)(v * S); }

    Setup(bool remove, float s)
    {
        removing = remove; S = s; AutoScaleMode = AutoScaleMode.None;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(P(430), P(250)); BackColor = Color.FromArgb(28, 29, 40); ForeColor = Color.White;
        Font = new Font("Segoe UI", 14 * s, GraphicsUnit.Pixel);

        Label title = new Label(); title.Text = "Fun"; title.Font = new Font("Segoe UI", 34 * s, FontStyle.Bold, GraphicsUnit.Pixel);
        title.SetBounds(P(20), P(12), P(280), P(50)); Controls.Add(title);
        text.SetBounds(P(24), P(66), P(385), P(66)); Controls.Add(text);

        desk.Checked = run.Checked = true;
        desk.SetBounds(P(24), P(138), P(380), P(26)); run.SetBounds(P(24), P(164), P(380), P(26));
        if (!remove) { Controls.Add(desk); Controls.Add(run); }

        go.SetBounds(P(180), P(204), P(125), P(34)); no.SetBounds(P(315), P(204), P(95), P(34));
        foreach (Button b in new Button[] { go, no, lang }) { b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = Color.FromArgb(58, 61, 80); Controls.Add(b); }
        go.BackColor = remove ? Color.FromArgb(200, 60, 70) : Color.FromArgb(40, 150, 90);
        lang.SetBounds(P(325), P(18), P(85), P(28)); lang.Click += delegate { En = !En; Relabel(); };
        Relabel();
        no.Click += delegate { Close(); }; CancelButton = no; AcceptButton = go;
        go.Click += delegate { Work(); };
    }

    static bool Running()
    {
        try { using (Mutex.OpenExisting("FunScreenDraw_single")) return true; }
        catch (WaitHandleCannotBeOpenedException) { return false; }
        catch (UnauthorizedAccessException) { return true; }
    }

    void Work()
    {
        if (done) { Close(); return; }
        if (Running()) { text.Text = T("Fun сейчас открыт. Закрой его (Ctrl+Alt+Q)\nи нажми кнопку ещё раз.", "Fun is running. Close it (Ctrl+Alt+Q)\nand press the button again."); return; }
        try { if (removing) Remove(); else Install(); }
        catch (Exception e) { text.Text = T("Не получилось: ", "Something went wrong: ") + e.Message; return; }
        done = true; no.Visible = false; lang.Visible = false; go.Text = T("Готово", "Done"); desk.Enabled = run.Enabled = false;
        text.Text = removing ? T("Fun удалён.", "Fun has been removed.") : T("Готово! Fun есть в меню Пуск.\nУдалить можно через «Параметры → Приложения».", "Done! Fun is in the Start menu.\nTo remove it, open Settings → Apps.");
        if (!removing && run.Checked) { Process.Start(Exe); Close(); }
    }

    static void Link(string path)
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
        object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { path });
        Type lt = l.GetType();
        lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { Exe });
        lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { Dir });
        lt.InvokeMember("Description", BindingFlags.SetProperty, null, l, new object[] { "Fun" });
        lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
    }

    void Install()
    {
        Directory.CreateDirectory(Dir);
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Fun.exe"))
        using (FileStream f = File.Create(Exe)) s.CopyTo(f);
        if (!string.Equals(Application.ExecutablePath, Un, StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath, Un, true);
        Link(StartMenu); if (desk.Checked) Link(Desk);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Settings)) k.SetValue("English", En ? 1 : 0, RegistryValueKind.DWord);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
        {
            k.SetValue("DisplayName", "Fun"); k.SetValue("DisplayVersion", "1.0"); k.SetValue("DisplayIcon", Exe);
            k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", "\"" + Un + "\" /uninstall");
            k.SetValue("EstimatedSize", (int)((new FileInfo(Exe).Length + new FileInfo(Un).Length) / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }

    void Remove()
    {
        File.Delete(Desk); File.Delete(StartMenu);
        if (File.Exists(Exe)) File.Delete(Exe);
        Registry.CurrentUser.DeleteSubKeyTree(RegKey, false); Registry.CurrentUser.DeleteSubKeyTree(Settings, false);
    }

    // Работающий exe не может удалить сам себя, это делает cmd через пару секунд.
    // Удаляется только Uninstall.exe и папка, если она пустая.
    static void RemoveSelf()
    {
        if (!string.Equals(Application.ExecutablePath, Un, StringComparison.OrdinalIgnoreCase)) return;
        ProcessStartInfo i = new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Un + "\" & rmdir \"" + Dir + "\"");
        i.CreateNoWindow = true; i.UseShellExecute = false; i.WorkingDirectory = Path.GetTempPath(); Process.Start(i);
    }

    [STAThread]
    static void Main(string[] a)
    {
        SetProcessDPIAware(); Application.EnableVisualStyles();
        float s; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) s = g.DpiX / 96f;
        En = GuessEnglish();
        bool remove = a.Length > 0 && a[0] == "/uninstall";
        Setup f = new Setup(remove, s); Application.Run(f);
        if (remove && f.done) RemoveSelf();
    }
}
