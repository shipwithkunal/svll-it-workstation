using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace SVLL_IT_Workstation;

public class MeshCommandResult
{
    public string CommandId { get; set; } = string.Empty;
    public string Stdout { get; set; } = string.Empty;
    public string Stderr { get; set; } = string.Empty;
    public int ExitCode { get; set; }
}

public static class MeshCommandExecutor
{
    public static async Task<MeshCommandResult> ExecuteAsync(string commandId, string command, string shell = "powershell", int timeoutSeconds = 30)
    {
        var result = new MeshCommandResult { CommandId = commandId };

        string fileName = shell.ToLower() == "cmd" ? "cmd.exe" : "powershell.exe";
        string args = shell.ToLower() == "cmd"
            ? $"/c {command}"
            : $"-NoProfile -ExecutionPolicy Bypass -Command \"{command.Replace("\"", "`\"")}\"";

        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        try
        {
            using var process = new Process { StartInfo = startInfo };
            process.Start();

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            var delayTask = Task.Delay(timeoutSeconds * 1000);
            var completedTask = await Task.WhenAny(Task.WhenAll(stdoutTask, stderrTask), delayTask);

            if (completedTask == delayTask)
            {
                try { process.Kill(true); } catch { }
                result.Stderr = $"[TIMEOUT] Command timed out after {timeoutSeconds} seconds.";
                result.ExitCode = -1;
                return result;
            }

            await process.WaitForExitAsync();
            result.Stdout = await stdoutTask;
            result.Stderr = await stderrTask;
            result.ExitCode = process.ExitCode;
        }
        catch (Exception ex)
        {
            result.Stderr = $"[EXECUTION ERROR] {ex.Message}";
            result.ExitCode = -1;
        }

        return result;
    }
}
