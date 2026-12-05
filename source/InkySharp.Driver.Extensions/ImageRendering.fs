module InkySharp.Driver.Extensions.ImageRendering

open System
open InkySharp.Driver
open InkySharp.Driver.Palette
open SixLabors.ImageSharp
open SixLabors.ImageSharp.PixelFormats
open SixLabors.ImageSharp.Processing
open SixLabors.ImageSharp.Processing.Processors.Dithering
open SixLabors.ImageSharp.Processing.Processors.Quantization

type Dithering = { DitherType: IDither; DitherScale: float }

type RenderOptions =
    { Dither: Dithering option
      Saturation: Saturation }
    static member Default =
        { Dither = Some { DitherType = KnownDitherings.FloydSteinberg; DitherScale = 1.0 }
          Saturation = Saturation.Default }

let apply (options: RenderOptions) (display: 'Color IInkyDisplay) (image: Rgba32 Image) =
    if image.Width <> display.Width || image.Height <> display.Height then
        invalidArg (nameof image) $"Image must be {display.Width}x{display.Height}"

    let blended = display.Palette |> atSaturation options.Saturation
    let colors = blended |> Array.map (fun struct (color, _) -> color)
    let paletteRgb = blended |> Array.map (fun struct (_, c) -> Color.FromPixel(Rgba32(c.R, c.G, c.B)))

    let quantizer =
        let dither, ditherScale =
            match options.Dither with
            | Some { DitherType = d; DitherScale = ds } -> d, float32 ds
            | None -> null, QuantizerConstants.MaxDitherScale

        let quantOpts =
            QuantizerOptions(
                Dither = dither,
                DitherScale = ditherScale,
                // the default (Coarse) may return approximate matches
                // exact matches PIL's nearest-color behaviur in Pimoroni's driver and is cheap with a palette this small
                ColorMatchingMode = ColorMatchingMode.Exact)
        PaletteQuantizer(ReadOnlyMemory paletteRgb, quantOpts)

    use frameQuantizer = quantizer.CreatePixelSpecificQuantizer<Rgba32>(Configuration.Default)
    use indexed = frameQuantizer.BuildPaletteAndQuantizeFrame(image.Frames.RootFrame, image.Bounds)

    for y in 0 .. indexed.Height - 1 do
        let row = indexed.DangerousGetRowSpan y // ReadOnlySpan<byte>: palette indices
        for x in 0 .. row.Length - 1 do
            display.SetPixel(x, y, colors[int row[x]])

let applyToDisplay options (display: DetectedDisplay) image =
    let doRender =
        match display with
        | DetectedDisplay.Spectra6 d -> apply options d

    image |> doRender
