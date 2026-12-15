# Platform support, deployment, and packaging

[Documentation index](README.md)

## Supported versus verified

| Target | Implementation/dependencies | Runtime evidence in this workspace |
| --- | --- | --- |
| Windows x64 | Desktop loop, windows, input, GPU/raster renderer, ownership/dialogs | Local headless suite, visible multi-window smoke, native window-control and handle checks |
| Windows x86/ARM64 | Managed AnyCPU plus dependency-provided native assets | Not executed locally |
| Linux x64/ARM/ARM64 | Desktop code and native assets, SDL backend dependent | CI configured; not observed executing here |
| macOS x64/ARM64 | Desktop code and native assets | CI configured; not observed executing here |
| Android (arm64, x64) | SDLActivity host, OpenGL ES, touch, Back key, lifecycle, safe areas; sample app | CI builds the APK and checks its native libraries; not yet run on a device or emulator |
| iOS (device, simulator) | SDL_RunApp host, OpenGL ES, touch, lifecycle, safe areas; sample app | CI builds the simulator app and checks it embeds SDL3.framework; not yet run on a device or simulator |

AnyCPU does not imply support for every possible CPU/OS combination. Available native assets, .NET runtimes, and SDL backends bound deployment coverage. [SDL binding package platform matrix](https://github.com/ppy/SDL3-CS/blob/master/README_nuget.md) describes its binaries; it is not proof that this framework has passed runtime tests on each target.

## Dependencies

The library targets net10.0 and pins:

| Package | Version | Purpose |
| --- | --- | --- |
| SkiaSharp | 4.153.1 | Managed GPU/raster drawing and platform native references |
| SkiaSharp.NativeAssets.Linux | 4.153.1 | Fontconfig-enabled Linux renderer |
| Topten.RichTextKit | 0.6.173 | Paragraph shaping, bidi, wrapping, fallback, and caret geometry (Apache-2.0) |
| HarfBuzzSharp | 14.2.1.301 | Explicit OpenType shaping and variable-font segments |
| AngleSharp | 1.10.3 | HTML text parsing without resource loaders/scripts (MIT) |
| Svg.Skia | 5.2.3 | Static SVG renderer, document/model dependencies, internal Skia integration (MIT) |
| StbImageSharp | 2.30.16 | Portable additional raster codecs (Unlicense OR MIT) |
| ppy.SDL3-CS | 2026.1002.1 | SDL3 family package/native assets |

Swealium's public API does not require using backend types. Package references remain transitive so runtime assets can resolve. Replacing native binaries independently can break ABI/version assumptions.

RichTextKit brings SkiaSharp.HarfBuzz 4.153.1 and HarfBuzzSharp.NativeAssets.Linux 14.2.1.301 transitively. Publish for a concrete RID and include the corresponding native assets. Third-party terms remain applicable: [RichTextKit](https://github.com/toptensoftware/RichTextKit), [AngleSharp](https://github.com/AngleSharp/AngleSharp), [SkiaSharp](https://github.com/mono/SkiaSharp), and [SDL](https://github.com/libsdl-org/SDL). Fonts are supplied by the deployment environment; no fonts are bundled by Swealium.

Linux requires a graphical display backend and its dependencies. System default text needs fontconfig and installed fonts. Headless tests use SDL_VIDEO_DRIVER=dummy and SDL_RENDER_DRIVER=software; this does not validate compositor behavior, focus activation, real message-box presentation, or every window-manager control.

## Consumer publishing

Publish the application, not the library, for a concrete runtime identifier on a suitable SDK environment:

```sh
dotnet publish samples/Swealium.Sample -c Release -r win-x64 --self-contained false
```

Substitute a supported RID and deployment model. A successful cross-publish is not a runtime smoke test. Verify native files and fonts on the actual target machine. Trimming and NativeAOT have not been established as supported release configurations; test them before relying on them.

Mobile apps need the Android or iOS workload, the platform SDKs, signing for devices, and an app manifest or Info.plist. The [mobile guide](mobile.md) covers the entry points, lifecycle, safe areas and current limitations; the samples under `samples/Swealium.Android` and `samples/Swealium.iOS` are ready-made starting points.

## Package the library

```sh
dotnet pack src/Swealium -c Release -o artifacts
```

The package ID is Swealium and current version is 0.10.0. The package declares Apache-2.0, publisher/repository metadata, XML documentation, and transitive runtime dependencies. The matching .snupkg supplies portable debug symbols and Source Link metadata. README, LICENSE, the documentation tree and the RenderSurface C header (`native/include/swealium_render_surface.h`) are included in the archive; sample/test fonts are excluded.

Published GitHub releases run the [NuGet release workflow](releasing.md). The release tag must match the project version. Tests on Windows/Linux/macOS and a separate NuGet-only consumer must succeed before publication. Users install a single Swealium PackageReference; its dependencies resolve transitively, including the packaged native binaries for supported RIDs. OS graphics drivers, display services and fonts remain platform prerequisites.

## Validation

CI builds the solution, runs the executable integration harness and a headless multi-window sample, checks generated documentation/signatures/links/SVGs, then packs. Native system prompts are intentionally not opened unattended. Manual/desktop checks remain necessary for native UI presentation and window-manager behavior.

Read [maintenance](maintenance.md) for regeneration commands and [troubleshooting](troubleshooting.md) for deployment failures.


GPU rendering uses SDL OpenGL/OpenGL ES and automatic raster fallback. Windows native GPU checks passed locally; other platform GPU paths remain unverified. See [rendering support boundaries](rendering.md).
