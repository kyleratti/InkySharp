module InkySharp.Driver.Palette

open System

[<RequireQualifiedAccess>] [<Struct>] type BlackWhite = Black | White
[<RequireQualifiedAccess>] [<Struct>] type RedColor = Black | White | Red
[<RequireQualifiedAccess>] [<Struct>] type YellowColor = Black | White | Yellow
[<RequireQualifiedAccess>] [<Struct>] type RedYellowColor = Black | White | Red | Yellow
[<RequireQualifiedAccess>] [<Struct>] type Spectra6Color = Black | White | Red | Yellow | Blue | Green
[<RequireQualifiedAccess>] [<Struct>] type SevenColor = Black | White | Red | Yellow | Blue | Green | Orange

[<Struct>] type Rgb = { R: byte; G: byte; B: byte }

type PaletteEntry<'Color> =
    { Color: 'Color
      Desaturated: Rgb
      Saturated: Rgb }

type Palette<'Color> =
    { Entries: 'Color PaletteEntry array }

/// A color entry.
/// <param name="color"></color>
/// <param name="desaturated">The true color in the original display, before any saturation has been applied.</param>
/// <param name="saturated">How the desaturated color truly appears on the display once rendered.</param>
let private entry (color: 'Color) (desaturated: byte * byte * byte) (saturated: byte * byte * byte) =
    let desatR, desatG, desatB = desaturated
    let satR, satG, satB = saturated

    { Color = color; Desaturated = { R = desatR; G = desatG; B = desatB }
      Saturated = { R = satR; G = satG; B = satB } }

let spectra6 : Spectra6Color Palette =
    { Entries = [|
        entry Spectra6Color.Black  (0uy, 0uy, 0uy)       (0uy, 0uy, 0uy)
        entry Spectra6Color.White  (255uy, 255uy, 255uy) (161uy, 164uy, 165uy)
        entry Spectra6Color.Yellow (255uy, 255uy, 0uy)   (208uy, 190uy, 71uy)
        entry Spectra6Color.Red    (255uy, 0uy, 0uy)     (156uy, 72uy, 75uy)
        entry Spectra6Color.Blue   (0uy, 0uy, 255uy)     (61uy, 59uy, 94uy)
        entry Spectra6Color.Green  (0uy, 255uy, 0uy)     (58uy, 91uy, 70uy) |] }

let private lerp (s: float) (a: byte) (b: byte) =
    Math.Truncate(float a * s + float b * (1.0 - s))
    |> byte

[<Struct>]
type Saturation =
    private { Value: float }
    static member Create(v: float) = { Value = Math.Clamp(v, 0.0, 1.0) }
    static member Full = { Value = 1.0 }
    static member None = { Value = 0.0 }
    static member Default = { Value = 0.5 }
    member s.Amount = s.Value

let atSaturation (s: Saturation) (palette: 'Color Palette) : struct ('Color * Rgb) array =
    let s = s.Amount
    let blendColor (saturated: byte) (desaturated: byte) =
        lerp s saturated desaturated

    palette.Entries
    |> Array.map (fun { Color = color; Saturated = saturated; Desaturated = desaturated } ->
        let rgbValue : Rgb =
            { R = blendColor saturated.R desaturated.R
              G = blendColor saturated.G desaturated.G
              B = blendColor saturated.B desaturated.B }
        struct (color, rgbValue))
