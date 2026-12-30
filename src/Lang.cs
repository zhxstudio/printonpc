using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

// Тексты и настройки. Ключ словаря: русская строка.
static class L
{
    const string Key = @"Software\FunScreenDraw";
    public static bool En;

    static readonly Dictionary<string, string> Words = new Dictionary<string, string>
    {
        { "Стекло", "Glass" }, { "Металл", "Metal" }, { "Ртуть", "Mercury" }, { "Доска", "Board" }, { "Краска", "Paint" },
        { "Радуга", "Rainbow" }, { "Лава", "Lava" }, { "Голограм", "Hologram" }, { "Галактика", "Galaxy" }, { "Слизь", "Slime" },
        { "Клякса", "Splat" }, { "Огонь", "Fire" }, { "Пузыри", "Bubbles" }, { "Конфетти", "Confetti" }, { "Салют", "Firework" },
        { "Ластик", "Eraser" }, { "Стекает", "Dripping" }, { "Снег", "Snow" },
        { "Стереть всё", "Clear all" }, { "Отменить", "Undo" }, { "Размер ", "Size " },
        { "Начать рисовать", "Start drawing" }, { "Рисование включено", "Drawing is on" },
        { "Показать панель", "Show panel" }, { "Спрятать всё", "Hide everything" }, { "Выйти", "Exit" },
        { "Fun: рисование на экране", "Fun: draw on your screen" },
        { "Тяни, чтобы передвинуть", "Drag to move" }, { "Switch to English", "Переключить на русский" },
        { "Спрятать панель (вернуть: значок возле часов)", "Hide the panel (bring it back from the tray icon)" },
        { "Выйти (Ctrl+Alt+Q)", "Exit (Ctrl+Alt+Q)" },
        { "Тяни мышкой: ртуть будет отскакивать", "Drag to draw a board, mercury bounces off it" },
        { "Включить или выключить подтёки", "Turn drips on or off" }, { "Снегопад на весь экран", "Snow all over the screen" },
        { "Ctrl+Alt+D рисовать вкл/выкл\nCtrl+Alt+Z отменить\nCtrl+Alt+C стереть, +Q выйти\nCtrl+Alt+H спрятать всё\nПравая кнопка: ластик, колесо: размер",
          "Ctrl+Alt+D drawing on/off\nCtrl+Alt+Z undo\nCtrl+Alt+C clear, +Q exit\nCtrl+Alt+H hide everything\nRight button: eraser, wheel: size" },
    };

    public static string T(string ru)
    {
        string en; return En && Words.TryGetValue(ru, out en) ? en : ru;
    }

    public static int Get(string name, int def)
    {
        try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) { object v = k == null ? null : k.GetValue(name); return v is int ? (int)v : def; } }
        catch (Exception) { return def; }
    }
    public static void Put(string name, int v)
    {
        try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, v, RegistryValueKind.DWord); }
        catch (Exception) { }
    }

    // Первый запуск: язык как в Windows
    public static void Load()
    {
        string w = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        En = Get("English", Array.IndexOf(new string[] { "ru", "uk", "be", "kk" }, w) >= 0 ? 0 : 1) == 1;
    }
}
