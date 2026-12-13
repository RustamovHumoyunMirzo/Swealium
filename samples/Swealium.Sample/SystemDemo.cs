using Swealium;
using Swealium.Graphics;
using Swealium.Platform;
using Swealium.UI;

/// <summary>
/// What the OS tells the app: device, displays, theme, fonts, power, languages and folders, plus the live screen
/// pointer, and the native file dialogs, message box, notifications and tray icon. Run with --system-demo; add
/// --smoke-test to verify and exit (the smoke test opens no native dialogs, notifications or tray icons).
/// </summary>
internal static class SystemDemo
{
    private static readonly Color Ink = new(30, 36, 48);
    private static readonly TextStyle Muted = new() { Foreground = new(80, 88, 104), FontSize = 13 };
    private static readonly TextStyle Heading = new() { Foreground = Ink, FontSize = 13, FontWeight = 700 };

    internal sealed class Parts
    {
        public required Widget Root;
        public required Text Pointer, Status, Info;
        public required Action Refresh;
    }

    private static Button Command(string text, Action action)
    {
        var button = new Button { Text = text, Padding = new(12, 7), FontSize = 13, WidthSizing = SizingMode.Content };
        button.Click += action;
        return button;
    }

    internal static Parts Build(SwealiumWindow window)
    {
        var status = new Text { Content = "Native services ready.", Style = Muted };
        void Say(string text) => status.Content = text;
        var pointer = new Text { Content = "", Style = Muted with { FontFamily = SystemFonts.MonospaceFamily } };
        var info = new Text { Content = "", Style = Muted with { LineHeight = 1.35f } };
        TrayIcon? tray = null;

        void Refresh()
        {
            var lines = new List<string>
            {
                "DEVICE",
                $"  {SystemInfo.Platform} · {SystemInfo.OSDescription} · {SystemInfo.ProcessArchitecture} · {SystemInfo.DeviceKind}",
                $"  {SystemInfo.ProcessorCount} logical cores · {SystemInfo.SystemMemory / (1024 * 1024 * 1024.0):0.#} GB RAM · SDL {SystemInfo.NativeLibraryVersion}",
                $"  Power: {Describe(SystemInfo.GetPowerStatus())}",
                $"  Languages: {string.Join(", ", SystemInfo.PreferredLanguages)}",
                "",
                "APPEARANCE",
                $"  Theme {SystemAppearance.Theme} · accent {SystemAppearance.AccentColor?.ToHex() ?? "n/a"} · high contrast {SystemAppearance.IsHighContrast} · animations {SystemAppearance.AreAnimationsEnabled} · caret cycle {SystemAppearance.CaretBlinkInterval.TotalMilliseconds:0} ms",
                $"  UI font {SystemFonts.DefaultFamily} {SystemFonts.DefaultSize:0.#} px (weight {SystemFonts.DefaultWeight}) · monospace {SystemFonts.MonospaceFamily} · {SystemFonts.Families.Count} families installed",
                "",
                "DISPLAYS",
            };
            foreach (var d in Display.All)
                lines.Add($"  {(d.IsPrimary ? "★" : "·")} {(d.Name.Length > 0 ? d.Name : "Display " + d.Id)}: {d.Bounds.Width}×{d.Bounds.Height} at ({d.Bounds.X}, {d.Bounds.Y}), work area {d.WorkArea.Width}×{d.WorkArea.Height}, {d.PixelWidth}×{d.PixelHeight} px, {d.ContentScale:0.##}×, {d.RefreshRate:0.#} Hz, {d.Orientation}");
            lines.Add($"  This window is on: {window.Display?.Name ?? "unknown"}");
            lines.Add("");
            lines.Add("FOLDERS");
            foreach (var folder in new[] { SystemFolder.Home, SystemFolder.Documents, SystemFolder.Downloads, SystemFolder.Pictures })
                lines.Add($"  {folder}: {SystemInfo.GetFolder(folder) ?? "none"}");
            lines.Add($"  App: {SystemInfo.AppDirectory}");
            info.Content = string.Join('\n', lines);
        }
        static string Describe(PowerStatus p) =>
            p.State + (p.BatteryPercent is { } percent ? $", {percent}%" : "") + (p.TimeRemaining is { } left ? $", {left:h\\:mm} left" : "");

        var commands = new WrapContainer { Gap = 8, WidthSizing = SizingMode.Fill };
        commands.Children.Add(Command("Open file…", async () =>
        {
            var path = await FileDialog.OpenFileAsync(new() { Title = "Open an image", Filters = [new("Images", "png", "jpg", "jpeg", "svg"), FileDialogFilter.All] }, window);
            Say(path is null ? "Open cancelled." : $"Opened {path}");
        }));
        commands.Children.Add(Command("Open files…", async () =>
        {
            var paths = await FileDialog.OpenFilesAsync(owner: window);
            Say(paths.Count == 0 ? "Cancelled." : $"{paths.Count} file(s): {string.Join(", ", paths.Select(Path.GetFileName))}");
        }));
        commands.Children.Add(Command("Save as…", async () =>
        {
            var path = await FileDialog.SaveFileAsync(new() { Title = "Save notes", Filters = [new("Text", "txt"), new("Markdown", "md")], AcceptLabel = "Save" }, window);
            Say(path is null ? "Save cancelled." : $"Would save to {path}");
        }));
        commands.Children.Add(Command("Choose folder…", async () =>
        {
            var path = await FileDialog.OpenFolderAsync(new() { InitialLocation = SystemInfo.GetFolder(SystemFolder.Documents) }, window);
            Say(path is null ? "Cancelled." : $"Folder: {path}");
        }));
        commands.Children.Add(Command("Message box", () => Say($"Answer: {MessageBox.Confirm("Swealium", "Do you like native dialogs?", window)}")));
        commands.Children.Add(Command("Notify", () =>
            Say(SystemNotifications.Show("Swealium", "Hello from the system demo.") ? "Notification sent." : "Notifications are not available here.")));
        commands.Children.Add(Command("Tray icon", () =>
        {
            if (tray is not null) { tray.Dispose(); tray = null; Say("Tray icon removed."); return; }
            try
            {
                using var icon = new Bitmap(32, 32);
                icon.Draw(c => { c.FillRectangle(new(2, 2, 28, 28), new(52, 89, 160), 7); c.FillRectangle(new(9, 9, 14, 14), Color.White, 3); });
                tray = new TrayIcon("Swealium system demo", icon);
                var muted = new TrayMenuItem("Mute") { IsCheckable = true };
                muted.Click += () => Say(muted.IsChecked ? "Muted from the tray." : "Unmuted from the tray.");
                var more = new TrayMenuItem("More");
                more.Items.Add(new TrayMenuItem("Notify", () => SystemNotifications.Show("Swealium", "Sent from the tray menu.")));
                more.Items.Add(new TrayMenuItem("Disabled") { IsEnabled = false });
                tray.Items.Add(new TrayMenuItem("Show window", () => { window.Restore(); window.Activate(); }));
                tray.Items.Add(muted);
                tray.Items.Add(more);
                tray.Items.Add(TrayMenuItem.Separator());
                tray.Items.Add(new TrayMenuItem("Remove tray icon", () => { tray?.Dispose(); tray = null; Say("Tray icon removed."); }));
                tray.Click += () => Say("Tray icon clicked.");
                Say("Tray icon added: click it, or right-click for its menu.");
            }
            catch (PlatformNotSupportedException error) { Say(error.Message); }
        }));
        commands.Children.Add(Command("Center pointer", () =>
        {
            var b = window.ScreenBounds;
            Say(SystemInput.MovePointer(new(b.X + b.Width / 2, b.Y + b.Height / 2)) ? "Pointer moved." : "The OS does not allow moving the pointer.");
        }));
        commands.Children.Add(Command("Open website", () => Say(SystemInfo.OpenUrl("https://github.com/RustamovHumoyunMirzo/Swealium") ? "Opened in the browser." : "Could not open the link.")));

        SystemAppearance.Changed += () => { Refresh(); Say($"System theme changed: {SystemAppearance.Theme}."); };
        Display.DisplaysChanged += Refresh;
        SystemInfo.LocaleChanged += Refresh;

        var body = new Container { Padding = new(24), Gap = 14, WidthSizing = SizingMode.Fill };
        body.Children.Add(new Text { Content = "Native platform services", Style = SystemFonts.DefaultTextStyle(Ink) with { FontSize = 26, FontWeight = 600 } });
        body.Children.Add(commands);
        body.Children.Add(status);
        body.Children.Add(new Text { Content = "SCREEN POINTER", Style = Heading });
        body.Children.Add(pointer);
        body.Children.Add(info);
        var scroll = new ScrollContainer { WidthSizing = SizingMode.Fill, HeightSizing = SizingMode.Fill, Background = new(245, 247, 250) };
        scroll.Children.Add(body);
        Refresh();
        return new Parts { Root = scroll, Pointer = pointer, Status = status, Info = info, Refresh = Refresh };
    }

    internal static void Run(bool smokeTest)
    {
        SwealiumApplication.Run(new() { Title = "Swealium - native platform services", Width = 1100, Height = 760 }, window =>
        {
            var parts = Build(window);
            window.Content = parts.Root;
            int frames = 0;
            window.Paint += (_, _) =>
            {
                frames++;
                var p = SystemInput.PointerPosition;
                parts.Pointer.Content = $"({p.X:0}, {p.Y:0}) on screen · buttons {SystemInput.PointerButtons} · modifiers {SystemInput.Modifiers} · display {Display.FromPoint(p)?.Name ?? "?"}";
                if (!smokeTest) return;
                if (frames == 3)
                {
                    if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) throw new InvalidOperationException("No pointer position.");
                    if (Display.All.Count == 0 || Display.Primary is null) throw new InvalidOperationException("No displays.");
                    if (SystemFonts.Families.Count == 0 || SystemFonts.DefaultFamily.Length == 0) throw new InvalidOperationException("No system fonts.");
                    if (!parts.Info.Content.Contains("DISPLAYS")) throw new InvalidOperationException("The info panel is empty.");
                    Console.WriteLine(parts.Info.Content);
                    Console.WriteLine("System demo verified.");
                    window.RequestClose();
                }
            };
        });
    }
}
