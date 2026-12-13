// Tray icon that flips Windows between light and dark mode on a single click,
// and can switch it by itself at sunrise and sunset.
// Technique (registry values + ImmersiveColorSet broadcast) from github.com/danielgjackson/toggle-dark-light.
// Built with the C# 5 compiler that ships with Windows (see build.cmd), so no newer syntax.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class ThemeToggle
{
    const string Key = @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";  // under HKEY_CURRENT_USER
    const string AppKey = @"HKEY_CURRENT_USER\SOFTWARE\ThemeToggle";

    // Where the sun is judged from: the main city of each Windows time zone, as latitude and longitude.
    // Generated from Windows' timezoneMapping.xml (each zone's main IANA zone) and tzdata's zone.tab.
    // shortcut: one city per zone, so sunrise can be off by ~30 min at the far edge of a wide zone; ask for real coordinates if that matters.
    static readonly System.Collections.Generic.Dictionary<string, double[]> Places = new System.Collections.Generic.Dictionary<string, double[]>
    {
        { "UTC-11", new[] { -14.3, -170.7 } },  // Pacific/Pago_Pago
        { "Aleutian Standard Time", new[] { 51.9, -176.7 } },  // America/Adak
        { "Hawaiian Standard Time", new[] { 21.3, -157.9 } },  // Pacific/Honolulu
        { "Marquesas Standard Time", new[] { -9.0, -139.5 } },  // Pacific/Marquesas
        { "Alaskan Standard Time", new[] { 61.2, -149.9 } },  // America/Anchorage
        { "UTC-09", new[] { -23.1, -134.9 } },  // Pacific/Gambier
        { "Pacific Standard Time (Mexico)", new[] { 32.5, -117.0 } },  // America/Tijuana
        { "UTC-08", new[] { -25.1, -130.1 } },  // Pacific/Pitcairn
        { "Pacific Standard Time", new[] { 34.1, -118.2 } },  // America/Los_Angeles
        { "US Mountain Standard Time", new[] { 33.4, -112.1 } },  // America/Phoenix
        { "British Columbia Standard Time", new[] { 49.3, -123.1 } },  // America/Vancouver
        { "Yukon Standard Time", new[] { 60.7, -135.1 } },  // America/Whitehorse
        { "Mountain Standard Time (Mexico)", new[] { 23.2, -106.4 } },  // America/Mazatlan
        { "Mountain Standard Time", new[] { 39.7, -105.0 } },  // America/Denver
        { "Alberta Standard Time", new[] { 53.5, -113.5 } },  // America/Edmonton
        { "Central America Standard Time", new[] { 14.6, -90.5 } },  // America/Guatemala
        { "Central Standard Time", new[] { 41.9, -87.7 } },  // America/Chicago
        { "Easter Island Standard Time", new[] { -27.1, -109.4 } },  // Pacific/Easter
        { "Central Standard Time (Mexico)", new[] { 19.4, -99.2 } },  // America/Mexico_City
        { "Canada Central Standard Time", new[] { 50.4, -104.7 } },  // America/Regina
        { "SA Pacific Standard Time", new[] { 4.6, -74.1 } },  // America/Bogota
        { "Eastern Standard Time (Mexico)", new[] { 21.1, -86.8 } },  // America/Cancun
        { "Eastern Standard Time", new[] { 40.7, -74.0 } },  // America/New_York
        { "Haiti Standard Time", new[] { 18.5, -72.3 } },  // America/Port-au-Prince
        { "Cuba Standard Time", new[] { 23.1, -82.4 } },  // America/Havana
        { "US Eastern Standard Time", new[] { 39.8, -86.2 } },  // America/Indiana/Indianapolis
        { "Manitoba Standard Time", new[] { 49.9, -97.2 } },  // America/Winnipeg
        { "Turks And Caicos Standard Time", new[] { 21.5, -71.1 } },  // America/Grand_Turk
        { "Paraguay Standard Time", new[] { -25.3, -57.7 } },  // America/Asuncion
        { "Atlantic Standard Time", new[] { 44.6, -63.6 } },  // America/Halifax
        { "Venezuela Standard Time", new[] { 10.5, -66.9 } },  // America/Caracas
        { "Central Brazilian Standard Time", new[] { -15.6, -56.1 } },  // America/Cuiaba
        { "SA Western Standard Time", new[] { -16.5, -68.2 } },  // America/La_Paz
        { "Pacific SA Standard Time", new[] { -33.5, -70.7 } },  // America/Santiago
        { "Newfoundland Standard Time", new[] { 47.6, -52.7 } },  // America/St_Johns
        { "Tocantins Standard Time", new[] { -7.2, -48.2 } },  // America/Araguaina
        { "E. South America Standard Time", new[] { -23.5, -46.6 } },  // America/Sao_Paulo
        { "SA Eastern Standard Time", new[] { 4.9, -52.3 } },  // America/Cayenne
        { "Argentina Standard Time", new[] { -34.6, -58.5 } },  // America/Argentina/Buenos_Aires
        { "Greenland Standard Time", new[] { 64.2, -51.7 } },  // America/Godthab
        { "Montevideo Standard Time", new[] { -34.9, -56.2 } },  // America/Montevideo
        { "Magallanes Standard Time", new[] { -53.1, -70.9 } },  // America/Punta_Arenas
        { "Saint Pierre Standard Time", new[] { 47.0, -56.3 } },  // America/Miquelon
        { "Bahia Standard Time", new[] { -13.0, -38.5 } },  // America/Bahia
        { "UTC-02", new[] { -3.9, -32.4 } },  // America/Noronha
        { "Azores Standard Time", new[] { 37.7, -25.7 } },  // Atlantic/Azores
        { "Cape Verde Standard Time", new[] { 14.9, -23.5 } },  // Atlantic/Cape_Verde
        { "GMT Standard Time", new[] { 51.5, -0.1 } },  // Europe/London
        { "Greenwich Standard Time", new[] { 64.2, -21.9 } },  // Atlantic/Reykjavik
        { "Sao Tome Standard Time", new[] { 0.3, 6.7 } },  // Africa/Sao_Tome
        { "Morocco Standard Time", new[] { 33.6, -7.6 } },  // Africa/Casablanca
        { "W. Europe Standard Time", new[] { 52.5, 13.4 } },  // Europe/Berlin
        { "Central Europe Standard Time", new[] { 47.5, 19.1 } },  // Europe/Budapest
        { "Romance Standard Time", new[] { 48.9, 2.3 } },  // Europe/Paris
        { "Central European Standard Time", new[] { 52.2, 21.0 } },  // Europe/Warsaw
        { "W. Central Africa Standard Time", new[] { 6.5, 3.4 } },  // Africa/Lagos
        { "Jordan Standard Time", new[] { 31.9, 35.9 } },  // Asia/Amman
        { "GTB Standard Time", new[] { 44.4, 26.1 } },  // Europe/Bucharest
        { "Middle East Standard Time", new[] { 33.9, 35.5 } },  // Asia/Beirut
        { "Egypt Standard Time", new[] { 30.1, 31.2 } },  // Africa/Cairo
        { "E. Europe Standard Time", new[] { 47.0, 28.8 } },  // Europe/Chisinau
        { "Syria Standard Time", new[] { 33.5, 36.3 } },  // Asia/Damascus
        { "West Bank Standard Time", new[] { 31.5, 35.1 } },  // Asia/Hebron
        { "South Africa Standard Time", new[] { -26.2, 28.0 } },  // Africa/Johannesburg
        { "FLE Standard Time", new[] { 50.4, 30.5 } },  // Europe/Kyiv
        { "Israel Standard Time", new[] { 31.8, 35.2 } },  // Asia/Jerusalem
        { "South Sudan Standard Time", new[] { 4.8, 31.6 } },  // Africa/Juba
        { "Kaliningrad Standard Time", new[] { 54.7, 20.5 } },  // Europe/Kaliningrad
        { "Sudan Standard Time", new[] { 15.6, 32.5 } },  // Africa/Khartoum
        { "Libya Standard Time", new[] { 32.9, 13.2 } },  // Africa/Tripoli
        { "Namibia Standard Time", new[] { -22.6, 17.1 } },  // Africa/Windhoek
        { "Arabic Standard Time", new[] { 33.4, 44.4 } },  // Asia/Baghdad
        { "Turkey Standard Time", new[] { 41.0, 29.0 } },  // Europe/Istanbul
        { "Arab Standard Time", new[] { 24.6, 46.7 } },  // Asia/Riyadh
        { "Belarus Standard Time", new[] { 53.9, 27.6 } },  // Europe/Minsk
        { "Russian Standard Time", new[] { 55.8, 37.6 } },  // Europe/Moscow
        { "E. Africa Standard Time", new[] { -1.3, 36.8 } },  // Africa/Nairobi
        { "Iran Standard Time", new[] { 35.7, 51.4 } },  // Asia/Tehran
        { "Arabian Standard Time", new[] { 25.3, 55.3 } },  // Asia/Dubai
        { "Astrakhan Standard Time", new[] { 46.4, 48.0 } },  // Europe/Astrakhan
        { "Azerbaijan Standard Time", new[] { 40.4, 49.9 } },  // Asia/Baku
        { "Russia Time Zone 3", new[] { 53.2, 50.1 } },  // Europe/Samara
        { "Mauritius Standard Time", new[] { -20.2, 57.5 } },  // Indian/Mauritius
        { "Saratov Standard Time", new[] { 51.6, 46.0 } },  // Europe/Saratov
        { "Georgian Standard Time", new[] { 41.7, 44.8 } },  // Asia/Tbilisi
        { "Volgograd Standard Time", new[] { 48.7, 44.4 } },  // Europe/Volgograd
        { "Caucasus Standard Time", new[] { 40.2, 44.5 } },  // Asia/Yerevan
        { "Afghanistan Standard Time", new[] { 34.5, 69.2 } },  // Asia/Kabul
        { "West Asia Standard Time", new[] { 41.3, 69.3 } },  // Asia/Tashkent
        { "Ekaterinburg Standard Time", new[] { 56.9, 60.6 } },  // Asia/Yekaterinburg
        { "Pakistan Standard Time", new[] { 24.9, 67.0 } },  // Asia/Karachi
        { "Qyzylorda Standard Time", new[] { 44.8, 65.5 } },  // Asia/Qyzylorda
        { "India Standard Time", new[] { 22.5, 88.4 } },  // Asia/Kolkata
        { "Sri Lanka Standard Time", new[] { 6.9, 79.8 } },  // Asia/Colombo
        { "Nepal Standard Time", new[] { 27.7, 85.3 } },  // Asia/Kathmandu
        { "Central Asia Standard Time", new[] { 42.9, 74.6 } },  // Asia/Bishkek
        { "Bangladesh Standard Time", new[] { 23.7, 90.4 } },  // Asia/Dhaka
        { "Omsk Standard Time", new[] { 55.0, 73.4 } },  // Asia/Omsk
        { "Myanmar Standard Time", new[] { 16.8, 96.2 } },  // Asia/Yangon
        { "SE Asia Standard Time", new[] { 13.8, 100.5 } },  // Asia/Bangkok
        { "Altai Standard Time", new[] { 53.4, 83.8 } },  // Asia/Barnaul
        { "W. Mongolia Standard Time", new[] { 48.0, 91.7 } },  // Asia/Hovd
        { "North Asia Standard Time", new[] { 56.0, 92.8 } },  // Asia/Krasnoyarsk
        { "N. Central Asia Standard Time", new[] { 55.0, 82.9 } },  // Asia/Novosibirsk
        { "Tomsk Standard Time", new[] { 56.5, 85.0 } },  // Asia/Tomsk
        { "China Standard Time", new[] { 31.2, 121.5 } },  // Asia/Shanghai
        { "North Asia East Standard Time", new[] { 52.3, 104.3 } },  // Asia/Irkutsk
        { "Singapore Standard Time", new[] { 1.3, 103.8 } },  // Asia/Singapore
        { "W. Australia Standard Time", new[] { -31.9, 115.8 } },  // Australia/Perth
        { "Taipei Standard Time", new[] { 25.1, 121.5 } },  // Asia/Taipei
        { "Ulaanbaatar Standard Time", new[] { 47.9, 106.9 } },  // Asia/Ulaanbaatar
        { "Aus Central W. Standard Time", new[] { -31.7, 128.9 } },  // Australia/Eucla
        { "Transbaikal Standard Time", new[] { 52.0, 113.5 } },  // Asia/Chita
        { "Tokyo Standard Time", new[] { 35.7, 139.7 } },  // Asia/Tokyo
        { "North Korea Standard Time", new[] { 39.0, 125.8 } },  // Asia/Pyongyang
        { "Korea Standard Time", new[] { 37.5, 127.0 } },  // Asia/Seoul
        { "Yakutsk Standard Time", new[] { 62.0, 129.7 } },  // Asia/Yakutsk
        { "Cen. Australia Standard Time", new[] { -34.9, 138.6 } },  // Australia/Adelaide
        { "AUS Central Standard Time", new[] { -12.5, 130.8 } },  // Australia/Darwin
        { "E. Australia Standard Time", new[] { -27.5, 153.0 } },  // Australia/Brisbane
        { "AUS Eastern Standard Time", new[] { -33.9, 151.2 } },  // Australia/Sydney
        { "West Pacific Standard Time", new[] { -9.5, 147.2 } },  // Pacific/Port_Moresby
        { "Tasmania Standard Time", new[] { -42.9, 147.3 } },  // Australia/Hobart
        { "Vladivostok Standard Time", new[] { 43.2, 131.9 } },  // Asia/Vladivostok
        { "Lord Howe Standard Time", new[] { -31.6, 159.1 } },  // Australia/Lord_Howe
        { "Bougainville Standard Time", new[] { -6.2, 155.6 } },  // Pacific/Bougainville
        { "Russia Time Zone 10", new[] { 67.5, 153.7 } },  // Asia/Srednekolymsk
        { "Magadan Standard Time", new[] { 59.6, 150.8 } },  // Asia/Magadan
        { "Norfolk Standard Time", new[] { -29.1, 168.0 } },  // Pacific/Norfolk
        { "Sakhalin Standard Time", new[] { 47.0, 142.7 } },  // Asia/Sakhalin
        { "Central Pacific Standard Time", new[] { -9.5, 160.2 } },  // Pacific/Guadalcanal
        { "Russia Time Zone 11", new[] { 53.0, 158.7 } },  // Asia/Kamchatka
        { "New Zealand Standard Time", new[] { -36.9, 174.8 } },  // Pacific/Auckland
        { "UTC+12", new[] { 1.4, 173.0 } },  // Pacific/Tarawa
        { "Fiji Standard Time", new[] { -18.1, 178.4 } },  // Pacific/Fiji
        { "Chatham Islands Standard Time", new[] { -44.0, -176.6 } },  // Pacific/Chatham
        { "UTC+13", new[] { -2.8, -171.7 } },  // Pacific/Enderbury
        { "Tonga Standard Time", new[] { -21.1, -175.2 } },  // Pacific/Tongatapu
        { "Samoa Standard Time", new[] { -13.8, -171.7 } },  // Pacific/Apia
        { "Line Islands Standard Time", new[] { 1.9, -157.3 } },  // Pacific/Kiritimati
    };

    static bool? sunWasUp;  // the sun's state at the last check, null when the schedule is off

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, string lParam, uint flags, uint timeout, out UIntPtr result);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    struct Margins { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")]
    static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll")]
    static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr src, int srcX, int srcY, uint rop);

    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);

    static bool IsLight()
    {
        return (Registry.GetValue(Key, "SystemUsesLightTheme", 1) as int? ?? 1) != 0;
    }

    static void Set(bool light)
    {
        Registry.SetValue(Key, "AppsUseLightTheme", light ? 1 : 0, RegistryValueKind.DWord);
        Registry.SetValue(Key, "SystemUsesLightTheme", light ? 1 : 0, RegistryValueKind.DWord);
    }

    // Sets the theme, updates the icon, then tells other programs.
    static void Apply(NotifyIcon tray, bool light)
    {
        Set(light);
        Refresh(tray);
        // Off the UI thread so a slow program cannot freeze the icon or its menu.
        ThreadPool.QueueUserWorkItem(delegate { Broadcast(); });
    }

    static bool SunScheduleOn()
    {
        return (Registry.GetValue(AppKey, "SunSchedule", 0) as int? ?? 0) != 0;
    }

    // The configured time zone's city, or null for zones with no city (UTC, Dateline).
    static double[] Place()
    {
        TimeZoneInfo.ClearCachedData();  // otherwise a time zone change in Settings goes unseen until restart
        double[] place;
        return Places.TryGetValue(TimeZoneInfo.Local.Id, out place) ? place : null;
    }

    // Low-precision solar position (Astronomical Almanac), good to about a minute of sunrise time.
    // Polar day and night come out right with no special case.
    static bool SunUp(DateTime utc, double lat, double lon)
    {
        double d = Math.PI / 180, n = (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
        double g = (357.528 + 0.9856003 * n) * d;
        double ecliptic = (280.460 + 0.9856474 * n + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * d;
        double tilt = (23.439 - 0.0000004 * n) * d;
        double ra = Math.Atan2(Math.Cos(tilt) * Math.Sin(ecliptic), Math.Cos(ecliptic));
        double dec = Math.Asin(Math.Sin(tilt) * Math.Sin(ecliptic));
        double hourAngle = (280.46061837 + 360.98564736629 * n + lon) * d - ra;
        double altitude = Math.Asin(Math.Sin(lat * d) * Math.Sin(dec) + Math.Cos(lat * d) * Math.Cos(dec) * Math.Cos(hourAngle));
        return altitude > -0.833 * d;  // the standard sunrise line: refraction plus the sun's radius
    }

    // Known sunrises and sunsets, checked by build.cmd before it installs a new build.
    static bool SelfTest()
    {
        Func<int, int, int, int, int, DateTime> at = (y, mo, dd, h, mi) => new DateTime(y, mo, dd, h, mi, 0, DateTimeKind.Utc);
        return !SunUp(at(2026, 6, 21, 3, 30), 51.5, -0.1) && SunUp(at(2026, 6, 21, 3, 55), 51.5, -0.1)    // London sunrise 03:43 UTC
            && SunUp(at(2026, 6, 21, 20, 10), 51.5, -0.1) && !SunUp(at(2026, 6, 21, 20, 35), 51.5, -0.1)  // London sunset 20:21 UTC
            && !SunUp(at(2026, 12, 12, 18, 35), -27.5, 153.0) && SunUp(at(2026, 12, 12, 19, 0), -27.5, 153.0)  // Brisbane sunrise 18:47 UTC
            && !SunUp(at(2026, 12, 21, 11, 0), 69.6, 18.9) && SunUp(at(2026, 6, 21, 23, 0), 69.6, 18.9);  // Tromsø polar night, midnight sun
    }

    // Applies the theme only when the sun crosses the horizon, so a manual click holds until the next sunrise or sunset.
    static void CheckSun(NotifyIcon tray)
    {
        double[] place = Place();
        if (!SunScheduleOn() || place == null) { sunWasUp = null; return; }
        bool up = SunUp(DateTime.UtcNow, place[0], place[1]);
        if (up == sunWasUp) return;
        sunWasUp = up;
        if (up != IsLight()) Apply(tray, up);
    }

    // Tells running programs and the taskbar to repaint. Can block for seconds if another program is slow to answer.
    static void Broadcast()
    {
        UIntPtr result;
        // Sent twice: the second broadcast is what makes Task Manager repaint.
        for (int i = 0; i < 2; i++)
            SendMessageTimeout((IntPtr)0xFFFF /* HWND_BROADCAST */, 0x001A /* WM_SETTINGCHANGE */, UIntPtr.Zero,
                "ImmersiveColorSet", 0x0002 /* SMTO_ABORTIFHUNG */, 5000, out result);
    }

    // Windows 11's "Brightness" glyph (a sun), dark on a light taskbar and white on a dark one.
    // shortcut: this font exists only on Windows 11, on Windows 10 switch to "Segoe MDL2 Assets" (same code).
    static Icon Draw()
    {
        // The glyph's lines are 1 pixel wide at tray size and drawn as text they fade or turn blocky.
        // So: draw its outline 4 times too big, thicken it slightly, then shrink to the tray's real pixel size.
        // shortcut: uses the main display's scaling, a second monitor at a different scale gets a resized icon.
        int size = SystemInformation.SmallIconSize.Width, big = size * 4;
        bool light = IsLight();
        Brush brush = light ? Brushes.Black : Brushes.White;
        using (Bitmap large = new Bitmap(big, big))
        using (Bitmap bmp = new Bitmap(size, size))
        {
            using (Graphics g = Graphics.FromImage(large))
            using (GraphicsPath path = new GraphicsPath())
            using (FontFamily family = new FontFamily("Segoe Fluent Icons"))
            // Thin white lines on dark look fainter than black on light, so dark mode gets a heavier line.
            using (Pen pen = new Pen(brush, big * (light ? 0.3f : 0.5f) / 16))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // GenericTypographic drops the side padding, so the glyph fills the bitmap.
                path.AddString("", family, 0, big, new PointF(0, 0), StringFormat.GenericTypographic);
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(large, 0, 0, size, size);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    static void Refresh(NotifyIcon tray)
    {
        Icon old = tray.Icon;
        tray.Icon = Draw();
        // Icon.FromHandle does not own its handle, so free it here.
        if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
    }

    static GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = radius * 2;
        GraphicsPath path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // Draws with alpha onto the acrylic: GDI+ paints a premultiplied bitmap and GDI copies it with its alpha,
    // which DWM then blends with the backdrop. Graphics.DrawImage, or painting directly, would drop the alpha.
    static void Blit(Graphics target, Size size, Color background, Action<Graphics> draw)
    {
        if (size.Width <= 0 || size.Height <= 0) return;
        using (Bitmap bmp = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(background);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;  // ClearType needs an opaque background
                draw(g);
            }
            IntPtr hdc = target.GetHdc(), mem = CreateCompatibleDC(hdc), hbm = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, hbm);
            BitBlt(hdc, 0, 0, size.Width, size.Height, mem, 0, 0, 0x00CC0020 /* SRCCOPY */);
            SelectObject(mem, old);
            DeleteObject(hbm);
            DeleteDC(mem);
            target.ReleaseHdc(hdc);
        }
    }

    // The taskbar's own menus are XAML flyouts, which a Win32 menu cannot look like, so this draws one to their
    // measurements (from screenshots at 100% scaling, before scaling): rows 32 tall with 2 of padding above and below,
    // icons 15 in from the edge, text 28 after its icon and 16 clear of the right edge, 12 above the taskbar, acrylic.
    // A check column sits before the icons, as in Windows 11's own menus with toggles.
    class Flyout : Form
    {
        public readonly bool Light;
        public Color Tint;  // painted over the acrylic, or the whole background where there is none
        public int Choice;
        public readonly Font TextFont, IconFont;

        public Flyout(bool light)
        {
            Light = light;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AccessibleRole = AccessibleRole.MenuPopup;
            TextFont = new Font("Segoe UI Variable Text", Px(14), GraphicsUnit.Pixel);
            IconFont = new Font("Segoe Fluent Icons", Px(16), GraphicsUnit.Pixel);
        }

        public int Px(float v) { return (int)Math.Round(v * SystemInformation.SmallIconSize.Width / 16f); }

        public void Add(int id, string glyph, string text, bool isChecked, bool enabled)
        {
            Item item = new Item(this, id, glyph, text, isChecked);
            item.Enabled = enabled;
            item.SetBounds(0, Px(2) + Controls.Count * Px(32), 0, Px(32));
            Controls.Add(item);
        }

        // Centred on the pointer, kept 12 from the screen's edges, its bottom 12 above the taskbar.
        // Math.Min keeps it above the pointer when the taskbar auto-hides and the work area reaches the screen's bottom.
        // shortcut: centres on the pointer, the taskbar's menus centre on their button, so this can sit up to ~12 px off.
        public void ShowAt(Point p)
        {
            int textWidth = 0;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                foreach (Control c in Controls)
                    textWidth = Math.Max(textWidth, (int)Math.Ceiling(g.MeasureString(c.Text, TextFont, PointF.Empty, StringFormat.GenericTypographic).Width));
            int width = Px(71 + 16) + textWidth, height = Px(4) + Controls.Count * Px(32);
            foreach (Control c in Controls) c.Width = width;
            Rectangle area = Screen.FromPoint(p).WorkingArea;
            int x = Math.Max(area.Left + Px(12), Math.Min(p.X - width / 2, area.Right - Px(12) - width));
            SetBounds(x, Math.Min(p.Y, area.Bottom) - Px(12) - height, width, height);
            ShowDialog();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80;  // WS_EX_TOOLWINDOW: kept out of Alt+Tab
                p.ClassStyle |= 0x20000;  // CS_DROPSHADOW, drawn rounded by Windows 11
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = Light ? 0 : 1, round = 2 /* DWMWCP_ROUND */, backdrop = 3 /* DWMSBT_TRANSIENTWINDOW, the flyouts' acrylic */;
            DwmSetWindowAttribute(Handle, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, 4);
            DwmSetWindowAttribute(Handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, 4);
            // Acrylic needs Windows 11 22H2 or later; before that the menu gets the flyouts' solid colour.
            Margins all = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            if (DwmSetWindowAttribute(Handle, 38 /* DWMWA_SYSTEMBACKDROP_TYPE */, ref backdrop, 4) == 0)
            {
                DwmExtendFrameIntoClientArea(Handle, ref all);
                // Windows' acrylic shows about 54% light layer, measured; the taskbar menus show 85% (#FCFCFC)
                // in light and 96% (#2C2C2C) in dark. These tints make up the difference.
                Tint = Light ? Color.FromArgb(163, 252, 252, 252) : Color.FromArgb(230, 44, 44, 44);
            }
            else Tint = Light ? Color.FromArgb(249, 249, 249) : Color.FromArgb(44, 44, 44);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Blit(e.Graphics, ClientSize, Tint, delegate { });
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ActiveControl = null;  // opened with the mouse, so no row starts highlighted
            Activate();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        protected override bool ProcessDialogKey(Keys key)
        {
            if (key == Keys.Escape) { Close(); return true; }
            if (key == Keys.Up || key == Keys.Down) { SelectNextControl(ActiveControl, key == Keys.Down, true, false, true); return true; }
            return base.ProcessDialogKey(key);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { TextFont.Dispose(); IconFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    class Item : Control
    {
        readonly Flyout menu;
        readonly int id;
        readonly string glyph;
        readonly bool isChecked;

        public Item(Flyout menu, int id, string glyph, string text, bool isChecked)
        {
            this.menu = menu; this.id = id; this.glyph = glyph; this.isChecked = isChecked;
            Text = AccessibleName = text;
            AccessibleRole = AccessibleRole.MenuItem;
            SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            TabStop = true;
        }

        // Highlighted under the pointer or when reached with the arrow keys; focus is what screen readers follow.
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (Focused) menu.ActiveControl = null; }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (ClientRectangle.Contains(e.Location)) Pick(); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) Pick(); }

        void Pick() { menu.Choice = id; menu.Close(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Blit(e.Graphics, ClientSize, menu.Tint, delegate(Graphics g)
            {
                if (Focused)
                    using (GraphicsPath path = Rounded(new Rectangle(menu.Px(4), menu.Px(2), Width - menu.Px(8), Height - menu.Px(4)), menu.Px(4)))
                    using (Brush hover = new SolidBrush(menu.Light ? Color.FromArgb(9, 0, 0, 0) : Color.FromArgb(15, 255, 255, 255)))
                        g.FillPath(hover, path);
                // Windows 11's text colours: primary and disabled, for light and dark.
                Color ink = menu.Light ? Color.FromArgb(Enabled ? 228 : 92, 0, 0, 0) : Color.FromArgb(Enabled ? 255 : 93, 255, 255, 255);
                // One pixel below centre, as measured on the taskbar's menus.
                float iconY = (Height - menu.Px(16)) / 2f + menu.Px(1);
                using (Brush brush = new SolidBrush(ink))
                using (StringFormat middle = new StringFormat(StringFormat.GenericTypographic))
                {
                    middle.LineAlignment = StringAlignment.Center;
                    if (isChecked) g.DrawString("", menu.IconFont, brush, menu.Px(15), iconY, StringFormat.GenericTypographic);
                    g.DrawString(glyph, menu.IconFont, brush, menu.Px(43), iconY, StringFormat.GenericTypographic);
                    g.DrawString(Text, menu.TextFont, brush, new RectangleF(menu.Px(71), menu.Px(1), Width, Height), middle);
                }
            });
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Access(this); }

        // Tells screen readers whether a toggle is on.
        class Access : ControlAccessibleObject
        {
            public Access(Item item) : base(item) { }
            public override AccessibleStates State
            {
                get { return base.State | (((Item)Owner).isChecked ? AccessibleStates.Checked : AccessibleStates.None); }
            }
        }
    }

    static void ShowMenu(NotifyIcon tray)
    {
        bool atLogin = Registry.GetValue(@"HKEY_CURRENT_USER\" + RunKey, "ThemeToggle", null) != null;
        bool sun = SunScheduleOn();
        int choice;
        using (Flyout menu = new Flyout(IsLight()))
        {
            menu.Add(1, "" /* PowerButton */, "Start at login", atLogin, true);
            // Greyed out in time zones with no city to take sunrise and sunset from.
            menu.Add(3, "" /* Brightness */, "Switch at sunrise and sunset", sun, Place() != null);
            menu.Add(2, "" /* Cancel */, "Exit", false, true);
            menu.ShowAt(Cursor.Position);
            choice = menu.Choice;
        }

        if (choice == 1)
            using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (atLogin) run.DeleteValue("ThemeToggle", false);
                else run.SetValue("ThemeToggle", "\"" + Application.ExecutablePath + "\"");
            }
        if (choice == 3)
        {
            Registry.SetValue(AppKey, "SunSchedule", sun ? 0 : 1, RegistryValueKind.DWord);
            CheckSun(tray);  // turning it on applies the current theme at once
        }
        if (choice == 2) Application.Exit();
    }

    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();  // without this Windows reports the icon size as 16 at every display scale

        // Toggle once and exit with no icon: used to test the build from a command line.
        if (args.Length > 0 && args[0] == "--toggle") { Set(!IsLight()); Broadcast(); return; }
        if (args.Length > 0 && args[0] == "--selftest") Environment.Exit(SelfTest() ? 0 : 1);

        bool first;
        using (new Mutex(true, "ThemeToggle.SingleInstance", out first))
        {
            if (!first) return;
            using (NotifyIcon tray = new NotifyIcon())
            {
                tray.Text = "Toggle light/dark mode";
                tray.MouseClick += delegate(object sender, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Right) { ShowMenu(tray); return; }
                    if (e.Button != MouseButtons.Left) return;
                    Apply(tray, !IsLight());
                };
                // Polled each minute rather than timed to the next sunrise, so sleep, clock and time zone changes need no handling.
                System.Windows.Forms.Timer sunTimer = new System.Windows.Forms.Timer();
                sunTimer.Interval = 60 * 1000;
                sunTimer.Tick += delegate { CheckSun(tray); };
                sunTimer.Start();
                CheckSun(tray);
                // Keeps the icon right when the theme is changed from Settings.
                UserPreferenceChangedEventHandler onChange = delegate { Refresh(tray); };
                SystemEvents.UserPreferenceChanged += onChange;
                Refresh(tray);
                tray.Visible = true;
                Application.Run();
                SystemEvents.UserPreferenceChanged -= onChange;
            }
        }
    }
}
