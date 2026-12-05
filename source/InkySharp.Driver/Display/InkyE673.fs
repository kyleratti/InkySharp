// Based on: inky_e673.py
namespace InkySharp.Driver.Display

open System
open InkySharp.Driver
open InkySharp.Driver.Palette

module private Command =
    let [<Literal>] PWR = 0x01uy
    let [<Literal>] PSR = 0x00uy
    let [<Literal>] BTST1 = 0x05uy
    let [<Literal>] BTST2 = 0x06uy
    let [<Literal>] BTST3 = 0x08uy
    let [<Literal>] POFS = 0x03uy
    let [<Literal>] TCON = 0x60uy
    let [<Literal>] PLL = 0x30uy
    let [<Literal>] CDI = 0x50uy
    let [<Literal>] TRES = 0x61uy
    let [<Literal>] PWS = 0xE3uy
    let [<Literal>] VDCS = 0x82uy
    let [<Literal>] DTM1 = 0x10uy
    let [<Literal>] PON = 0x04uy
    let [<Literal>] DRF = 0x12uy
    let [<Literal>] POF = 0x02uy

/// The rate at which the display should perform a refresh.
/// Faster speeds reduce color saturation, especially blue and green.
[<RequireQualifiedAccess>]
type private RefreshSpeed =
    | Normal
    | Medium
    | Fast

type E673Driver private (panelBus: IPanelBus, refreshSpeed: RefreshSpeed, orientation: DisplayOrientation) =
    let width, height = 800, 480
    let logicalW, logicalH = orientation.Rotation |> Orientation.logicalSize (width, height)
    let buffer = Array2D.create logicalH logicalW Spectra6Color.White

    let mutable borderColor = Spectra6Color.White

    let encode = function
        | Spectra6Color.Black -> 0uy
        | Spectra6Color.White -> 1uy
        | Spectra6Color.Yellow -> 2uy
        | Spectra6Color.Red -> 3uy
        // indeed, 4 is skipped
        | Spectra6Color.Blue -> 5uy
        | Spectra6Color.Green -> 6uy

    let encodeRefreshSpeed = function
        | RefreshSpeed.Normal -> 0x08uy // dynamic refresh rate
        | RefreshSpeed.Medium -> 0x04uy // fixed 75Hz
        | RefreshSpeed.Fast -> 0x07uy   // fixed 120Hz

    // Curried local wrapper keeps the command table below terse
    let send command data = panelBus.Command(command, data)

    let setup ct = backgroundTask {
        do! panelBus.Reset(TimeSpan.FromMilliseconds 30L, TimeSpan.FromMilliseconds 30L, ct)
        do! panelBus.WaitWhileBusy(TimeSpan.FromMilliseconds 300L, ct) |> Task.ignore<bool>

        send 0xAAuy [| 0x49uy; 0x55uy; 0x20uy; 0x08uy; 0x09uy; 0x18uy |]
        send Command.PWR [| 0x3Fuy |]
        send Command.PSR [| 0x5Fuy; 0x69uy |]

        send Command.BTST1 [| 0x40uy; 0x1Fuy; 0x1Fuy; 0x2Cuy |]
        send Command.BTST3 [| 0x6Fuy; 0x1Fuy; 0x1Fuy; 0x22uy |]
        send Command.BTST2 [| 0x6Fuy; 0x1Fuy; 0x17uy; 0x17uy |]

        send Command.POFS [| 0x00uy; 0x54uy; 0x00uy; 0x44uy |]
        send Command.TCON [| 0x02uy; 0x00uy |]
        send Command.PLL [| refreshSpeed |> encodeRefreshSpeed |]
        send Command.CDI [| (encode borderColor <<< 5) ||| 0x1Fuy |]
        send Command.TRES [| 0x03uy; 0x20uy; 0x01uy; 0xE0uy |]
        send Command.PWS [| 0x2Fuy |]
        send Command.VDCS [| 0x01uy |]
    }

    let update ct buf = backgroundTask {
        do! setup ct

        // TODO: partial updates ('window' in original driver)

        send Command.DTM1 buf
        send Command.PON Array.empty
        do! panelBus.WaitWhileBusy(TimeSpan.FromMilliseconds 300L, ct) |> Task.ignore<bool>

        // second setting of the BTST2 register
        send Command.BTST2 [| 0x6Fuy; 0x1Fuy; 0x17uy; 0x49uy |]

        send Command.DRF [| 0x00uy |] // TODO: if partial update, send EL673_DRF_PARTIAL
        do! panelBus.WaitWhileBusy(TimeSpan.FromSeconds 32L, ct) |> Task.ignore<bool>

        send Command.POF [| 0x00uy |]
        do! panelBus.WaitWhileBusy(TimeSpan.FromMilliseconds 300L, ct) |> Task.ignore<bool>

        send Command.PSR [| 0x4Fuy; 0x6Euy |]
        do! panelBus.WaitWhileBusy(TimeSpan.FromMilliseconds 300L, ct) |> Task.ignore<bool>

        // TODO: partial updates (send PTLW command)
    }

    let packed = Array.zeroCreate<byte> (width * height / 2)

    let toBuffer = Orientation.toBuffer orientation (logicalW, logicalH)

    let pack () =
        for i in 0 .. Array.length packed - 1 do
            let py, px = Math.DivRem(i * 2, width)
            let pixel py px =
                let y, x = toBuffer py px
                encode buffer[y, x]
            packed[i] <- (pixel py px <<< 4) ||| pixel py (px + 1)

    static member internal Create(panelBus: IPanelBus, displayOrientation: DisplayOrientation) =
        new E673Driver(panelBus, RefreshSpeed.Normal, displayOrientation)

    static member internal BusOptions =
        { SpiBusId = 0; Pins = Pins.Default; ClockHz = 10_000_000; Busy = BusyPolarity.LowWhileBusy }

    /// Opens a new display connected to the default SPI bus.
    /// This can be used when auto-detection fails or is not desired.
    static member Open(?orientation: DisplayOrientation) =
        let orientation = orientation |> Option.defaultValue DisplayOrientation.Default
        E673Driver.Create(SpiPanelBus.Open(E673Driver.BusOptions), orientation)

    interface Spectra6Color IInkyDisplay with
        member this.Width = logicalW

        member this.Height = logicalH

        member this.Palette = spectra6

        member this.SetBorder color =
            borderColor <- color

        member this.SetPixel(x, y, color) =
            if x < 0 then invalidArg (nameof x) "x must be >= 0"
            if y < 0 then invalidArg (nameof y) "y must be >= 0"
            if x >= logicalW then invalidArg (nameof x) $"x must be < {logicalW}"
            if y >= logicalH then invalidArg (nameof y) $"y must be < {logicalH}"

            buffer[y,x] <- color

        member _.Show ct =
            pack ()
            backgroundTask {
                // TODO: partial updates => update region
                do! packed |> update ct
            }

        member this.Dispose() = panelBus.Dispose()
