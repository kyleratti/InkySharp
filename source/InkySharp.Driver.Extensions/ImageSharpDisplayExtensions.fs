namespace InkySharp.Driver.Extensions

open System.Runtime.CompilerServices
open InkySharp.Driver
open InkySharp.Driver.Extensions.ImageRendering
open SixLabors.ImageSharp
open SixLabors.ImageSharp.PixelFormats

// Overloads instead of F#'s `?options`: C# sees `?options` as a required FSharpOption parameter,
// and [<Optional; DefaultParameterValue(null)>] isn't possible because RenderOptions is a non-nullable record.
type ImageSharpDisplayExtensions () =
    [<Extension>]
    static member SetImage(display: DetectedDisplay, image: Rgba32 Image, options: RenderOptions) =
        image |> applyToDisplay options display

    [<Extension>]
    static member SetImage(display: DetectedDisplay, image: Rgba32 Image) =
        image |> applyToDisplay RenderOptions.Default display

    [<Extension>]
    static member SetImage(display: 'Color IInkyDisplay, image: Rgba32 Image, options: RenderOptions) =
        image |> apply options display

    [<Extension>]
    static member SetImage(display: 'Color IInkyDisplay, image: Rgba32 Image) =
        image |> apply RenderOptions.Default display
