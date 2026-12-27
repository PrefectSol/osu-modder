using System;
using System.Diagnostics;

namespace OsuModder.Launcher
{
    internal sealed class WindowsNetBarrierLauncher
    {
        private const string OutboundRuleName = "osu-modder-net-barrier-out";
        private const string InboundRuleName = "osu-modder-net-barrier-in";

        private readonly WindowsConfig _config;

        public WindowsNetBarrierLauncher(WindowsConfig config)
        {
            _config = config;
        }

        public int Run()
        {
            RemoveFirewallRules();

            if (!ApplyFirewallRules())
            {
                RemoveFirewallRules();
                throw new InvalidOperationException(
                    "Failed to apply Windows Firewall net-barrier rules. Run osu-modder as Administrator.");
            }

            EventHandler processExitHandler = (_, _) => RemoveFirewallRules();
            AppDomain.CurrentDomain.ProcessExit += processExitHandler;
            try
            {
                Console.WriteLine("[osu-modder] net-barrier active (Windows Firewall block + -devserver localhost)");
                Console.WriteLine($"[osu-modder] osu! path: {_config.OsuExecutable}");
                Console.WriteLine($"[osu-modder] injector: {_config.InjectorExecutable}");

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = _config.InjectorExecutable,
                    WorkingDirectory = _config.OsuDirectory,
                    UseShellExecute = false
                };

                psi.Environment["OSUMODDER_NET_BARRIER"] = "1";
                psi.Environment["OSUMODDER_OSU_EXE"] = _config.OsuExecutable;
                psi.Environment["OSUMODDER_DEVSERVER"] = "localhost";

                using Process process = Process.Start(psi)
                    ?? throw new InvalidOperationException("Failed to start injector process.");

                ConsoleCancelEventHandler cancelHandler = (_, e) =>
                {
                    e.Cancel = true;
                    try
                    {
                        if (!process.HasExited)
                        {
                            process.Kill(entireProcessTree: true);
                        }
                    }
                    catch
                    {
                    }
                };

                Console.CancelKeyPress += cancelHandler;
                try
                {
                    process.WaitForExit();
                    return process.ExitCode;
                }
                finally
                {
                    Console.CancelKeyPress -= cancelHandler;
                }
            }
            finally
            {
                AppDomain.CurrentDomain.ProcessExit -= processExitHandler;
                RemoveFirewallRules();
            }
        }

        private bool ApplyFirewallRules()
        {
            bool outOk = RunNetsh(
                "advfirewall", "firewall", "add", "rule",
                $"name={OutboundRuleName}",
                "dir=out",
                "action=block",
                $"program={_config.OsuExecutable}",
                "enable=yes",
                "profile=any");

            if (!outOk)
            {
                return false;
            }

            return RunNetsh(
                "advfirewall", "firewall", "add", "rule",
                $"name={InboundRuleName}",
                "dir=in",
                "action=block",
                $"program={_config.OsuExecutable}",
                "enable=yes",
                "profile=any");
        }

        private static void RemoveFirewallRules()
        {
            RunNetsh("advfirewall", "firewall", "delete", "rule", $"name={OutboundRuleName}");
            RunNetsh("advfirewall", "firewall", "delete", "rule", $"name={InboundRuleName}");
        }

        private static bool RunNetsh(params string[] args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "netsh.exe",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                foreach (string arg in args)
                {
                    psi.ArgumentList.Add(arg);
                }

                using Process? p = Process.Start(psi);
                if (p == null)
                {
                    return false;
                }

                p.WaitForExit(10000);
                return p.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
