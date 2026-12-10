using System.Runtime.InteropServices;
using System.Text;
using Swealium;
using Swealium.Graphics;
using Swealium.UI;

/// <summary>
/// RenderSurface in all four modes: DrawingContext into a RenderTexture, native OpenGL (or CPU pixels) into the same,
/// CPU pixel buffers written from a worker thread, GPU transfer with dirty rectangles, and a shared GPU texture.
/// Run with --render-surface-demo; add --smoke-test to verify and exit.
/// </summary>
internal static unsafe class RenderSurfaceDemo
{
    internal static void Run(bool smokeTest)
    {
        using var stop = new CancellationTokenSource();
        Task? producer = null;
        RenderTexture? survivor = null; bool verifiedGpu = false;
        SwealiumApplication.Run(new() { Title = "Swealium - RenderSurface", Width = 980, Height = 680 }, window =>
        {
            var muted = new TextStyle { Foreground = new(185, 210, 235), FontSize = 13 };
            var page = new Container { Padding = new(24), Gap = 14, Background = new(20, 27, 40) };
            page.Children.Add(new Text { Content = "RenderSurface", Style = new() { FontSize = 27, Foreground = Color.White } });
            string backend = window.IsHardwareAccelerated ? "OpenGL (GPU)" : "software" + (window.HardwareAccelerationFallbackReason is { } why ? $" — {why}" : "");
            page.Children.Add(new Text { Content = $"Window backend: {backend}. Each panel uses a different way of producing pixels.", Style = muted });
            var statuses = new List<(RenderSurface Surface, Text Label)>();
            Container Row() { var row = new Container { Layout = LayoutMode.Horizontal, Gap = 14, Weight = 1 }; page.Children.Add(row); return row; }
            RenderSurface Card(Container row, string title, RenderSurface surface)
            {
                var card = new Container { Padding = new(12), Gap = 6, Weight = 1, Radii = new(12), Background = new(32, 43, 62) };
                card.Children.Add(new Text { Content = title, Style = new() { FontSize = 15, FontWeight = 600, Foreground = Color.White } });
                surface.Weight = 1; surface.WidthSizing = SizingMode.Fill; surface.Radii = new(8); surface.Background = new(12, 16, 24);
                card.Children.Add(surface);
                var label = new Text { Style = muted }; card.Children.Add(label);
                statuses.Add((surface, label)); row.Children.Add(card);
                return surface;
            }
            var top = Row(); var bottom = Row();

            // 1. DrawingContext into a RenderTexture, every frame.
            var drawn = Card(top, "DrawingContext → RenderTexture", new RenderSurface { UpdateMode = RenderSurfaceUpdateMode.Continuous });
            drawn.Render += e =>
            {
                var d = e.Drawing; float w = e.PixelWidth, h = e.PixelHeight, t = (float)e.Time.TotalSeconds;
                d.FillRectangle(new(0, 0, w, h), new Color(18, 28, 48));
                for (int i = 0; i < 6; i++)
                {
                    float angle = t * (0.6f + i * 0.15f) + i, radius = Math.Min(w, h) * (0.12f + i * 0.05f), size = Math.Min(w, h) * 0.08f;
                    var center = new Point(w / 2 + MathF.Cos(angle) * radius, h / 2 + MathF.Sin(angle) * radius);
                    d.FillEllipse(new(center.X - size / 2, center.Y - size / 2, size, size), new Color((byte)(80 + i * 30), (byte)(160 - i * 10), 255));
                }
                d.DrawText($"{e.PixelWidth}×{e.PixelHeight} px", new Point(10 * e.PixelScale, 22 * e.PixelScale), Color.White, 14 * e.PixelScale);
            };

            // 2. Native rendering into the same kind of texture: raw OpenGL on GPU windows, raw pixels otherwise.
            ulong nativeTexture = 0; int nativeWidth = 0, nativeHeight = 0; bool usedGl = false;
            var native = Card(top, "Native code → RenderTexture", new RenderSurface { UpdateMode = RenderSurfaceUpdateMode.Continuous, DepthStencil = true });
            native.Render += e =>
            {
                using var access = e.BeginNativeRendering();
                var frame = access.Frame; float t = (float)e.Time.TotalSeconds;
                if (frame.Backend == GraphicsBackend.OpenGL)
                {
                    usedGl = true; nativeTexture = frame.Texture; nativeWidth = frame.Width; nativeHeight = frame.Height;
                    var gl = Gl.For(frame);
                    gl.ClearColor(0.1f, 0.12f, 0.2f, 1); gl.Clear(0x4000);
                    gl.Enable(0x0C11); // Scissored bands, the simplest raw GL drawing there is.
                    for (int i = 0; i < 8; i++)
                    {
                        float phase = t * 2 + i * 0.6f;
                        gl.Scissor(i * frame.Width / 8, 0, frame.Width / 8 - 2, (int)(frame.Height * (0.35f + 0.3f * MathF.Sin(phase))));
                        gl.ClearColor(0.3f + 0.08f * i, 0.5f + 0.3f * MathF.Sin(phase), 0.9f, 1); gl.Clear(0x4000);
                    }
                    gl.Disable(0x0C11);
                }
                else
                {
                    for (int y = 0; y < frame.Height; y++)
                    {
                        var row = new Span<uint>((byte*)frame.Pixels + y * frame.Stride, frame.Width);
                        for (int x = 0; x < frame.Width; x++)
                        {
                            byte r = (byte)(128 + 127 * MathF.Sin(x * 0.05f + t * 2)), g = (byte)(128 + 127 * MathF.Sin(y * 0.07f + t)), b = 200;
                            row[x] = 0xFF000000u | (uint)(b << 16) | (uint)(g << 8) | r;
                        }
                    }
                }
            };

            // 3. CPU pixel buffers written on a worker thread; Mailbox keeps the producer from ever blocking.
            var cpu = Card(top, "Worker thread → CpuPixels", new RenderSurface { Mode = RenderSurfaceMode.CpuPixels, RenderScale = 0.5f, PresentMode = PixelPresentMode.Mailbox });
            producer = Task.Run(() =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (!stop.IsCancellationRequested)
                {
                    if (cpu.TryLockPixels(TimeSpan.FromMilliseconds(50), out var buffer))
                    {
                        using (buffer)
                        {
                            float t = (float)clock.Elapsed.TotalSeconds;
                            for (int y = 0; y < buffer.Height; y++)
                            {
                                var row = MemoryMarshal.Cast<byte, uint>(buffer.Pixels.Slice(y * buffer.Stride, buffer.Width * 4));
                                for (int x = 0; x < buffer.Width; x++)
                                {
                                    float v = MathF.Sin(x * 0.06f + t) + MathF.Sin(y * 0.08f - t * 1.3f) + MathF.Sin((x + y) * 0.04f + t * 0.7f);
                                    byte c = (byte)(128 + 42 * v);
                                    row[x] = 0xFF000000u | (uint)(255 - c) << 16 | (uint)c << 8 | (byte)(c / 2);
                                }
                            }
                        }
                    }
                    Thread.Sleep(15);
                }
            });

            // 4. GPU transfer at a fixed low resolution: only the moving square's old and new areas are uploaded.
            var transfer = Card(bottom, "GpuTransfer, dirty rectangles", new RenderSurface
            {
                Mode = RenderSurfaceMode.GpuTransfer, PixelWidth = 96, PixelHeight = 54, PresentMode = PixelPresentMode.Immediate,
                Interpolation = BitmapInterpolation.Nearest, Stretch = ImageStretch.Uniform, UpdateMode = RenderSurfaceUpdateMode.Continuous,
            });
            PixelRect previous = default;
            transfer.Render += e =>
            {
                var buffer = e.Pixels!; var pixels = MemoryMarshal.Cast<byte, uint>(buffer.Pixels);
                if (buffer.BufferAge == 0) { pixels.Fill(0xFF302018); buffer.MarkAllDirty(); }
                else Fill(pixels, buffer.Stride / 4, previous, 0xFF302018);
                float t = (float)e.Time.TotalSeconds;
                var square = new PixelRect((int)((buffer.Width - 8) * (0.5f + 0.5f * MathF.Sin(t * 1.7f))), (int)((buffer.Height - 8) * (0.5f + 0.5f * MathF.Cos(t * 1.1f))), 8, 8);
                Fill(pixels, buffer.Stride / 4, square, 0xFF40C8FF);
                buffer.AddDirtyRect(previous.Union(square)); previous = square;
            };

            // 5. A shared GPU texture: on GPU windows this samples panel 2's GL texture with no copy.
            var shared = Card(bottom, "SharedTexture (zero copy)", new RenderSurface { Mode = RenderSurfaceMode.SharedTexture });
            ulong sharedHandle = 0;
            shared.Render += e =>
            {
                if (e.Texture is null) return; // Showing the shared texture; nothing to draw.
                e.Drawing.FillRectangle(new(0, 0, e.PixelWidth, e.PixelHeight), new Color(60, 30, 30));
                e.Drawing.DrawText("Shared GPU textures need a GPU window", new Point(10 * e.PixelScale, 24 * e.PixelScale), Color.White, 13 * e.PixelScale);
            };
            if (!window.IsHardwareAccelerated) shared.SetSharedTexture(GpuTextureDescriptor.OpenGL(1, 1, 1)); // Shows the fallback path.

            var stretch = new Button { Text = "Panel 4 stretch: Uniform", WidthSizing = SizingMode.Content };
            stretch.Click += () =>
            {
                transfer.Stretch = transfer.Stretch switch { ImageStretch.Uniform => ImageStretch.Fill, ImageStretch.Fill => ImageStretch.None, _ => ImageStretch.Uniform };
                stretch.Text = $"Panel 4 stretch: {transfer.Stretch}";
            };
            var close = new Button { Text = "Close demo", WidthSizing = SizingMode.Content }; close.Click += window.RequestClose;
            var buttons = new Container { Layout = LayoutMode.Horizontal, Gap = 10, HeightSizing = SizingMode.Content };
            buttons.Children.Add(stretch); buttons.Children.Add(close); page.Children.Add(buttons);
            window.Content = page;

            int frames = 0;
            window.Paint += (_, _) =>
            {
                frames++;
                if (nativeTexture != 0 && nativeTexture != sharedHandle)
                {
                    sharedHandle = nativeTexture;
                    shared.SetSharedTexture(GpuTextureDescriptor.OpenGL((uint)nativeTexture, nativeWidth, nativeHeight));
                }
                foreach (var (surface, label) in statuses)
                    label.Content = $"{surface.EffectiveMode} · {surface.Status} · {surface.PixelWidth}×{surface.PixelHeight}" + (surface.StatusMessage is { } m ? $"\n{m}" : "");
                if (!smokeTest || frames < 40) return;
                if (survivor is not null) { if (frames >= 43) window.RequestClose(); return; }
                bool gpu = window.IsHardwareAccelerated;
                void Expect(bool ok, string what) { if (!ok) throw new InvalidOperationException($"RenderSurface demo: {what} ({(gpu ? "GPU" : "software")})."); }
                Expect(drawn.Status == RenderSurfaceStatus.Ready && drawn.FrameNumber > 10, "drawn surface renders continuously");
                Expect(native.Status == RenderSurfaceStatus.Ready && usedGl == gpu, "native rendering uses the window's backend");
                Expect(cpu.Status == RenderSurfaceStatus.Ready, "worker-thread pixels are shown");
                Expect(transfer.Status == (gpu ? RenderSurfaceStatus.Ready : RenderSurfaceStatus.Fallback), "GPU transfer status matches the backend");
                Expect(shared.Status == (gpu ? RenderSurfaceStatus.Ready : RenderSurfaceStatus.Fallback) && shared.EffectiveMode == (gpu ? RenderSurfaceMode.SharedTexture : RenderSurfaceMode.RenderTexture), "shared texture presents or falls back");
                Expect(drawn.Texture!.IsGpuResident == gpu, "render textures live where the window renders");
                // Orientation: managed drawing at y=0 is the top row; native GL's y=0 is the bottom row.
                var probe = drawn.Texture!;
                probe.Draw(d => { d.FillRectangle(new(0, 0, probe.Width, probe.Height), new Color(0, 0, 0)); d.FillRectangle(new(0, 0, probe.Width, 1), new Color(255, 0, 0)); });
                var rows = probe.CopyPixels(); int last = (probe.Height - 1) * probe.Width * 4;
                Expect(rows[0] > 200 && rows[1] < 40 && rows[last] < 40, "drawing is upright in the texture");
                if (gpu)
                {
                    var bands = native.Texture!.CopyPixels(); int bottom = (native.Texture.Height - 1) * native.Texture.Width * 4;
                    Expect(bands[2] < 90 && bands[bottom + 2] > 180, "native GL content keeps GL's bottom-up convention");
                }
                // Hand panel 1 a texture we keep, so it must survive the window closing (moved back to CPU memory).
                survivor = new RenderTexture(32, 32); drawn.Texture = survivor; verifiedGpu = gpu;
            };
            window.Closed += () =>
            {
                stop.Cancel();
                foreach (var (surface, _) in statuses) surface.Dispose();
            };
        });
        stop.Cancel();
        producer?.Wait(TimeSpan.FromSeconds(2));
        if (smokeTest)
        {
            var kept = survivor ?? throw new InvalidOperationException("RenderSurface demo: the smoke test did not finish.");
            var pixels = kept.CopyPixels();
            if (kept.IsGpuResident || kept.Version < 2 || pixels[3] != 255)
                throw new InvalidOperationException("RenderSurface demo: a texture lost its pixels when its window closed.");
            kept.Dispose();
            Console.WriteLine($"RenderSurface demo verified on the {(verifiedGpu ? "OpenGL" : "software")} path.");
        }
    }

    private static void Fill(Span<uint> pixels, int pitch, PixelRect area, uint color)
    {
        for (int y = area.Y; y < area.Y + area.Height; y++) pixels.Slice(y * pitch + area.X, area.Width).Fill(color);
    }

    /// <summary>The handful of GL calls the demo makes, loaded through the frame's GetProcAddress like any native renderer would.</summary>
    private sealed class Gl
    {
        private static Gl? cached; private static nint cachedContext;
        internal delegate* unmanaged<float, float, float, float, void> ClearColor;
        internal delegate* unmanaged<uint, void> Clear, Enable, Disable;
        internal delegate* unmanaged<int, int, int, int, void> Scissor;
        internal static Gl For(NativeRenderFrame frame)
        {
            if (cached is not null && cachedContext == frame.Device) return cached;
            var getProc = (delegate* unmanaged<byte*, nint>)frame.GetProcAddress;
            nint Load(string name) { var bytes = Encoding.ASCII.GetBytes(name + "\0"); fixed (byte* p = bytes) return getProc(p); }
            cachedContext = frame.Device;
            return cached = new Gl
            {
                ClearColor = (delegate* unmanaged<float, float, float, float, void>)Load("glClearColor"), Clear = (delegate* unmanaged<uint, void>)Load("glClear"),
                Enable = (delegate* unmanaged<uint, void>)Load("glEnable"), Disable = (delegate* unmanaged<uint, void>)Load("glDisable"),
                Scissor = (delegate* unmanaged<int, int, int, int, void>)Load("glScissor"),
            };
        }
    }
}
