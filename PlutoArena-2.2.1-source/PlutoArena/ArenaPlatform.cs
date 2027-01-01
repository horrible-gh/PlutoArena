using System;
using System.Runtime.InteropServices;

namespace PlutoArena
{
    /// <summary>
    /// Where Pluto Arena runs: real Windows, or Wine/Proton on Linux/macOS.
    /// Wine's ntdll.dll exports wine_get_version, which Windows does not have.
    /// </summary>
    internal static class ArenaPlatform
    {
        private static bool checkedWine;
        private static string? wineVersion;

        /// <summary>Wine version ("9.0", ...) or null on Windows.</summary>
        public static string? WineVersion
        {
            get
            {
                if (checkedWine)
                    return wineVersion;

                checkedWine = true;

                try
                {
                    IntPtr ntdll = GetModuleHandle("ntdll.dll");

                    if (ntdll != IntPtr.Zero)
                    {
                        IntPtr proc = GetProcAddress(ntdll, "wine_get_version");

                        if (proc != IntPtr.Zero)
                        {
                            var getVersion = Marshal.GetDelegateForFunctionPointer<WineGetVersion>(proc);
                            wineVersion = Marshal.PtrToStringAnsi(getVersion()) ?? "?";
                        }
                    }
                }
                catch
                {
                    wineVersion = null;
                }

                return wineVersion;
            }
        }

        public static bool IsWine => WineVersion != null;

        public static string Describe() =>
            IsWine ? $"Wine {WineVersion}" : $"Windows {Environment.OSVersion.Version}";

        /// <summary>
        /// Should the StarCraft screen be read (Windows text recognition)?
        /// PlutoArena.ini ScreenReading: auto (default: on, off under Wine), on, off.
        /// Off = manual mode: Pluto Arena starts Pluto with the bridge, you click
        /// through the StarCraft menus yourself, and the result comes from the
        /// bridge. That is the path towards Linux, and can be tested on Windows.
        /// </summary>
        public static bool UseScreenReading(string setting) => (setting ?? "auto").Trim().ToLowerInvariant() switch
        {
            "off" or "0" or "no" or "false" => false,
            "on" or "1" or "yes" or "true" => true,
            _ => !IsWine
        };

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr WineGetVersion();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);
    }
}
