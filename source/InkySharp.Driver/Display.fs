namespace InkySharp.Driver

open System
open System.Device.Gpio
open System.Device.Spi
open System.Diagnostics
open System.Threading
open System.Threading.Tasks
open InkySharp.Driver.Palette

type IInkyDisplay =
    inherit IDisposable
    abstract Width: int with get
    abstract Height: int with get
    abstract Show: cancellationToken: CancellationToken -> Task

type IInkyDisplay<'Color> =
    inherit IInkyDisplay
    abstract Palette: 'Color Palette
    abstract SetPixel: x: int * y: int * color: 'Color -> unit
    abstract SetBorder: color: 'Color -> unit

type internal IPanelBus =
    inherit IDisposable
    abstract Command: command: byte * data: byte array -> unit
    abstract Reset: holdLow: TimeSpan * settle: TimeSpan * ct: CancellationToken -> Task
    abstract WaitWhileBusy: timeout: TimeSpan * ct: CancellationToken -> bool Task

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

type internal Pins =
    { ChipSelect: int
      DataCommand: int
      Reset: int
      Busy: int
    }
    static member Default =
        { ChipSelect = 8; DataCommand = 22; Reset = 27; Busy = 17 }

[<RequireQualifiedAccess>]
[<Struct>]
type internal BusyPolarity =
    | LowWhileBusy
    | HighWhileBusy

type internal BusOptions = {
    SpiBusId: int
    Pins: Pins
    ClockHz: int
    Busy: BusyPolarity
}

type internal SpiPanelBus private (gpio: GpioController, spi: SpiDevice, options: BusOptions) =
    let pins = options.Pins
    let chunkSize = 4096 // spidev's default bufsiz; one Write = one ioctl

    let writeChunked (data: byte array) =
        for offset in 0.. chunkSize .. data.Length - 1 do
            let dataLen = min chunkSize (data.Length - offset)
            spi.Write(ReadOnlySpan(data, offset, dataLen))

    static member Open(options: BusOptions) : IPanelBus =
        let gpio = new GpioController()
        let mutable handedOff = false

        try
            let pins = options.Pins
            gpio.OpenPin(pins.ChipSelect, PinMode.Output, PinValue.High) |> ignore
            gpio.OpenPin(pins.DataCommand, PinMode.Output, PinValue.Low) |> ignore
            gpio.OpenPin(pins.Reset, PinMode.Output, PinValue.High) |> ignore
            gpio.OpenPin(pins.Busy, PinMode.InputPullUp) |> ignore

            let spi = SpiDevice.Create(SpiConnectionSettings(options.SpiBusId, 0, ClockFrequency = options.ClockHz))
            let panelBus = new SpiPanelBus(gpio, spi, options)
            handedOff <- true

            panelBus
        finally
            if not handedOff then
                gpio.Dispose()

    interface IPanelBus with
        member this.Command(command, data) =
            gpio.Write(pins.ChipSelect, PinValue.Low)
            try
                gpio.Write(pins.DataCommand, PinValue.Low)
                spi.WriteByte command
                if data.Length > 0 then
                    gpio.Write(pins.DataCommand, PinValue.High)
                    writeChunked data
            finally
                gpio.Write(pins.ChipSelect, PinValue.High)
                gpio.Write(pins.DataCommand, PinValue.Low)

        member this.Reset(holdLow, settle, ct) = backgroundTask {
            gpio.Write(pins.Reset, PinValue.Low)
            do! Task.Delay(holdLow, ct)
            gpio.Write(pins.Reset, PinValue.High)
            do! Task.Delay(settle, ct)
        }

        member this.WaitWhileBusy(timeout, ct) = backgroundTask {
            let isBusy () =
                let v = gpio.Read(pins.Busy)
                match options.Busy with
                | BusyPolarity.LowWhileBusy -> v = PinValue.Low
                | BusyPolarity.HighWhileBusy -> v = PinValue.High

            match options.Busy with
            | BusyPolarity.LowWhileBusy when not (isBusy ()) ->
                do! Task.Delay(timeout, ct)
                return true
            | _ ->
                let sw = Stopwatch.StartNew()
                let mutable timedOut = false
                while not timedOut && isBusy () do
                    if sw.Elapsed > timeout then timedOut <- true
                    else do! Task.Delay(TimeSpan.FromMilliseconds 10L, ct)
                return not timedOut
        }
        member this.Dispose() =
            spi.Dispose()
            gpio.Dispose()
