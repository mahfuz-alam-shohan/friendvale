using System.Diagnostics;

namespace Friendvale.GameCheck;

/// <summary>The real Worker, run on this computer by wrangler. No Cloudflare account and nothing online.</summary>
sealed class LocalServer
{
    public readonly int Port;
    readonly string folder;
    readonly string storage = Directory.CreateTempSubdirectory("friendvale-").FullName;
    Process process;

    public LocalServer(string folder, int port)
    {
        this.folder = folder;
        Port = port;
    }

    public async Task Start()
    {
        var info = new ProcessStartInfo("setsid") // a process group of its own, so that all of it can be stopped
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in new[] { "node", "node_modules/wrangler/bin/wrangler.js", "dev", "--port", $"{Port}", "--ip", "127.0.0.1", "--persist-to", storage, "--log-level", "error" })
        {
            info.ArgumentList.Add(arg);
        }
        info.Environment["CI"] = "1";
        info.Environment["WRANGLER_SEND_METRICS"] = "false";
        process = Process.Start(info)!;
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Console.Error.WriteLine($"server: {e.Data}"); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
        for (int i = 0; i < 300; i++)
        {
            try
            {
                if (await http.GetStringAsync($"http://127.0.0.1:{Port}/health") == "ok") return;
            }
            catch (Exception)
            {
                // not yet
            }
            await Task.Delay(100);
        }
        throw new Exception("The server didn't start");
    }

    /// <summary>A full stop without a goodbye, like a crash.</summary>
    public void Stop()
    {
        Process.Start("kill", $"-9 -- -{process.Id}")!.WaitForExit();
        process.WaitForExit();
    }

    /// <summary>Processor seconds and memory of the part that runs the Worker.</summary>
    public (double seconds, double megabytes) Work()
    {
        double seconds = 0, megabytes = 0;
        foreach (var p in Process.GetProcessesByName("workerd"))
        {
            string stat = File.ReadAllText($"/proc/{p.Id}/stat");
            if (stat[(stat.LastIndexOf(')') + 2)..].Split(' ')[2] != $"{process.Id}") continue; // another server's
            seconds += p.TotalProcessorTime.TotalSeconds;
            megabytes += p.WorkingSet64 / 1e6;
        }
        return (seconds, megabytes);
    }

    public void Delete()
    {
        Directory.Delete(storage, true);
    }
}
