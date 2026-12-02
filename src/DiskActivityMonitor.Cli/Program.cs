// Disk Activity Monitor command-line interface (dam).
// Thin client over the shared SQLite database and config that the collector service writes
// and the tray app reads. Provides status, stats, trends, alerts, snoozes and config control.
return CliProgramEntry.RunLocalized(
	Environment.GetEnvironmentVariable("DAM_LANGUAGE"),
	() => CliProgramEntry.Run(args, CliProgramEntry.EntryPointTryAcquire));

internal static class CliProgramEntry
{
	internal delegate bool TryAcquireDelegate(string name, out DiskActivityMonitor.Core.SingleInstanceGuard? guard);
	internal static TryAcquireDelegate EntryPointTryAcquire = DiskActivityMonitor.Core.SingleInstanceGuard.TryAcquire;

	/// <summary>
	/// Runs <paramref name="run"/> in the user's language: <paramref name="overrideCode"/> (DAM_LANGUAGE)
	/// when it names a supported language, else the language chosen in the dashboard, else Windows'.
	/// Non-English output switches the console to UTF-8 for the run so every script displays.
	/// </summary>
	internal static int RunLocalized(string? overrideCode, Func<int> run, Func<string?>? readSavedLanguage = null)
	{
		var language = DiskActivityMonitor.Core.Localization.AppLanguages.Default;
		try
		{
			string? preference = DiskActivityMonitor.Core.Localization.AppLanguages.Find(overrideCode)?.Code
				?? (readSavedLanguage ?? ReadSavedLanguage)();
			language = DiskActivityMonitor.Core.Localization.AppLanguages.Resolve(preference, System.Globalization.CultureInfo.CurrentUICulture);
			DiskActivityMonitor.Core.Localization.AppLanguages.ApplyToProcess(language);
		}
		catch
		{
			// An unreadable settings file leaves the CLI in the Windows display language.
		}

		if (language.Code == DiskActivityMonitor.Core.Localization.AppLanguages.Default.Code)
			return run();

		System.Text.Encoding? original = null;
		try { original = Console.OutputEncoding; Console.OutputEncoding = System.Text.Encoding.UTF8; }
		catch { original = null; }
		try
		{
			return run();
		}
		finally
		{
			if (original is not null)
				try { Console.OutputEncoding = original; } catch { }
		}
	}

	private static string? ReadSavedLanguage()
		=> File.Exists(DiskActivityMonitor.Core.Configuration.UserSettingsStore.DefaultPath)
			? new DiskActivityMonitor.Core.Configuration.UserSettingsStore().Current.Language
			: null;

	internal static int Run(
		string[] args,
		TryAcquireDelegate tryAcquire,
		Func<string[], int>? runCli = null,
		Action<string>? writeErrorLine = null)
	{
		runCli ??= DiskActivityMonitor.Cli.CliRunner.Run;
		writeErrorLine ??= Console.Error.WriteLine;

		if (!tryAcquire(
				DiskActivityMonitor.Core.SingleInstanceGuard.CliMutexName,
				out var instanceGuard))
		{
			writeErrorLine(DiskActivityMonitor.Cli.Localization.CliText.T("Cli_AnotherCommandRunning"));
			return 2;
		}

		using (instanceGuard)
			return runCli(args);
	}
}
