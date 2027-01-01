using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PlutoArena
{
    /// <summary>
    /// Starts Pluto's StarCraft with the Pluto Remastered bridge - the same
    /// steps as the bridge's scripts\start-pluto.ps1, done here without
    /// PowerShell (more robust, and a first step towards Wine/Proton):
    ///
    ///  1. check StarCraft, the Pluto release (pluto.dll + pluto\pluto_infer.exe
    ///     + pluto\pluto_weights.bin, by SHA-256) and the bridge files
    ///  2. runtime folder: archive the old logs, copy bin\pluto-scr.dll, write bridge.ini
    ///  3. start StarCraft.exe -launch with the bridge's environment variables
    ///  4. wait for its window, load the bridge with bin\scr-loader.exe
    ///  5. wait until bridge.log reports the hooks ("MH_OK")
    ///
    /// PlutoArena.ini: PowerShellStart=1 uses start-pluto.ps1 as before.
    /// </summary>
    internal static class PlutoStarter
    {
        /// <summary>StarCraft: Remastered 1.23.10.13515 (the version the bridge supports).</summary>
        public const string StarCraftSha256 = "32dbbdd001dd381cb1b3a719b7ad1fc918a9d4bc99661c675e00254efecca827";

        private sealed record Release(string Name, string Dll, string Infer, string Weights);

        // The three files of one release must be used together (as in start-pluto.ps1).
        private static readonly Release[] Releases =
        {
            new("cog2026-2578600",
                "7e360b643c8c0156c03fe0cad9972a3058138ccfe22f921c5b4e0cd0aaf0abef",
                "ad880d8be52a6ef03893fa20644b6627e04fcd55e030178c6d52486b82340f2b",
                "00b400eace6e4782202ebdcb3c30db76054aaa6a08c6a7dcb59575abc2d0a26e"),
            new("v2.0",
                "603fea2f77a4b652f29b832c2977cf5bc9d83bbcb927febd04499220020ce3bc",
                "3f2814a51034b9817b396e52b38d30341ede506a2baedc7cbc11cb6ebcece2cc",
                "c53a559b4910777dc0e1c561c0d89d243091f465d8e9fc0f5f72e56597067d86")
        };

        /// <summary>Starts Pluto's StarCraft and loads the bridge. Returns its process id.</summary>
        /// <param name="runtime">native\runtime-multiplayer or native\runtime-challenge</param>
        public static int Start(ArenaConfig config, string runtime, bool challenge,
                                int reactionMs, int apm, Action<string> log, CancellationToken ct)
        {
            string native = config.NativeFolder;
            string bin = Path.Combine(native, "bin");
            string starCraft = Path.GetFullPath(config.StarCraftExe);
            string pluto = Path.GetFullPath(config.ActivePlutoDll);

            // ---- 1. Files ---------------------------------------------------
            if (!File.Exists(starCraft))
                throw new ArenaException("StarCraft executable not found:\n" + starCraft);

            if (!File.Exists(pluto))
                throw new ArenaException("Pluto DLL not found:\n" + pluto);

            if (Sha256(starCraft) != StarCraftSha256)
                throw new ArenaException("Unsupported StarCraft version:\n" + starCraft +
                                         "\n\nThe Pluto bridge supports StarCraft: Remastered 1.23.10.13515 only.");

            string plutoHash = Sha256(pluto);
            Release? release = Releases.FirstOrDefault(r => r.Dll == plutoHash);

            if (release == null)
                throw new ArenaException("Unsupported or damaged file:\n" + pluto +
                                         "\n\nSupported: Pluto cog2026-2578600 or Pluto v2.0.");

            log($"START Pluto release {release.Name} (without PowerShell)");

            string model = Path.Combine(Path.GetDirectoryName(pluto)!, "pluto");
            CheckHash(Path.Combine(model, "pluto_infer.exe"), release.Infer);
            CheckHash(Path.Combine(model, "pluto_weights.bin"), release.Weights);

            string bridgeDll = Path.Combine(bin, "pluto-scr.dll");
            string loader = Path.Combine(bin, "scr-loader.exe");

            if (!File.Exists(bridgeDll) || !File.Exists(loader))
                throw new ArenaException("Pluto bridge files missing in:\n" + bin + "\n\n(pluto-scr.dll, scr-loader.exe)");

            if (Process.GetProcessesByName("StarCraft").Length > 0)
                throw new ArenaException("Exit the existing StarCraft process before starting Pluto.");

            ct.ThrowIfCancellationRequested();

            // ---- 2. Runtime folder ------------------------------------------
            Directory.CreateDirectory(runtime);
            ArchiveLogs(runtime);

            string runtimeDll = Path.Combine(runtime, "pluto-scr.dll");
            File.Copy(bridgeDll, runtimeDll, true);

            // UTF-16 with BOM, like Set-Content -Encoding Unicode. The bridge reads it
            // at injection (module, modes) and at every game start (reaction_ms, apm).
            File.WriteAllLines(Path.Combine(runtime, "bridge.ini"), new[]
            {
                "[pluto]",
                "module=" + pluto,
                "speed_ms=0",
                "multiplayer=1",
                "ladder=0",
                "challenge=" + (challenge ? "1" : "0"),
                // Team mode: Pluto may have allies (e.g. two Plutos in Top vs Bottom) - experimental
                "allies=" + (challenge ? "1" : "0"),
                "reaction_ms=" + reactionMs,
                "apm=" + apm
            }, Encoding.Unicode);

            // ---- 3. StarCraft -----------------------------------------------
            ProcessStartInfo psi = new ProcessStartInfo(starCraft, "-launch")
            {
                WorkingDirectory = Path.GetDirectoryName(starCraft)!,
                UseShellExecute = false // needed for the environment below
            };

            psi.Environment["BWRL_DRAW"] = "1";             // -DrawGraph
            psi.Environment["BWRL_STRADDLE"] = "1";         // network mode
            psi.Environment["BWRL_FRAME_BUDGET_MS"] = "10";
            psi.Environment["PLUTO_REACTION_MS"] = reactionMs.ToString();
            psi.Environment["PLUTO_APM"] = apm.ToString();

            log($"START StarCraft {starCraft}");
            Process game = Process.Start(psi) ?? throw new ArenaException("Could not start StarCraft:\n" + starCraft);

            try
            {
                // ---- 4. Window, then the bridge ------------------------------
                bool ready = false;

                for (int i = 0; i < 60 && !ready; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    game.Refresh();

                    if (game.HasExited)
                        throw new ArenaException("StarCraft exited before initialization.");

                    if (game.MainWindowHandle != IntPtr.Zero)
                    {
                        ShowWindowAsync(game.MainWindowHandle, 9); // SW_RESTORE
                        ready = true;
                    }
                    else
                    {
                        Thread.Sleep(500);
                    }
                }

                if (!ready)
                    throw new ArenaException($"StarCraft (process {game.Id}) did not create a window within 30 seconds.\n\n" +
                                             "Check whether Battle.net/StarCraft is blocked by Windows security.");

                RunLoader(loader, game.Id, runtimeDll, log, ct);

                // ---- 5. Bridge hooks installed? ------------------------------
                string bridgeLog = Path.Combine(runtime, "bridge.log");

                for (int i = 0; i < 30; i++)
                {
                    if (FileContains(bridgeLog, "\"result\":\"MH_OK\""))
                    {
                        log($"START bridge ready in StarCraft process {game.Id}");
                        return game.Id;
                    }

                    Thread.Sleep(200);
                }

                throw new ArenaException("Bridge initialization failed. Read:\n" + bridgeLog);
            }
            catch
            {
                // Only this launch's StarCraft is ours - never stop an unrelated game.
                try
                {
                    game.Refresh();

                    if (!game.HasExited)
                        game.Kill();
                }
                catch
                {
                }

                throw;
            }
        }

        private static void RunLoader(string loader, int pid, string dll, Action<string> log, CancellationToken ct)
        {
            ProcessStartInfo psi = new ProcessStartInfo(loader)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.ArgumentList.Add(pid.ToString());
            psi.ArgumentList.Add(dll);

            using Process p = Process.Start(psi) ?? throw new ArenaException("Could not start scr-loader.exe.");

            string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();

            if (!p.WaitForExit(30000))
            {
                try { p.Kill(); } catch { }
                throw new ArenaException("scr-loader.exe did not finish within 30 seconds.");
            }

            ct.ThrowIfCancellationRequested();

            if (output.Trim().Length > 0)
                log("START scr-loader: " + output.Trim().Replace(Environment.NewLine, " | "));

            if (p.ExitCode != 0)
                throw new ArenaException($"Bridge loading failed (scr-loader exit code {p.ExitCode}).\n\n{output.Trim()}");
        }

        /// <summary>Moves bridge.log / pluto.log / pluto_infer.log to logs\yyyyMMdd-HHmmss-fff.</summary>
        private static void ArchiveLogs(string runtime)
        {
            string[] previous = new[] { "bridge.log", "pluto.log", "pluto_infer.log" }
                .Select(n => Path.Combine(runtime, n))
                .Where(File.Exists)
                .ToArray();

            if (previous.Length == 0)
                return;

            string archive = Path.Combine(runtime, "logs", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(archive);

            foreach (string file in previous)
                File.Move(file, Path.Combine(archive, Path.GetFileName(file)), true);
        }

        private static void CheckHash(string path, string expected)
        {
            if (!File.Exists(path))
                throw new ArenaException("Missing file:\n" + path);

            if (Sha256(path) != expected)
                throw new ArenaException("Unsupported or damaged file:\n" + path +
                                         "\n\nThe three files of one Pluto release must be used together.");
        }

        public static string Sha256(string path)
        {
            using FileStream s = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
        }

        private static bool FileContains(string path, string text)
        {
            try
            {
                if (!File.Exists(path))
                    return false;

                using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using StreamReader reader = new StreamReader(fs);
                return reader.ReadToEnd().Contains(text, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);
    }
}
