// Tray icon that flips Windows between light and dark mode on a single click,
// and can switch it by itself at sunrise and sunset.
// Technique (registry values + ImmersiveColorSet broadcast) from github.com/danielgjackson/toggle-dark-light.
// Built with the C# 5 compiler that ships with Windows (see install.cmd), so no newer syntax.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Media = System.Windows.Media;

// The name notifications and Task Manager show, in place of "ThemeToggle.exe".
[assembly: System.Reflection.AssemblyTitle("Theme Toggle")]
[assembly: System.Reflection.AssemblyProduct("Theme Toggle")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

static class ThemeToggle
{
    const string Key = @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";  // under HKEY_CURRENT_USER
    // Where Task Manager and Settings record that a login item was turned off, leaving its Run entry in place.
    const string StartupApprovedKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";  // under HKEY_CURRENT_USER
    const string AppSubKey = @"SOFTWARE\ThemeToggle";  // under HKEY_CURRENT_USER
    const string AppKey = @"HKEY_CURRENT_USER\" + AppSubKey;
    // Set by install.cmd and uninstall.cmd to close the running copy, so it removes its tray icon on the way out.
    const string ExitSignal = "ThemeToggle.Exit";
    // Set by a second launch, so the running copy can say where its icon is.
    const string ShowSignal = "ThemeToggle.Show";

    class Place
    {
        public readonly string Name;
        public readonly double Lat, Lon;
        public Place(string name, double lat, double lon) { Name = name; Lat = lat; Lon = lon; }
    }

    // Where the sun is judged from: the main city of each Windows time zone, as latitude and longitude.
    // Generated from Windows' timezoneMapping.xml (each zone's main IANA zone) and tzdata's zone.tab.
    // One city per zone, so sunrise can be up to about an hour off across a wide zone (Mumbai against Kolkata).
    // The menu names the city, and a Location value in the app's registry key replaces it (see CustomPlace).
    static readonly System.Collections.Generic.Dictionary<string, Place> Places = new System.Collections.Generic.Dictionary<string, Place>
    {
        { "UTC-11", new Place("Pago Pago", -14.3, -170.7) },  // Pacific/Pago_Pago
        { "Aleutian Standard Time", new Place("Adak", 51.9, -176.7) },  // America/Adak
        { "Hawaiian Standard Time", new Place("Honolulu", 21.3, -157.9) },  // Pacific/Honolulu
        { "Marquesas Standard Time", new Place("Marquesas", -9.0, -139.5) },  // Pacific/Marquesas
        { "Alaskan Standard Time", new Place("Anchorage", 61.2, -149.9) },  // America/Anchorage
        { "UTC-09", new Place("Gambier", -23.1, -134.9) },  // Pacific/Gambier
        { "Pacific Standard Time (Mexico)", new Place("Tijuana", 32.5, -117.0) },  // America/Tijuana
        { "UTC-08", new Place("Pitcairn", -25.1, -130.1) },  // Pacific/Pitcairn
        { "Pacific Standard Time", new Place("Los Angeles", 34.1, -118.2) },  // America/Los_Angeles
        { "US Mountain Standard Time", new Place("Phoenix", 33.4, -112.1) },  // America/Phoenix
        { "British Columbia Standard Time", new Place("Vancouver", 49.3, -123.1) },  // America/Vancouver
        { "Yukon Standard Time", new Place("Whitehorse", 60.7, -135.1) },  // America/Whitehorse
        { "Mountain Standard Time (Mexico)", new Place("Mazatlan", 23.2, -106.4) },  // America/Mazatlan
        { "Mountain Standard Time", new Place("Denver", 39.7, -105.0) },  // America/Denver
        { "Alberta Standard Time", new Place("Edmonton", 53.5, -113.5) },  // America/Edmonton
        { "Central America Standard Time", new Place("Guatemala City", 14.6, -90.5) },  // America/Guatemala
        { "Central Standard Time", new Place("Chicago", 41.9, -87.7) },  // America/Chicago
        { "Easter Island Standard Time", new Place("Easter Island", -27.1, -109.4) },  // Pacific/Easter
        { "Central Standard Time (Mexico)", new Place("Mexico City", 19.4, -99.2) },  // America/Mexico_City
        { "Canada Central Standard Time", new Place("Regina", 50.4, -104.7) },  // America/Regina
        { "SA Pacific Standard Time", new Place("Bogota", 4.6, -74.1) },  // America/Bogota
        { "Eastern Standard Time (Mexico)", new Place("Cancun", 21.1, -86.8) },  // America/Cancun
        { "Eastern Standard Time", new Place("New York", 40.7, -74.0) },  // America/New_York
        { "Haiti Standard Time", new Place("Port-au-Prince", 18.5, -72.3) },  // America/Port-au-Prince
        { "Cuba Standard Time", new Place("Havana", 23.1, -82.4) },  // America/Havana
        { "US Eastern Standard Time", new Place("Indianapolis", 39.8, -86.2) },  // America/Indiana/Indianapolis
        { "Manitoba Standard Time", new Place("Winnipeg", 49.9, -97.2) },  // America/Winnipeg
        { "Turks And Caicos Standard Time", new Place("Grand Turk", 21.5, -71.1) },  // America/Grand_Turk
        { "Paraguay Standard Time", new Place("Asuncion", -25.3, -57.7) },  // America/Asuncion
        { "Atlantic Standard Time", new Place("Halifax", 44.6, -63.6) },  // America/Halifax
        { "Venezuela Standard Time", new Place("Caracas", 10.5, -66.9) },  // America/Caracas
        { "Central Brazilian Standard Time", new Place("Cuiaba", -15.6, -56.1) },  // America/Cuiaba
        { "SA Western Standard Time", new Place("La Paz", -16.5, -68.2) },  // America/La_Paz
        { "Pacific SA Standard Time", new Place("Santiago", -33.5, -70.7) },  // America/Santiago
        { "Newfoundland Standard Time", new Place("St. John's", 47.6, -52.7) },  // America/St_Johns
        { "Tocantins Standard Time", new Place("Araguaina", -7.2, -48.2) },  // America/Araguaina
        { "E. South America Standard Time", new Place("Sao Paulo", -23.5, -46.6) },  // America/Sao_Paulo
        { "SA Eastern Standard Time", new Place("Cayenne", 4.9, -52.3) },  // America/Cayenne
        { "Argentina Standard Time", new Place("Buenos Aires", -34.6, -58.5) },  // America/Argentina/Buenos_Aires
        { "Greenland Standard Time", new Place("Nuuk", 64.2, -51.7) },  // America/Godthab
        { "Montevideo Standard Time", new Place("Montevideo", -34.9, -56.2) },  // America/Montevideo
        { "Magallanes Standard Time", new Place("Punta Arenas", -53.1, -70.9) },  // America/Punta_Arenas
        { "Saint Pierre Standard Time", new Place("Miquelon", 47.0, -56.3) },  // America/Miquelon
        { "Bahia Standard Time", new Place("Bahia", -13.0, -38.5) },  // America/Bahia
        { "UTC-02", new Place("Noronha", -3.9, -32.4) },  // America/Noronha
        { "Mid-Atlantic Standard Time", new Place("Noronha", -3.9, -32.4) },  // "Mid-Atlantic - Old" in Settings, no IANA zone: same as UTC-02
        { "Azores Standard Time", new Place("Ponta Delgada", 37.7, -25.7) },  // Atlantic/Azores
        { "Cape Verde Standard Time", new Place("Praia", 14.9, -23.5) },  // Atlantic/Cape_Verde
        { "GMT Standard Time", new Place("London", 51.5, -0.1) },  // Europe/London
        { "Greenwich Standard Time", new Place("Reykjavik", 64.2, -21.9) },  // Atlantic/Reykjavik
        { "Sao Tome Standard Time", new Place("Sao Tome", 0.3, 6.7) },  // Africa/Sao_Tome
        { "Morocco Standard Time", new Place("Casablanca", 33.6, -7.6) },  // Africa/Casablanca
        { "W. Europe Standard Time", new Place("Berlin", 52.5, 13.4) },  // Europe/Berlin
        { "Central Europe Standard Time", new Place("Budapest", 47.5, 19.1) },  // Europe/Budapest
        { "Romance Standard Time", new Place("Paris", 48.9, 2.3) },  // Europe/Paris
        { "Central European Standard Time", new Place("Warsaw", 52.2, 21.0) },  // Europe/Warsaw
        { "W. Central Africa Standard Time", new Place("Lagos", 6.5, 3.4) },  // Africa/Lagos
        { "Jordan Standard Time", new Place("Amman", 31.9, 35.9) },  // Asia/Amman
        { "GTB Standard Time", new Place("Bucharest", 44.4, 26.1) },  // Europe/Bucharest
        { "Middle East Standard Time", new Place("Beirut", 33.9, 35.5) },  // Asia/Beirut
        { "Egypt Standard Time", new Place("Cairo", 30.1, 31.2) },  // Africa/Cairo
        { "E. Europe Standard Time", new Place("Chisinau", 47.0, 28.8) },  // Europe/Chisinau
        { "Syria Standard Time", new Place("Damascus", 33.5, 36.3) },  // Asia/Damascus
        { "West Bank Standard Time", new Place("Hebron", 31.5, 35.1) },  // Asia/Hebron
        { "South Africa Standard Time", new Place("Johannesburg", -26.2, 28.0) },  // Africa/Johannesburg
        { "FLE Standard Time", new Place("Kyiv", 50.4, 30.5) },  // Europe/Kyiv
        { "Israel Standard Time", new Place("Jerusalem", 31.8, 35.2) },  // Asia/Jerusalem
        { "South Sudan Standard Time", new Place("Juba", 4.8, 31.6) },  // Africa/Juba
        { "Kaliningrad Standard Time", new Place("Kaliningrad", 54.7, 20.5) },  // Europe/Kaliningrad
        { "Sudan Standard Time", new Place("Khartoum", 15.6, 32.5) },  // Africa/Khartoum
        { "Libya Standard Time", new Place("Tripoli", 32.9, 13.2) },  // Africa/Tripoli
        { "Namibia Standard Time", new Place("Windhoek", -22.6, 17.1) },  // Africa/Windhoek
        { "Arabic Standard Time", new Place("Baghdad", 33.4, 44.4) },  // Asia/Baghdad
        { "Turkey Standard Time", new Place("Istanbul", 41.0, 29.0) },  // Europe/Istanbul
        { "Arab Standard Time", new Place("Riyadh", 24.6, 46.7) },  // Asia/Riyadh
        { "Belarus Standard Time", new Place("Minsk", 53.9, 27.6) },  // Europe/Minsk
        { "Russian Standard Time", new Place("Moscow", 55.8, 37.6) },  // Europe/Moscow
        { "E. Africa Standard Time", new Place("Nairobi", -1.3, 36.8) },  // Africa/Nairobi
        { "Iran Standard Time", new Place("Tehran", 35.7, 51.4) },  // Asia/Tehran
        { "Arabian Standard Time", new Place("Dubai", 25.3, 55.3) },  // Asia/Dubai
        { "Astrakhan Standard Time", new Place("Astrakhan", 46.4, 48.0) },  // Europe/Astrakhan
        { "Azerbaijan Standard Time", new Place("Baku", 40.4, 49.9) },  // Asia/Baku
        { "Russia Time Zone 3", new Place("Samara", 53.2, 50.1) },  // Europe/Samara
        { "Mauritius Standard Time", new Place("Port Louis", -20.2, 57.5) },  // Indian/Mauritius
        { "Saratov Standard Time", new Place("Saratov", 51.6, 46.0) },  // Europe/Saratov
        { "Georgian Standard Time", new Place("Tbilisi", 41.7, 44.8) },  // Asia/Tbilisi
        { "Volgograd Standard Time", new Place("Volgograd", 48.7, 44.4) },  // Europe/Volgograd
        { "Caucasus Standard Time", new Place("Yerevan", 40.2, 44.5) },  // Asia/Yerevan
        { "Afghanistan Standard Time", new Place("Kabul", 34.5, 69.2) },  // Asia/Kabul
        { "West Asia Standard Time", new Place("Tashkent", 41.3, 69.3) },  // Asia/Tashkent
        { "Ekaterinburg Standard Time", new Place("Yekaterinburg", 56.9, 60.6) },  // Asia/Yekaterinburg
        { "Pakistan Standard Time", new Place("Karachi", 24.9, 67.0) },  // Asia/Karachi
        { "Qyzylorda Standard Time", new Place("Qyzylorda", 44.8, 65.5) },  // Asia/Qyzylorda
        { "India Standard Time", new Place("Kolkata", 22.5, 88.4) },  // Asia/Kolkata
        { "Sri Lanka Standard Time", new Place("Colombo", 6.9, 79.8) },  // Asia/Colombo
        { "Nepal Standard Time", new Place("Kathmandu", 27.7, 85.3) },  // Asia/Kathmandu
        { "Central Asia Standard Time", new Place("Bishkek", 42.9, 74.6) },  // Asia/Bishkek
        { "Bangladesh Standard Time", new Place("Dhaka", 23.7, 90.4) },  // Asia/Dhaka
        { "Omsk Standard Time", new Place("Omsk", 55.0, 73.4) },  // Asia/Omsk
        { "Myanmar Standard Time", new Place("Yangon", 16.8, 96.2) },  // Asia/Yangon
        { "SE Asia Standard Time", new Place("Bangkok", 13.8, 100.5) },  // Asia/Bangkok
        { "Altai Standard Time", new Place("Barnaul", 53.4, 83.8) },  // Asia/Barnaul
        { "W. Mongolia Standard Time", new Place("Hovd", 48.0, 91.7) },  // Asia/Hovd
        { "North Asia Standard Time", new Place("Krasnoyarsk", 56.0, 92.8) },  // Asia/Krasnoyarsk
        { "N. Central Asia Standard Time", new Place("Novosibirsk", 55.0, 82.9) },  // Asia/Novosibirsk
        { "Tomsk Standard Time", new Place("Tomsk", 56.5, 85.0) },  // Asia/Tomsk
        { "China Standard Time", new Place("Shanghai", 31.2, 121.5) },  // Asia/Shanghai
        { "North Asia East Standard Time", new Place("Irkutsk", 52.3, 104.3) },  // Asia/Irkutsk
        { "Singapore Standard Time", new Place("Singapore", 1.3, 103.8) },  // Asia/Singapore
        { "W. Australia Standard Time", new Place("Perth", -31.9, 115.8) },  // Australia/Perth
        { "Taipei Standard Time", new Place("Taipei", 25.1, 121.5) },  // Asia/Taipei
        { "Ulaanbaatar Standard Time", new Place("Ulaanbaatar", 47.9, 106.9) },  // Asia/Ulaanbaatar
        { "Aus Central W. Standard Time", new Place("Eucla", -31.7, 128.9) },  // Australia/Eucla
        { "Transbaikal Standard Time", new Place("Chita", 52.0, 113.5) },  // Asia/Chita
        { "Tokyo Standard Time", new Place("Tokyo", 35.7, 139.7) },  // Asia/Tokyo
        { "North Korea Standard Time", new Place("Pyongyang", 39.0, 125.8) },  // Asia/Pyongyang
        { "Korea Standard Time", new Place("Seoul", 37.5, 127.0) },  // Asia/Seoul
        { "Yakutsk Standard Time", new Place("Yakutsk", 62.0, 129.7) },  // Asia/Yakutsk
        { "Cen. Australia Standard Time", new Place("Adelaide", -34.9, 138.6) },  // Australia/Adelaide
        { "AUS Central Standard Time", new Place("Darwin", -12.5, 130.8) },  // Australia/Darwin
        { "E. Australia Standard Time", new Place("Brisbane", -27.5, 153.0) },  // Australia/Brisbane
        { "AUS Eastern Standard Time", new Place("Sydney", -33.9, 151.2) },  // Australia/Sydney
        { "West Pacific Standard Time", new Place("Port Moresby", -9.5, 147.2) },  // Pacific/Port_Moresby
        { "Tasmania Standard Time", new Place("Hobart", -42.9, 147.3) },  // Australia/Hobart
        { "Vladivostok Standard Time", new Place("Vladivostok", 43.2, 131.9) },  // Asia/Vladivostok
        { "Lord Howe Standard Time", new Place("Lord Howe Island", -31.6, 159.1) },  // Australia/Lord_Howe
        { "Bougainville Standard Time", new Place("Bougainville", -6.2, 155.6) },  // Pacific/Bougainville
        { "Russia Time Zone 10", new Place("Srednekolymsk", 67.5, 153.7) },  // Asia/Srednekolymsk
        { "Magadan Standard Time", new Place("Magadan", 59.6, 150.8) },  // Asia/Magadan
        { "Norfolk Standard Time", new Place("Norfolk Island", -29.1, 168.0) },  // Pacific/Norfolk
        { "Sakhalin Standard Time", new Place("Sakhalin", 47.0, 142.7) },  // Asia/Sakhalin
        { "Central Pacific Standard Time", new Place("Honiara", -9.5, 160.2) },  // Pacific/Guadalcanal
        { "Russia Time Zone 11", new Place("Kamchatka", 53.0, 158.7) },  // Asia/Kamchatka
        { "Kamchatka Standard Time", new Place("Kamchatka", 53.0, 158.7) },  // "Petropavlovsk-Kamchatsky - Old" in Settings
        { "New Zealand Standard Time", new Place("Auckland", -36.9, 174.8) },  // Pacific/Auckland
        { "UTC+12", new Place("Tarawa", 1.4, 173.0) },  // Pacific/Tarawa
        { "Fiji Standard Time", new Place("Suva", -18.1, 178.4) },  // Pacific/Fiji
        { "Chatham Islands Standard Time", new Place("Chatham Islands", -44.0, -176.6) },  // Pacific/Chatham
        { "UTC+13", new Place("Kanton", -2.8, -171.7) },  // Pacific/Enderbury
        { "Tonga Standard Time", new Place("Nuku'alofa", -21.1, -175.2) },  // Pacific/Tongatapu
        { "Samoa Standard Time", new Place("Apia", -13.8, -171.7) },  // Pacific/Apia
        { "Line Islands Standard Time", new Place("Kiritimati", 1.9, -157.3) },  // Pacific/Kiritimati
    };

    // The sun's state at the last check, null when the schedule is off. Kept in the registry too,
    // so a restart or login does not undo a click made since the last sunrise or sunset.
    static bool? sunWasUp;

    static bool? LoadSunWasUp()
    {
        object value = Registry.GetValue(AppKey, "SunWasUp", null);
        return value is int ? (int)value != 0 : (bool?)null;
    }

    static void SaveSunWasUp(bool? up)
    {
        sunWasUp = up;
        if (up.HasValue) { Registry.SetValue(AppKey, "SunWasUp", up.Value ? 1 : 0, RegistryValueKind.DWord); return; }
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AppSubKey, true))
            if (key != null) key.DeleteValue("SunWasUp", false);
    }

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

    // The mode for apps, which Settings can set apart from the one for Windows.
    static bool AppsLight()
    {
        return (Registry.GetValue(Key, "AppsUseLightTheme", 1) as int? ?? 1) != 0;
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

    // Where sunrise and sunset are judged from: the Location set in the registry, else the time zone's city.
    // Null in a zone with no city (UTC, Dateline) when no Location is set.
    static Place CurrentPlace()
    {
        Place custom = CustomPlace();
        if (custom != null) return custom;
        TimeZoneInfo.ClearCachedData();  // otherwise a time zone change in Settings goes unseen until restart
        Place place;
        return Places.TryGetValue(TimeZoneInfo.Local.Id, out place) ? place : null;
    }

    // "latitude, longitude" in degrees, with a dot for decimals whatever the region's number format.
    // Ignored if it does not read as a place, and the menu then names the time zone's city instead.
    static Place CustomPlace()
    {
        string text = Registry.GetValue(AppKey, "Location", null) as string;
        if (text == null) return null;
        string[] parts = text.Split(',');
        System.Globalization.CultureInfo invariant = System.Globalization.CultureInfo.InvariantCulture;
        double lat, lon;
        if (parts.Length != 2
            || !double.TryParse(parts[0], System.Globalization.NumberStyles.Float, invariant, out lat)
            || !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, invariant, out lon)
            || !(Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180))  // written this way round so NaN fails too
            return null;
        return new Place(lat.ToString("0.##", invariant) + ", " + lon.ToString("0.##", invariant), lat, lon);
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

    // Known sunrises and sunsets, checked by install.cmd before it installs a new build.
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
        Place place = CurrentPlace();
        if (!SunScheduleOn() || place == null)
        {
            if (sunWasUp != null) SaveSunWasUp(null);  // so turning it back on applies the sun's theme at once
            return;
        }
        bool up = SunUp(DateTime.UtcNow, place.Lat, place.Lon);
        if (up == sunWasUp) return;
        SaveSunWasUp(up);
        if (up != IsLight() || up != AppsLight()) Apply(tray, up);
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
                path.AddString("", family, 0, big, new PointF(0, 0), StringFormat.GenericTypographic);
                // The rays reach the edge of the glyph's box, so the outline would run off the bitmap and cut their tips flat.
                // So: fit the glyph plus half the pen width, and a quarter pixel of air at tray size, centred in the bitmap.
                RectangleF bounds = path.GetBounds();
                float pad = pen.Width / 2 + big / (size * 4f);
                float scale = (big - 2 * pad) / Math.Max(bounds.Width, bounds.Height);
                using (Matrix fit = new Matrix())
                {
                    // Applied last to first: centre on the origin, scale, move to the bitmap's centre.
                    fit.Translate(big / 2f, big / 2f);
                    fit.Scale(scale, scale);
                    fit.Translate(-(bounds.X + bounds.Width / 2), -(bounds.Y + bounds.Height / 2));
                    path.Transform(fit);
                }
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

    // A Win32 menu cannot look like Windows 11's flyout menus, so this draws one. Sizes are logical pixels at 100%
    // scaling: at least 315 wide, rows 28 tall, 8 of padding above and below, text and check mark 20 in from the edges.
    class Flyout : Form
    {
        public readonly bool Light;
        int nextY, separatorY;
        public int Choice;
        public Color Tint { get; private set; }

        public Flyout(bool light)
        {
            Light = light;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AccessibleRole = AccessibleRole.MenuPopup;
            ForeColor = light ? Color.FromArgb(31, 31, 31) : Color.White;
            Width = Px(315);
            nextY = Px(8);
        }

        public int Px(float v) { return (int)Math.Round(v * SystemInformation.SmallIconSize.Width / 16f); }

        public void Add(int id, string text, bool isChecked = false, bool enabled = true)
        {
            Item item = new Item(this, id, text, isChecked);
            item.Enabled = enabled;
            Width = Math.Max(Width, item.NeededWidth());  // wider than 315 when a label needs it, such as a long city name
            item.SetBounds(0, nextY, Width, Px(28));
            Controls.Add(item);
            nextY += item.Height;
        }

        public void AddSeparator()
        {
            separatorY = nextY + Px(8);
            nextY = separatorY + Px(1) + Px(8);
        }

        // Centred on the pointer, kept 12 from the screen's edges, its bottom 12 above the taskbar.
        // Math.Min keeps it above the pointer when the taskbar auto-hides and the work area reaches the screen's bottom.
        // shortcut: centres on the pointer, the taskbar's menus centre on their button, so this can sit up to ~12 px off.
        public void ShowAt(Point p)
        {
            Height = nextY + Px(8);
            foreach (Control item in Controls) item.Width = Width;  // rows added before a wider one
            Rectangle area = Screen.FromPoint(p).WorkingArea;
            int x = Math.Max(area.Left + Px(12), Math.Min(p.X - Width / 2, area.Right - Px(12) - Width));
            Location = new Point(x, Math.Min(p.Y, area.Bottom) - Px(12) - Height);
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
            int dark = Light ? 0 : 1, round = 2 /* DWMWCP_ROUND */, border = -2 /* DWMWA_COLOR_NONE */;
            DwmSetWindowAttribute(Handle, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, 4);
            DwmSetWindowAttribute(Handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, 4);
            DwmSetWindowAttribute(Handle, 34 /* DWMWA_BORDER_COLOR */, ref border, 4);

            // Let Windows compose the transient acrylic behind the entire client area.
            int backdrop = 3; // DWMSBT_TRANSIENTWINDOW
            Margins all = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            if (DwmSetWindowAttribute(Handle, 38 /* DWMWA_SYSTEMBACKDROP_TYPE */, ref backdrop, 4) == 0
                && DwmExtendFrameIntoClientArea(Handle, ref all) == 0)
                Tint = Light ? Color.FromArgb(163, 252, 252, 252) : Color.FromArgb(230, 44, 44, 44);
            else
                Tint = Light ? Color.FromArgb(249, 249, 249) : Color.FromArgb(44, 44, 44);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Blit(e.Graphics, ClientSize, Tint, delegate(Graphics g)
            {
                if (separatorY == 0) return;
                using (Brush line = new SolidBrush(Light ? Color.FromArgb(34, Color.Black) : Color.FromArgb(60, Color.White)))
                    g.FillRectangle(line, 0, separatorY, Width, Px(1));
            });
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
    }

    class Item : Control
    {
        readonly Flyout menu;
        readonly int id;
        readonly bool isChecked;
        Bitmap label;

        public Item(Flyout menu, int id, string text, bool isChecked)
        {
            this.menu = menu; this.id = id; this.isChecked = isChecked;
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

        Media.FormattedText Format(string text, string font, float size, Media.Brush brush)
        {
            return new Media.FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture,
                System.Windows.FlowDirection.LeftToRight, new Media.Typeface(font),
                menu.Px(size), brush, null, Media.TextFormattingMode.Ideal, 1.0);
        }

        Media.FormattedText Label(Media.Brush brush) { return Format(Text, "Segoe UI Variable Text", 14, brush); }
        Media.FormattedText CheckMark(Media.Brush brush) { return Format("\uE73E", "Segoe Fluent Icons", 12, brush); }

        // The row width that fits the label: 20 of padding each side, and 16 between the text and the check mark's place.
        public int NeededWidth()
        {
            return (int)Math.Ceiling(Label(Media.Brushes.Black).WidthIncludingTrailingWhitespace + CheckMark(Media.Brushes.Black).Width)
                + menu.Px(20 + 16 + 20);
        }

        // WPF's ideal metrics preserve fractional glyph spacing. Cache the transparent
        // label so moving between rows only repaints the highlight behind it.
        Bitmap RenderLabel(Size size, Color ink)
        {
            var visual = new Media.DrawingVisual();
            Media.TextOptions.SetTextRenderingMode(visual, Media.TextRenderingMode.Grayscale);
            var brush = new Media.SolidColorBrush(Media.Color.FromRgb(ink.R, ink.G, ink.B));
            var text = Label(brush);
            using (var context = visual.RenderOpen())
            {
                context.DrawText(text, new System.Windows.Point(0, Math.Floor((size.Height - text.Height) / 2)));
                if (isChecked)
                {
                    var check = CheckMark(brush);
                    context.DrawText(check, new System.Windows.Point(size.Width - check.Width, (size.Height - check.Height) / 2));
                }
            }

            var target = new Media.Imaging.RenderTargetBitmap(size.Width, size.Height, 96, 96, Media.PixelFormats.Pbgra32);
            target.Render(visual);
            var bitmap = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            var data = bitmap.LockBits(new Rectangle(Point.Empty, size), System.Drawing.Imaging.ImageLockMode.WriteOnly, bitmap.PixelFormat);
            try { target.CopyPixels(System.Windows.Int32Rect.Empty, data.Scan0, data.Stride * size.Height, data.Stride); }
            finally { bitmap.UnlockBits(data); }
            return bitmap;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && label != null) label.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Blit(e.Graphics, ClientSize, menu.Tint, DrawRow);
        }

        void DrawRow(Graphics g)
        {
            if (Focused)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle row = new Rectangle(menu.Px(8), 0, Width - 2 * menu.Px(8), Height);
                using (GraphicsPath path = Rounded(row, menu.Px(4)))
                using (Brush hover = new SolidBrush(menu.Light ? Color.FromArgb(9, Color.Black) : Color.FromArgb(15, Color.White)))
                    g.FillPath(hover, path);
            }

            Color ink = Enabled ? menu.ForeColor : (menu.Light ? Color.DimGray : Color.DarkGray);
            Rectangle content = ClientRectangle;
            content.Inflate(-menu.Px(20), 0);
            if (label == null) label = RenderLabel(content.Size, ink);
            g.DrawImageUnscaled(label, content.Location);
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

    static bool StartsAtLogin()
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\" + RunKey, "ThemeToggle", null) == null) return false;
        // The first byte is odd when the item is turned off, and the value is missing until it is first changed there.
        byte[] approved = Registry.GetValue(@"HKEY_CURRENT_USER\" + StartupApprovedKey, "ThemeToggle", null) as byte[];
        return approved == null || approved.Length == 0 || (approved[0] & 1) == 0;
    }

    static void SetStartsAtLogin(bool on)
    {
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) run.SetValue("ThemeToggle", "\"" + Application.ExecutablePath + "\"");
            else run.DeleteValue("ThemeToggle", false);
        }
        // Otherwise an item turned off in Task Manager would stay off.
        using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(StartupApprovedKey, true))
            if (approved != null) approved.DeleteValue("ThemeToggle", false);
    }

    static void ShowMenu(NotifyIcon tray)
    {
        bool atLogin = StartsAtLogin();
        bool sun = SunScheduleOn();
        int choice;
        using (Flyout menu = new Flyout(IsLight()))
        {
            menu.Add(1, "Start at login", atLogin);
            // Names the place the sun is judged from, and is greyed out where there is none (UTC with no Location set).
            Place place = CurrentPlace();
            menu.Add(3, "Switch at sunrise and sunset" + (place != null ? " (" + place.Name + ")" : ""), sun, place != null);
            menu.AddSeparator();
            menu.Add(2, "Exit");
            menu.ShowAt(Cursor.Position);
            choice = menu.Choice;
        }

        if (choice == 1) SetStartsAtLogin(!atLogin);
        if (choice == 3)
        {
            Registry.SetValue(AppKey, "SunSchedule", sun ? 0 : 1, RegistryValueKind.DWord);
            CheckSun(tray);  // turning it on applies the current theme at once
        }
        if (choice == 2) Application.Exit();
    }

    static void ShowWhereIconIs(NotifyIcon tray, string title)
    {
        tray.ShowBalloonTip(5000, title,
            "Click the sun to switch between light and dark, or right-click it for options. "
            + "If it's not on the taskbar, it's under the ^ arrow.", ToolTipIcon.None);
    }

    static void ShowError(string message)
    {
        MessageBox.Show(message, "Theme Toggle", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    // Runs action on the UI thread each time another process sets the signal.
    static void OnSignal(EventWaitHandle signal, SynchronizationContext ui, Action action)
    {
        ThreadPool.RegisterWaitForSingleObject(signal, delegate { ui.Post(delegate { action(); }, null); }, null, Timeout.Infinite, false);
    }

    // The tray icon and the menu's check mark are glyphs from this font, which Windows 10 does not have.
    static bool HasIconFont()
    {
        try { new FontFamily("Segoe Fluent Icons").Dispose(); return true; }
        catch (ArgumentException) { return false; }
    }

    [STAThread]
    static void Main(string[] args)
    {
        // Errors are shown in plain words. Without these, an error in a click shows .NET's dialog with a stack trace,
        // and one anywhere else closes the app with no message at all.
        bool showingError = false;
        string lastError = null;
        Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
        {
            // One dialog at a time, and the same error is not shown twice in a row: a fault on the minute timer
            // would otherwise open another dialog every minute, stacked over the first.
            string message = e.Exception.Message;
            if (showingError || message == lastError) return;
            showingError = true;
            lastError = message;
            try { ShowError("Something went wrong, but Theme Toggle is still running.\n\n" + message); }
            finally { showingError = false; }
        };
        AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
        {
            Exception error = e.ExceptionObject as Exception;
            ShowError("Theme Toggle stopped because of an error.\n\n" + (error != null ? error.Message : "No details are available."));
        };

        SetProcessDPIAware();  // without this Windows reports the icon size as 16 at every display scale

        // Toggle once and exit with no icon: used to test the build from a command line.
        if (args.Length > 0 && args[0] == "--toggle") { Set(!IsLight()); Broadcast(); return; }
        // install.cmd reads these exit codes. 1 is left out because Windows gives it when it will not run the exe at all.
        if (args.Length > 0 && args[0] == "--selftest") Environment.Exit(!HasIconFont() ? 2 : !SelfTest() ? 3 : 0);

        if (!HasIconFont())
        {
            ShowError("Theme Toggle needs Windows 11.\n\nIts icons come from the Segoe Fluent Icons font, which this version of Windows does not have.");
            return;
        }

        bool first;
        using (new Mutex(true, "ThemeToggle.SingleInstance", out first))
        {
            if (!first)
            {
                // Started again, from the Start menu say: the running copy says where its icon is.
                EventWaitHandle running;
                if (EventWaitHandle.TryOpenExisting(ShowSignal, out running)) using (running) running.Set();
                return;
            }
            using (EventWaitHandle exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ExitSignal))
            using (EventWaitHandle showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal))
            using (NotifyIcon tray = new NotifyIcon())
            {
                SynchronizationContext ui = new WindowsFormsSynchronizationContext();
                OnSignal(exitSignal, ui, Application.Exit);
                OnSignal(showSignal, ui, delegate { ShowWhereIconIs(tray, "Theme Toggle is already running"); });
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
                sunWasUp = LoadSunWasUp();
                CheckSun(tray);
                // Keeps the icon right when the theme is changed from Settings.
                UserPreferenceChangedEventHandler onChange = delegate { Refresh(tray); };
                SystemEvents.UserPreferenceChanged += onChange;
                Refresh(tray);
                tray.Visible = true;
                // Once per install, because Windows 11 hides new tray icons. uninstall.cmd removes the value with the key.
                if (Registry.GetValue(AppKey, "Welcomed", null) == null)
                {
                    ShowWhereIconIs(tray, "Theme Toggle is running");
                    Registry.SetValue(AppKey, "Welcomed", 1, RegistryValueKind.DWord);
                }
                Application.Run();
                SystemEvents.UserPreferenceChanged -= onChange;
            }
        }
    }
}
