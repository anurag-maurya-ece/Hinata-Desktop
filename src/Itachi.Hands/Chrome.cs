using System.Diagnostics;
using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using Itachi.Core.Guardian;

namespace Itachi.Hands;

public sealed partial class HandsService
{
    static string? ChromePath() => new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }
        .Select(folder => Path.Combine(Environment.GetFolderPath(folder), @"Google\Chrome\Application\chrome.exe"))
        .FirstOrDefault(File.Exists);

    static async Task<Outcome> OpenChrome(CancellationToken c)
    {
        var path = ChromePath();
        if (path == null) return new(false, "Google Chrome is not installed in a standard location.");
        Win32Window? Find() => Desk.All().FirstOrDefault(w => string.Equals(w.Path, path, StringComparison.OrdinalIgnoreCase));
        if (Find() == null)
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = false })?.Dispose();
        for (int i = 0; i < 60; i++)
        {
            if (Find() is { } w)
            {
                Guard(w.Handle);
                return await Desk.Focus(w.Handle, c) ? new(true, "Chrome is in front.", true)
                    : new(false, "Windows did not switch to Chrome.");
            }
            await Task.Delay(200, c);
        }
        return new(false, "Chrome window did not appear.");
    }

    static string? ChromeValue(IUIAutomationElement? e) =>
        (e?.GetCurrentPattern(UIA_PatternIds.UIA_ValuePatternId) as IUIAutomationValuePattern)?.CurrentValue;

    static Uri? BrowserAddress(nint h)
    {
        var root = Uia.Auto.ElementFromHandle(h);
        var edit = Uia.Auto.CreatePropertyCondition(UIA_PropertyIds.UIA_ControlTypePropertyId, UIA_ControlTypeIds.UIA_EditControlTypeId);
        var address = ChromeValue(root.FindFirst(TreeScope.TreeScope_Descendants, edit));
        if (string.IsNullOrEmpty(address)) return null;
        if (!address.Contains("://")) address = "https://" + address;
        return Uri.TryCreate(address, UriKind.Absolute, out var u) ? u : null;
    }

    static bool ResultsAddress(nint h, string query)
    {
        return BrowserAddress(h) is { Scheme: "https" } u &&
            u.Host is "www.youtube.com" or "youtube.com" && u.AbsolutePath == "/results" &&
            System.Web.HttpUtility.ParseQueryString(u.Query)["search_query"] == query;
    }

    public async Task<Outcome> SearchChrome(string query, CancellationToken c)
    {
        var path = ChromePath();
        if (!InputArmed || path == null || Desk.Front() is not { } w ||
            !string.Equals(w.Path, path, StringComparison.OrdinalIgnoreCase)) return new(false, "Chrome lost focus before search.");
        Guard(w.Handle);
        c.ThrowIfCancellationRequested();
        var url = "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(query);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = false, ArgumentList = { url } })?.Dispose();
        var timer = Stopwatch.StartNew();
        bool address = false;
        while (timer.Elapsed.TotalSeconds < 25)
        {
            await Task.Delay(400, c);
            if (Desk.Front() is not { } f || !string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase))
                return new(false, "Chrome lost focus. Search results unverified.");
            if (!f.Title.Contains("YouTube", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                if (!ResultsAddress(f.Handle, query)) continue;
                address = true;
                var view = await Look(f.Handle, c);
                var count = view.Things.Count(t => t.Kind == "link" && !t.Frame && t.Element != null &&
                    Uri.TryCreate(ChromeValue(t.Element), UriKind.Absolute, out var link) && link.Host == "www.youtube.com" &&
                    (link.AbsolutePath == "/watch" || link.AbsolutePath.StartsWith("/shorts/")));
                if (count > 0 && Desk.Front()?.Handle == f.Handle && ResultsAddress(f.Handle, query))
                    return new(true, $"Chrome shows YouTube results for {query} ({count} video links).", true, new { query, count });
            }
            catch (COMException) { /* Chrome replaces the accessibility tree during navigation. */ }
        }
        return new(false, address ? "Search URL verified, but no video links confirmed." : "Could not verify the YouTube search address.");
    }
}
