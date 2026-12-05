# InkySharp

This is an **unofficial** .NET library for interacting with Pimoroni's eInk display devices. The library is largely ported from [Pimoroni's Python library](https://github.com/pimoroni/inky). Functionality is largely ported as I have needed it, but community contributions are always welcome.

The base driver package - `InkySharp.Driver` - is only for interacting with displays at a low level: detecting the hardware variant, mapping that to the appropriate driver, setting the border color, setting the color of individual pixels, and refreshing the display.

There is an optional `InkySharp.Driver.Extensions` package that ships alongside the driver. It provides higher-level functionality that is closer to what the Pimoroni library provides, such as taking an [ImageSharp](https://github.com/SixLabors/ImageSharp) image and pushing it to the Inky display, with color dithering automatically applied.

# Supported Devices

I am only porting over drivers as I need them. The following devices are supported:

- [Inky Impression 7.3" Spectra 6 (PIM773)](https://shop.pimoroni.com/en-us/products/inky-impression?variant=55186435244411)

# Usage

## Raspberry Pi setup

The driver talks to the display over I2C (to read the EEPROM that identifies the display) and SPI (to send image data). Both must be enabled:

```sh
sudo raspi-config nonint do_i2c 0
sudo raspi-config nonint do_spi 0
```

Like Pimoroni's driver, InkySharp drives the SPI chip-select line (GPIO8) itself, so the kernel's SPI driver must not claim it. Add this line to `/boot/firmware/config.txt`:

```text
dtoverlay=spi0-0cs
```

Reboot (`sudo reboot`) after making these changes.

## `InkySharp.Driver`

The driver will automatically detect the hardware display it is interfacing with and return an `InkySharp.Driver.DetectedDisplay`. Without pattern matching, the `DetectedDisplay` only exposes the base `IInkyDisplay` interface (via its `Display` property), which only contains basic display information and functionality shared among all devices, like the width, height, and flushing the buffer to the display. Hardware-specific functions, like display and border colors, are not on the base interface.

This type is an F# discriminated union type:

```fsharp
[<RequireQualifiedAccess>]
type DetectedDisplay =
    | Spectra6 of Spectra6Color IInkyDisplay
    member this.Display : IInkyDisplay =
        match this with
        | Spectra6 d -> d :> IInkyDisplay
    member this.Merge(onSpectra6: Func<Spectra6Color IInkyDisplay, 'a>) =
        match this with
        | Spectra6 d -> onSpectra6.Invoke(d)
    member this.Invoke(onSpectra6: Action<Spectra6Color IInkyDisplay>) =
        match this with
        | Spectra6 d -> onSpectra6.Invoke(d)
    member this.InvokeAsync(onSpectra6: Func<Spectra6Color IInkyDisplay, Task>) = backgroundTask {
          match this with
          | Spectra6 d -> do! onSpectra6.Invoke(d)
      }
    interface IDisposable with
        member this.Dispose() = this.Display.Dispose()
```

In native F# code, you can use familiar exhaustive pattern matching to identify and access the `IInkyDisplay<'Color>` interface, which carries the color palette and methods to set the color of a pixel and the border using strongly typed values. This grants compile-time safety when working with colors.

```fsharp
open System.Threading
open InkySharp.Driver
open InkySharp.Driver.Palette

let run (display: DetectedDisplay) =
    match display with
    | DetectedDisplay.Spectra6 d ->
        backgroundTask {
            printfn "This is a Spectra 6 display: %A" d

            d.SetPixel(0, 0, Spectra6Color.Yellow)
            printfn "0,0 was set to Yellow"

            do! d.Show(CancellationToken.None)
            printfn "Display was refreshed; all done!"
        }

[<EntryPoint>]
let main _ =
    let rotation = Some Rotation.R270 // for example, this might be read from a config file

    // `use` disposes the display (and its SPI/GPIO handles) when `main` returns
    use display =
        match rotation with
        | Some r ->
            { MirrorX = false; MirrorY = false; Rotation = r }
            |> Inky.detectWith
        | None -> Inky.detect ()

    (run display).Wait()
    0
```

The driver is identical for native C# code, but some additional helpers are available to reduce friction in the interoperability with F#. Here is the same example written in C# code:

```csharp
using InkySharp.Driver;
using static InkySharp.Driver.Palette;

Rotation? rotation = Rotation.R270; // for example, this might be read from a config file

using DetectedDisplay display = rotation == null
  ? Inky.Detect()
  : Inky.DetectWith(new DisplayOrientation(mirrorX: false, mirrorY: false, rotation: rotation));

// compile-time exhaustive matching, returning a value
var detectedDisplayType = display.Merge(
  onSpectra6: d => "Spectra 6");

static async Task PaintSpectra6Display(IInkyDisplay<Spectra6Color> d)
{
  Console.WriteLine($"This is a Spectra 6 display: {d}");

  d.SetPixel(0, 0, Spectra6Color.Yellow);
  Console.WriteLine("0,0 was set to Yellow");

  await d.Show(CancellationToken.None);
  Console.WriteLine("Display was refreshed; all done!");
}

// compile-time exhaustive matching, invoking a delegate with no return value
await display.InvokeAsync(
  onSpectra6: d => PaintSpectra6Display(d));
```

## `InkySharp.Driver.Extensions`

> [!WARNING]
> The `InkySharp.Driver.Extensions` package makes use of the extremely powerful [ImageSharp](https://github.com/SixLabors/ImageSharp) to provide image render functionality similar to Pimoroni's Python driver. The ImageSharp library uses a split license model; if you decide to use the extension package, ensure you are in compliance with ImageSharp's licensing terms.

The base driver is bare-bones; it provides a way to detect the hardware, find the display dimensions, declare its orientation, and set the color of individual pixels and the border. The `InkySharp.Driver.Extensions` package introduces helper methods to take a full-color image and apply it to the display, automatically converting (dithering) to the limited color set available on the Inky display.

For native F# code, the `InkySharp.Driver.Extensions.ImageRendering` module contains `apply` and `applyToDisplay` functions to easily take a `SixLabors.ImageSharp.Image<Rgba32>`, dither the image to the display's available colors, and apply each pixel color to the display.

```fsharp
module InkySharp.Driver.Extensions.ImageRendering

val apply: options: InkySharp.Driver.Extensions.ImageRendering.RenderOptions ->
           display: 'Color InkySharp.Driver.IInkyDisplay ->
           image: SixLabors.ImageSharp.PixelFormats.Rgba32 SixLabors.ImageSharp.Image -> unit

val applyToDisplay: options: InkySharp.Driver.Extensions.ImageRendering.RenderOptions ->
                    display: InkySharp.Driver.DetectedDisplay ->
                    image: SixLabors.ImageSharp.PixelFormats.Rgba32 SixLabors.ImageSharp.Image -> unit
```

For C# code, native extension methods are available under the `InkySharp.Driver.Extensions` namespace for the `InkySharp.Driver.DetectedDisplay` and `InkySharp.Driver.IInkyDisplay<TColor>` types.

```csharp
public static class ImageSharpDisplayExtensions
{
  // uses RenderOptions.Default
  public static void SetImage(
    this InkySharp.Driver.DetectedDisplay display,
    SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32> image);

  public static void SetImage(
    this InkySharp.Driver.DetectedDisplay display,
    SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32> image,
    InkySharp.Driver.Extensions.ImageRendering.RenderOptions options);

  // uses RenderOptions.Default
  public static void SetImage<TColor>(
    this InkySharp.Driver.IInkyDisplay<TColor> display,
    SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32> image);

  public static void SetImage<TColor>(
    this InkySharp.Driver.IInkyDisplay<TColor> display,
    SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32> image,
    InkySharp.Driver.Extensions.ImageRendering.RenderOptions options);
}
```

This is an example F# application that loads an image from disk, resizes it, sets the desired saturation, applies the image (which performs the dithering down to the display colors), and pushes the result to the display:

```fsharp
open System.Threading
open SixLabors.ImageSharp
open SixLabors.ImageSharp.PixelFormats
open SixLabors.ImageSharp.Processing
open InkySharp.Driver
open InkySharp.Driver.Extensions.ImageRendering

[<EntryPoint>]
let main _ =
    use detectedDisplay = Inky.detect ()

    // the image must match the display's dimensions (after any rotation), so resize it first
    use image = Image.Load<Rgba32>("photo.jpg")
    image.Mutate(fun ctx -> ctx.Resize(detectedDisplay.Display.Width, detectedDisplay.Display.Height) |> ignore)

    // optionally tweak the defaults (Floyd-Steinberg dithering, 0.5 saturation)
    let options = { RenderOptions.Default with Saturation = Palette.Saturation.Create 0.8 }

    image |> applyToDisplay options detectedDisplay
    detectedDisplay.Display.Show(CancellationToken.None).Wait()
    0
```

Here is the same application in C#, using the extension methods:

```csharp
using InkySharp.Driver;
using InkySharp.Driver.Extensions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using static InkySharp.Driver.Extensions.ImageRendering;

using var detectedDisplay = Inky.Detect();

// the image must match the display's dimensions (after any rotation), so resize it first
using var image = Image.Load<Rgba32>("photo.jpg");
image.Mutate(ctx => ctx.Resize(detectedDisplay.Display.Width, detectedDisplay.Display.Height));

// optionally tweak the defaults (Floyd-Steinberg dithering, 0.5 saturation)
var options = new RenderOptions(RenderOptions.Default.Dither, Palette.Saturation.Create(0.8));

detectedDisplay.SetImage(image, options);
await detectedDisplay.Display.Show(CancellationToken.None);
```

# License

Copyright (C) 2024-2026 Kyle Ratti

InkySharp is licensed under the [GNU Affero General Public License v3.0 only](LICENSE) (`AGPL-3.0-only`). The full license text is included in the repository and in each NuGet package.

## Third-party notices

### Pimoroni Inky

Portions of InkySharp are ported from [Pimoroni's Inky Python library](https://github.com/pimoroni/inky), which is licensed under the MIT License:

```text
MIT License

Copyright (c) 2018 Pimoroni Ltd.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### SixLabors ImageSharp

The `InkySharp.Driver.Extensions` package depends on [SixLabors.ImageSharp](https://github.com/SixLabors/ImageSharp), which is distributed under the [Six Labors Split License](https://github.com/SixLabors/ImageSharp/blob/main/LICENSE). InkySharp uses ImageSharp under the terms of the **Apache License, Version 2.0**, as granted by the Split License to software licensed under an open source license. ImageSharp is not bundled with InkySharp; it is installed as a separate NuGet package along with its own license.
