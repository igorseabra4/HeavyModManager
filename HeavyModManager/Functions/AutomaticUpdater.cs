using HeavyModManager.Forms;
using System.Diagnostics;

namespace HeavyModManager.Functions
{
    public enum UpdateResult
    {
        Updated,
        UserDeclined,
        NoUpdateAvailable,
        Throttled,
        Error
    }

    /// <summary>
    /// Class for updating the mod manager application.
    /// </summary>
    public static class AutomaticUpdater
    {
        private static string? pendingReleasePath;

        public static bool ShouldCheckForUpdates(DateTimeOffset? lastCheck, DateTimeOffset now, bool throttle)
        {
            return !throttle || !lastCheck.HasValue || lastCheck.Value > now ||
                now - lastCheck.Value >= TimeSpan.FromHours(21);
        }

        /// <summary>
        /// Attempts to update the mod manager application via the external updater process.
        /// </summary>
        public static async Task<UpdateResult> Update(string startupPath, DateTimeOffset? lastUpdateCheckUtc, bool throttle = false)
        {
            if (!ShouldCheckForUpdates(lastUpdateCheckUtc, DateTimeOffset.UtcNow, throttle))
                return UpdateResult.Throttled;

            try
            {
                string updaterPath = Path.Combine(startupPath, "Updater.exe");
                if (!File.Exists(updaterPath))
                    throw new FileNotFoundException("Updater.exe not found.", updaterPath);

                string releasePath = Path.Combine(Path.GetTempPath(), $"HeavyModManager_release_{Guid.NewGuid():N}.json");
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = updaterPath,
                        WorkingDirectory = startupPath,
                        UseShellExecute = false,
                    }
                };
                process.StartInfo.ArgumentList.Add("--check");
                process.StartInfo.ArgumentList.Add(releasePath);

                if (!process.Start())
                    throw new InvalidOperationException("Could not start updater process.");

                await process.WaitForExitAsync();

                if (process.ExitCode == 0)
                {
                    if (!File.Exists(releasePath))
                        throw new InvalidDataException("The updater did not save the selected release.");
                    pendingReleasePath = releasePath;
                }

                UpdateResult result = process.ExitCode switch
                {
                    0 => UpdateResult.Updated,
                    1 => UpdateResult.NoUpdateAvailable,
                    2 => UpdateResult.UserDeclined,
                    _ => UpdateResult.Error,
                };
                return result;
            }
            catch (Exception ex)
            {
                string messageText = GlobalResources.errorCheckingForUpdates + " " + ex.Message;

                MessageBox.Show(
                    messageText,
                    GlobalResources.errorCheckingForUpdatesTitle,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                return UpdateResult.Error;
            }
        }

        public static void CloseForUpdate(Form form, string startupPath)
        {
            string releasePath = pendingReleasePath ?? throw new InvalidOperationException("No update has been selected.");
            pendingReleasePath = null;
            FormClosedEventHandler onClosed = (_, _) =>
            {
                try
                {
                    var start = new ProcessStartInfo(Path.Combine(startupPath, "Updater.exe"))
                    {
                        WorkingDirectory = startupPath,
                        UseShellExecute = false,
                    };
                    start.ArgumentList.Add("--apply");
                    start.ArgumentList.Add(Application.ExecutablePath);
                    start.ArgumentList.Add(releasePath);
                    start.ArgumentList.Add(Environment.ProcessId.ToString());
                    using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the update installer.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(GlobalResources.errorCheckingForUpdates + " " + ex.Message,
                        GlobalResources.errorCheckingForUpdatesTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            form.FormClosed += onClosed;
            form.Close();
            if (!form.IsDisposed)
            {
                form.FormClosed -= onClosed;
                File.Delete(releasePath);
            }
        }
    }
}
